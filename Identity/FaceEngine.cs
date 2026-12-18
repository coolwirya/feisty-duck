using System;
using System.Collections.Generic;
using System.Linq;
using FeistyDuck.Vision;

namespace FeistyDuck.Identity;

/// <summary>Trusted = a registered owner. Friend = a registered friend (greeted by name). Stranger = unknown.</summary>
public enum FaceIdentity { Pending, Trusted, Stranger, Friend }

/// <param name="Watching">Caught looking at the screen (stays true for a while once caught).</param>
/// <param name="LookingNow">Strictly looking at the screen at this very frame, for 1 s+ (used for photos).</param>
/// <param name="Eyes">Iris / eyelid reading (smoothed), or null when the face is too small for the eyes to be read.</param>
/// <param name="Gaze">This frame's gaze verdict and its numbers.</param>
public sealed record TrackedFace(int TrackId, DetectedFace Face, FaceIdentity Identity, string? Name, float Similarity,
                                 float[]? Template, bool Watching, bool LookingNow, EyeGaze? Eyes, GazeVerdict Gaze);

public sealed record FrameAnalysis(int FrameWidth, int FrameHeight, IReadOnlyList<TrackedFace> Faces);

/// <summary>
/// Finds faces (YuNet, with landmarks), follows them over time, works out whether each person is actually
/// looking at the screen (head direction), and decides who is a registered (trusted) person (SFace) using
/// a majority vote of recent recognitions, so one bad frame never makes the duck attack its owner.
/// </summary>
public sealed class FaceEngine : IDisposable
{
    /// <summary>Cosine similarity needed to count as a registered person (OpenCV's SFace reference is 0.363).</summary>
    public const float MatchThreshold = 0.38f;

    // "Looking at the screen": see GazeRule (head direction + iris model for close faces).
    /// <summary>Must keep looking this long before it counts (a quick glance never does).</summary>
    public const long SustainedLookMs = 1000;
    /// <summary>A caught person stays caught for this long after they stop (roughly) looking.</summary>
    public const long CaughtGraceMs = 1500;
    /// <summary>Iris model runs on at most this many faces per frame (largest first).</summary>
    const int MaxEyeFaces = 3;

    /// <summary>One line per face from the last frame: who, how far, head angles, and why it does or doesn't count.</summary>
    public static volatile string Diagnostics = "";

    /// <summary>Head tilt (pitch) of someone reading this screen; measured during registration.</summary>
    public float ScreenPitch { get; set; } = 0.575f;

    const long FirstLookMs = 250, RecheckMs = 1500, GiveUpPendingMs = 2500, MinRefineGapMs = 250;
    const float SmallFacePx = 56; // below this, re-detect on a zoomed crop before recognising

    readonly YuNetDetector _detector;
    readonly SFaceRecognizer _recognizer;
    readonly IrisLandmarker _iris;
    readonly FaceStore _store;
    readonly object _gate = new();
    readonly List<Track> _tracks = new();
    int _nextId = 1;
    long _lastRefine = long.MinValue / 2;

    /// <summary>Registration mode: compute a template for the largest face on every frame.</summary>
    public volatile bool CaptureMode;

    sealed class Track
    {
        public int Id;
        public float Cx, Cy, W;
        public long FirstSeen, LastSeen;
        public long LastRecognized = long.MinValue / 2;
        public long FacingSince = -1;   // when they started looking at the screen (-1 = not looking)
        public int NotFacingFrames;
        public bool Watching;
        public bool Caught;             // was caught looking; stays caught (see CaughtGraceMs)
        public long LastRoughlyFacing;
        public readonly Queue<(bool Trusted, string? Name, float Sim)> Votes = new();
        public FaceIdentity Identity = FaceIdentity.Pending;
        public string? Name;
        public float Sim;
        public EyeGaze? Eyes;           // smoothed iris reading
        public long EyesAt;
    }

    public FaceEngine(FaceStore store)
    {
        _store = store;
        _detector = new YuNetDetector(Onnx.LoadEmbeddedModel("face_detection_yunet_2023mar.onnx"));
        _recognizer = new SFaceRecognizer(Onnx.LoadEmbeddedModel("face_recognition_sface_2021dec.onnx"));
        _iris = new IrisLandmarker(Onnx.LoadEmbeddedModel("iris_landmark.onnx"));
        _store.Changed += ResetIdentities;
    }

