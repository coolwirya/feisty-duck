using System;
using FeistyDuck.Vision;

namespace FeistyDuck.Identity;

/// <summary>
/// Every number the duck can read off a face's 5 landmarks (eyes, nose, mouth corners) and box.
/// The gaze tester records these per frame, so each one can be judged on its own:
/// how well does it alone separate "looking at the screen" from "not looking"?
/// </summary>
public static class GazeFeatures
{
    public sealed record Feature(string Key, string Name, string Hint, string Format, Func<DetectedFace, EyeGaze?, float, float> Read);

    static float Dist(PointF2 a, PointF2 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Distance between the eyes ÷ distance from the eyes to the mouth. Eyes "come together" when the head turns.</summary>
    static float EyeSpread(DetectedFace f)
    {
        var l = f.Landmarks;
        if (l.Length < 5) return 0;
        var eyeMid = new PointF2((l[0].X + l[1].X) / 2, (l[0].Y + l[1].Y) / 2);
        var mouthMid = new PointF2((l[3].X + l[4].X) / 2, (l[3].Y + l[4].Y) / 2);
        return Dist(l[0], l[1]) / MathF.Max(1, Dist(eyeMid, mouthMid));
    }

    static float EyeToWidth(DetectedFace f) => f.Landmarks.Length < 5 ? 0 : Dist(f.Landmarks[0], f.Landmarks[1]) / MathF.Max(1, f.W);

    static float NoseBalance(DetectedFace f)
    {
        var l = f.Landmarks;
        if (l.Length < 5) return 0;
        return MathF.Abs(MathF.Log(MathF.Max(1, Dist(l[2], l[0])) / MathF.Max(1, Dist(l[2], l[1]))));
    }

    static float MouthToEyes(DetectedFace f)
    {
        var l = f.Landmarks;
        if (l.Length < 5) return 0;
        return Dist(l[3], l[4]) / MathF.Max(1, Dist(l[0], l[1]));
    }

    static float Eye(EyeGaze? e, Func<EyeGaze, float> f) => e == null ? float.NaN : f(e);

    public static readonly Feature[] All =
    {
        new("gazeh", "Gaze left/right |head + eyes|", "combined: head turn + eyes (what the duck uses up close)", "0.000",
            (f, e, p) => e == null ? float.NaN : MathF.Abs(GazeRule.Evaluate(f, e, p).GazeH)),
        new("gazev", "Gaze up/down |head + eyes|", "combined, vs. your reading direction (what the duck uses up close)", "0.000",
            (f, e, p) => e == null ? float.NaN : MathF.Abs(GazeRule.Evaluate(f, e, p).GazeV)),
        new("irish", "Eyes left/right |iris|", "iris vs. eye corners (eyes only)", "0.000", (f, e, _) => Eye(e, g => MathF.Abs(g.IrisH))),
        new("irisv", "Eyes up/down (iris)", "+ = iris lower in the eye", "0.000", (f, e, _) => Eye(e, g => g.IrisV)),
        new("open", "Eye openness", "eyelid gap / eye width (drops when looking down)", "0.000", (f, e, _) => Eye(e, g => g.Openness)),
        new("yaw", "Head turn |yaw|", "nose left/right of the eye midpoint", "0.000", (f, _, _) => MathF.Abs(f.Yaw)),
        new("pitch", "Head up/down |pitch - yours|", "nose between eyes and mouth, vs. your reading tilt", "0.000", (f, _, p) => MathF.Abs(f.Pitch - p)),
        new("roll", "Sideways tilt |roll| (deg)", "angle of the line between the eyes", "0.0", (f, _, _) => MathF.Abs(f.Roll) * 180 / MathF.PI),
        new("eyespread", "Eye spacing / eye-to-mouth", "eyes come together when the head turns", "0.000", (f, _, _) => EyeSpread(f)),
        new("eyewidth", "Eye spacing / face width", "eyes vs. the face box", "0.000", (f, _, _) => EyeToWidth(f)),
        new("nosebal", "Nose-to-eye balance", "|log(nose-left eye / nose-right eye)|", "0.000", (f, _, _) => NoseBalance(f)),
        new("mouth", "Mouth width / eye spacing", "", "0.000", (f, _, _) => MouthToEyes(f)),
        new("aspect", "Face box width / height", "", "0.000", (f, _, _) => f.W / MathF.Max(1, f.H)),
        new("score", "Detector confidence", "", "0.000", (f, _, _) => f.Score),
    };

    public static float[] Read(DetectedFace f, EyeGaze? eyes, float screenPitch)
    {
        var v = new float[All.Length];
        for (int i = 0; i < All.Length; i++) v[i] = All[i].Read(f, eyes, screenPitch);
        return v;
    }

    /// <summary>
    /// Best single cut for one feature: "looking" when value &lt;= cut (or &gt;= cut, whichever separates better).
    /// Returns the cut, the direction and the balanced accuracy (average of hit rate on both labels).
    /// </summary>
    public static (float Cut, bool LookingIsLow, double Accuracy) BestSplit(float[] looking, float[] notLooking)
    {
        looking = Array.FindAll(looking, v => !float.IsNaN(v));
        notLooking = Array.FindAll(notLooking, v => !float.IsNaN(v));
        if (looking.Length == 0 || notLooking.Length == 0) return (0, true, 0);
        var all = new (float V, bool L)[looking.Length + notLooking.Length];
        int n = 0;
        foreach (var v in looking) all[n++] = (v, true);
        foreach (var v in notLooking) all[n++] = (v, false);
        Array.Sort(all, (a, b) => a.V.CompareTo(b.V));

        double nl = looking.Length, nn = notLooking.Length;
        int lBelow = 0, nBelow = 0;
        double best = 0; float cut = all[0].V; bool low = true;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].L) lBelow++; else nBelow++;
            if (i + 1 < all.Length && all[i + 1].V == all[i].V) continue;
            float c = i + 1 < all.Length ? (all[i].V + all[i + 1].V) / 2 : all[i].V;
            double accLow = (lBelow / nl + (nn - nBelow) / nn) / 2;   // looking = value <= c
            double accHigh = ((nl - lBelow) / nl + nBelow / nn) / 2;  // looking = value > c
            if (accLow > best) { best = accLow; cut = c; low = true; }
            if (accHigh > best) { best = accHigh; cut = c; low = false; }
        }
        return (cut, low, best);
    }
}