    /// <summary>Forget identity decisions (after someone is registered or removed).</summary>
    public void ResetIdentities()
    {
        lock (_gate) _tracks.Clear();
    }

    /// <summary>Face width (px) the detector needs to judge face / looking direction / identity reliably (measured).</summary>
    public const float ReliableFacePx = 40;

    const long FarScanEveryMs = 1500;
    long _lastFarScan = long.MinValue / 2;

    /// <param name="detail">Higher-resolution near pass (registration window).</param>
    /// <param name="scanFar">Also look for distant people (guard duty). Costs more CPU, so only when needed.</param>
    /// <param name="faceSizeAt">Function: metres -> face width in px for this frame (from camera field of view).</param>
    /// <param name="maxDistance">Faces further away than this (metres) are ignored.</param>
    public FrameAnalysis Process(Frame frame, bool detail, bool scanFar, Func<double, double> faceSizeAt, double maxDistance)
    {
        long now = Environment.TickCount64;
        bool haveTemplates = _store.HasTemplates;
        bool capture = CaptureMode;
        int frameSide = Math.Max(frame.Width, frame.Height);

        // 1) Near pass, every tick: cheap, finds anyone within ~1.5 m (you, at your desk).
        int nearSide = Math.Min(frameSide, detail || capture ? 640 : 512);
        var faces = _detector.Detect(frame, nearSide);
        Platform.Stats.YuNet();
        float nearScale = nearSide / (float)frameSide;

        // 2) People already being followed who are too small for the near pass: zoomed-in crops (cheap).
        List<(float Cx, float Cy, float W)> smallTracks;
        lock (_gate)
        {
            smallTracks = _tracks
                .Where(t => t.W * nearScale < ReliableFacePx && now - t.LastSeen < 1500)
                .OrderByDescending(t => t.W).Take(3)
                .Select(t => (t.Cx, t.Cy, t.W)).ToList();
        }
        foreach (var (cx, cy, w) in smallTracks)
        {
            int side = (int)Math.Max(96, w * 4);
            int inputSide = (int)Math.Clamp(side * 60f / Math.Max(w, 1), 128, 320);
            faces.AddRange(_detector.Detect(frame, (int)(cx - side / 2f), (int)(cy - side / 2f), side, side, inputSide));
            Platform.Stats.YuNet();
        }

        // 3) Far scan every ~1.5 s while guarding: a sharp look at the whole frame for distant snoopers.
        if (scanFar && !capture && now - _lastFarScan >= FarScanEveryMs)
        {
            _lastFarScan = now;
            double faceAtMax = faceSizeAt(maxDistance);
            int farSide = (int)Math.Min(frameSide, ReliableFacePx / Math.Max(1, faceAtMax) * frameSide);
            if (farSide > nearSide * 1.15)
            {
                faces.AddRange(_detector.Detect(frame, (farSide + 31) / 32 * 32));
                Platform.Stats.YuNet();
            }
        }

        if (faces.Count > 1) faces = _detector.Nms(faces);

        // Beyond the configured distance -> ignore (too few pixels to judge reliably).
        double sizeAtMax = faceSizeAt(maxDistance);
        float minFace = (float)(sizeAtMax * 0.85);
        int tooFar = faces.RemoveAll(f => f.W < minFace);
        var diag = new System.Text.StringBuilder();

        var result = new List<TrackedFace>(faces.Count);
        lock (_gate)
        {
            var free = new List<Track>(_tracks);
            var assigned = new List<(Track Track, DetectedFace Face)>(faces.Count);
            foreach (var f in faces.OrderByDescending(f => f.W))
                assigned.Add((MatchTrack(f, free, now), f));

            var largest = faces.Count > 0 ? faces.MaxBy(f => f.W) : null;
            int recognitions = 0;
            int eyeBudget = MaxEyeFaces;

            foreach (var (track, face) in assigned)
            {
                // Is this person looking at the screen? Head direction, plus the eyes (iris) when the face is close.
                var eyes = ReadEyes(frame, face, track, now, ref eyeBudget);
                var gaze = GazeRule.Evaluate(face, eyes, ScreenPitch);
                bool facing = gaze.Facing;
                if (facing)
                {
                    track.NotFacingFrames = 0;
                    if (track.FacingSince < 0) track.FacingSince = now;
                }
                else if (++track.NotFacingFrames >= 2) // one noisy frame doesn't break a stare
                {
                    track.FacingSince = -1;
                }
                // Caught = looking right now AND for at least a second (strict).
                bool lookingNow = facing && track.FacingSince >= 0 && now - track.FacingSince >= SustainedLookMs;
                if (lookingNow) track.Caught = true;

                // Stay caught while roughly looking at the screen, or for a short grace period after looking away.
                if (gaze.Roughly || lookingNow) track.LastRoughlyFacing = now;
                if (track.Caught && now - track.LastRoughlyFacing > CaughtGraceMs) track.Caught = false;

                track.Watching = lookingNow || track.Caught;

                float[]? template = null;
                bool wantCapture = capture && ReferenceEquals(face, largest);
                bool wantId = haveTemplates && recognitions < 2
                              && now - track.LastRecognized >= (track.Votes.Count < 3 ? FirstLookMs : RecheckMs);

                if (wantCapture || wantId)
                {
                    DetectedFace? lm = face;
                    if (face.W < SmallFacePx && !wantCapture)
                    {
                        // Far away: zoom in on the face for accurate landmarks before recognising.
                        lm = null;
                        if (now - _lastRefine >= MinRefineGapMs)
                        {
                            _lastRefine = now;
                            Platform.Stats.YuNet();
                            int side = (int)Math.Max(96, face.W * 3);
                            lm = Closest(face, _detector.Detect(frame, (int)(face.CenterX - side / 2f), (int)(face.CenterY - side / 2f), side, side, 320));
                        }
                    }

                    if (lm != null)
                    {
                        template = _recognizer.Embed(frame, lm);
                        recognitions++;
                        if (haveTemplates)
                        {
                            track.LastRecognized = now;
                            var (name, sim) = _store.Match(template);
                            track.Votes.Enqueue((sim >= MatchThreshold, name, sim));
                            while (track.Votes.Count > 5) track.Votes.Dequeue();
                            Decide(track);
                        }
                    }
                }

                if (!haveTemplates)
                {
                    // Nobody registered yet: everyone is a suspect.
                    track.Identity = FaceIdentity.Stranger;
                    track.Name = null;
                }
                else if (track.Votes.Count == 0 && now - track.FirstSeen > GiveUpPendingMs)
                {
                    track.Identity = FaceIdentity.Stranger;
                }

                double meters = maxDistance * sizeAtMax / Math.Max(1, face.W);
                string who = track.Identity switch
                {
                    FaceIdentity.Trusted => track.Name ?? "owner",
                    FaceIdentity.Friend => (track.Name ?? "friend") + " (friend)",
                    FaceIdentity.Stranger => "stranger",
                    _ => "checking",
                };
                string why = lookingNow ? "LOOKING"
                    : track.Caught ? "caught (grace)"
                    : facing ? "facing, wait 1s"
                    : gaze.Reason;
                diag.Append(System.FormattableString.Invariant(
                    $"{who} {meters:F1}m: {why}\n   head y{face.Yaw:+0.00;-0.00} p{face.Pitch - ScreenPitch:+0.00;-0.00} r{face.Roll * 180 / MathF.PI:+0;-0}°\n") +
                    (eyes == null ? "   eyes: too small to read\n"
                        : System.FormattableString.Invariant($"   eyes h{eyes.IrisH:+0.00;-0.00} v{eyes.IrisV:+0.00;-0.00} open {eyes.Openness:0.00}\n   gaze h{gaze.GazeH:+0.00;-0.00} v{gaze.GazeV:+0.00;-0.00}\n")));

                result.Add(new TrackedFace(track.Id, face, track.Identity, track.Name, track.Sim, template, track.Watching, track.FacingSince >= 0 && track.NotFacingFrames == 0 && now - track.FacingSince >= SustainedLookMs, eyes, gaze));
            }

            _tracks.RemoveAll(t => now - t.LastSeen > 1500);
        }

        if (tooFar > 0) diag.Append($"{tooFar} face(s) beyond {maxDistance:0.#} m (ignored)\n");
        Diagnostics = diag.ToString().TrimEnd();
        return new FrameAnalysis(frame.Width, frame.Height, result);
    }

    Track MatchTrack(DetectedFace f, List<Track> free, long now)
    {
        Track? track = null;
        float bestD = float.MaxValue;
        foreach (var t in free)
        {
            float dx = f.CenterX - t.Cx, dy = f.CenterY - t.Cy;
            float d = MathF.Sqrt(dx * dx + dy * dy) / MathF.Max(f.W, t.W);
            if (d < 0.9f && d < bestD)
            {
                bestD = d;
                track = t;
            }
        }
        if (track == null)
        {
            track = new Track { Id = _nextId++, FirstSeen = now };
            _tracks.Add(track);
        }
        else
        {
            free.Remove(track);
        }
        track.Cx = f.CenterX;
        track.Cy = f.CenterY;
        track.W = f.W;
        track.LastSeen = now;
        return track;
    }

    static DetectedFace? Closest(DetectedFace box, List<DetectedFace> candidates)
    {
        DetectedFace? best = null;
        float bestD = float.MaxValue;
        foreach (var c in candidates)
        {
            float dx = c.CenterX - box.CenterX, dy = c.CenterY - box.CenterY;
            float d = MathF.Sqrt(dx * dx + dy * dy) / MathF.Max(box.W, 1);
            if (d < 0.5f && d < bestD)
            {
                bestD = d;
                best = c;
            }
        }
        return best;
    }

    void Decide(Track t)
    {
        int trusted = 0;
        float bestSim = -1;
        string? bestName = null;
        foreach (var v in t.Votes)
        {
            if (!v.Trusted) continue;
            trusted++;
            if (v.Sim > bestSim)
            {
                bestSim = v.Sim;
                bestName = v.Name;
            }
        }
        // Ties go to "trusted": better to ignore a stranger for a second than to yell at the owner.
        t.Identity = trusted * 2 >= t.Votes.Count ? FaceIdentity.Trusted : FaceIdentity.Stranger;
        t.Name = t.Identity == FaceIdentity.Trusted ? bestName : null;
        if (t.Identity == FaceIdentity.Trusted && _store.IsFriend(bestName)) t.Identity = FaceIdentity.Friend;
        t.Sim = t.Votes.Last().Sim;
    }

    public void Dispose()
    {
        _detector.Dispose();
        _recognizer.Dispose();
        _iris.Dispose();
    }

    /// <summary>Reads the eyes (iris model) and smooths them over time so one noisy frame or a blink doesn't flip the verdict.</summary>
    EyeGaze? ReadEyes(Frame frame, DetectedFace face, Track track, long now, ref int budget)
    {
        if (face.Landmarks.Length < 5) return null;
        float dx = face.Landmarks[1].X - face.Landmarks[0].X, dy = face.Landmarks[1].Y - face.Landmarks[0].Y;
        // Eye width ~ 0.45 x distance between the eyes: skip faces whose eyes are too small to read.
        // Head clearly turned / tilted away: the eyes can't bring the gaze back to the screen - save the work.
        bool headFarAway = MathF.Abs(face.Yaw) > GazeRule.EyesCanCompensateYaw || MathF.Abs(face.Pitch - ScreenPitch) > GazeRule.EyesCanCompensatePitch;
        if (MathF.Sqrt(dx * dx + dy * dy) * 0.45f < GazeRule.MinEyeWidthPx || budget <= 0 || headFarAway)
        {
            if (now - track.EyesAt > 600) track.Eyes = null;
            return track.Eyes;
        }
        budget--;
        EyeGaze? raw;
        try { raw = _iris.Read(frame, face); }
        catch (Exception ex) { Platform.Log.Error(ex, "Iris model"); return null; }
        if (raw == null) return track.Eyes;

        var old = track.Eyes;
        if (old != null && now - track.EyesAt < 600)
        {
            const float a = 0.55f; // weight of the new sample
            static EyeReading Mix(EyeReading o, EyeReading n, float a) => n with
            {
                IrisH = o.IrisH + (n.IrisH - o.IrisH) * a,
                IrisV = o.IrisV + (n.IrisV - o.IrisV) * a,
                Openness = o.Openness + (n.Openness - o.Openness) * a,
            };
            raw = new EyeGaze(Mix(old.Left, raw.Left, a), Mix(old.Right, raw.Right, a));
        }
        track.Eyes = raw;
        track.EyesAt = now;
        return raw;
    }
}
