using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using FeistyDuck.Identity;
using FeistyDuck.Platform;
using FeistyDuck.Vision;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.FaceAnalysis;
using Windows.Media.MediaProperties;

namespace FeistyDuck.Tracking;

/// <summary>
/// Reads the webcam with the built-in Windows MediaCapture API and feeds frames to the <see cref="FaceEngine"/>.
/// Everything stays on this PC: frames are never saved or sent anywhere.
/// </summary>
public sealed class FaceWatcher
{
    readonly FaceEngine _engine;
    readonly SemaphoreSlim _gate = new(1, 1);
    MediaCapture? _capture;
    MediaFrameReader? _reader;
    byte[]? _detectBuffer;   // reused: only one analysis runs at a time
    byte[]? _previewSource;  // reused for preview-only frames
    int _busy;
    int _previewUsers;
    long _lastDetectMs;
    long _lastPreviewMs;
    int _errorCount;

    /// <summary>Normalized faces with identity, for the duck's brain (background thread).</summary>
    public event Action<FaceSnapshot>? FacesDetected;
    /// <summary>Full analysis incl. landmarks/templates, for the registration window (background thread).</summary>
    public event Action<FrameAnalysis>? Analyzed;
    /// <summary>Raw frames for a live preview, only while someone asked for them (background thread).</summary>
    public event Action<Frame>? PreviewFrame;
    public event Action<bool, string>? StatusChanged;
    public event Action? Lost;

    public FaceWatcher(FaceEngine engine) => _engine = engine;

    public FaceEngine Engine => _engine;

    long _photoRequestedMs;

    /// <summary>Raised (background thread) with the file path after a gatcha photo is saved.</summary>
    public event Action<string>? PhotoSaved;

    /// <summary>Take one gatcha photo on the next frame that shows a snooper looking at the screen.</summary>
    public void RequestIncidentPhoto() => Interlocked.Exchange(ref _photoRequestedMs, Environment.TickCount64);

    public void BeginPreview() => Interlocked.Increment(ref _previewUsers);
    public void EndPreview() => Interlocked.Decrement(ref _previewUsers);

    bool Previewing => Volatile.Read(ref _previewUsers) > 0;

    long _lastFaceMs = long.MinValue / 2;

    /// <summary>Registration preview: 10/s. Someone around: 4/s. Nobody around: ~3/s (keeps CPU low).</summary>
    long DetectGapMs => Previewing ? 100 : Environment.TickCount64 - Interlocked.Read(ref _lastFaceMs) < 4000 ? 250 : 350;

    // ---- distance settings (appsettings.json) and camera facts (for the calibration card)

    /// <summary>Ignore faces further than this; also decides which camera resolution is needed.</summary>
    public double MaxDistanceMeters { get; set; } = 2;

    /// <summary>How far this camera can reliably see at its best resolution (face still ~40 px). 0 = unknown.</summary>
    public double ReliableMaxMeters => MaxWidth <= 0 ? 0
        : MaxWidth / (2 * Math.Tan(FieldOfViewDegrees * Math.PI / 360)) * Platform.AppConfig.FaceWidthMeters / FaceEngine.ReliableFacePx;

    /// <summary>The distance actually used: the setting, but never beyond what the camera can reliably see.</summary>
    public double EffectiveMaxDistance => ReliableMaxMeters > 0 ? Math.Min(MaxDistanceMeters, ReliableMaxMeters) : MaxDistanceMeters;
    public double FieldOfViewDegrees { get; set; } = 83;
    /// <summary>Asked on every tick: should we spend CPU scanning for distant people? (guard duty)</summary>
    public Func<bool>? FarScanWanted { get; set; }

    public string CameraName { get; private set; } = "";
    public int MaxWidth { get; private set; }
    public int MaxHeight { get; private set; }
    public int CurrentWidth { get; private set; }
    public int CurrentHeight { get; private set; }

    /// <summary>Face width in px of a person <paramref name="meters"/> away, in an image <paramref name="width"/> px wide.</summary>
    public double FacePixelsAt(double meters, double width) =>
        width / (2 * Math.Tan(FieldOfViewDegrees * Math.PI / 360)) * Platform.AppConfig.FaceWidthMeters / Math.Max(0.1, meters);

    public async Task<bool> StartAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_reader != null) return true;

            var groups = await MediaFrameSourceGroup.FindAllAsync();
            var group = groups
                .Where(g => g.SourceInfos.Any(i => i.SourceKind == MediaFrameSourceKind.Color))
                .OrderByDescending(Score)
                .FirstOrDefault();
            if (group == null)
            {
                Report(false, "No webcam found");
                return false;
            }

            bool shared = false;
            _capture = new MediaCapture();
            try
            {
                await _capture.InitializeAsync(Settings(group, MediaCaptureSharingMode.ExclusiveControl));
            }
            catch (UnauthorizedAccessException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Camera probably in use by Teams/Zoom/etc - try to share it read-only instead.
                Log.Info("Exclusive camera access failed, trying shared mode: " + ex.Message);
                _capture.Dispose();
                _capture = new MediaCapture();
                await _capture.InitializeAsync(Settings(group, MediaCaptureSharingMode.SharedReadOnly));
                shared = true;
            }

            _capture.Failed += (_, args) =>
            {
                Log.Info($"Camera failed: {args.Message} (0x{args.Code:X})");
                Report(false, "Camera stopped - retrying");
                Lost?.Invoke();
            };

            // Some cameras expose more pixels on the "record" stream than on "preview": take the sharpest.
            var source = _capture.FrameSources.Values
                .Where(s => s.Info.SourceKind == MediaFrameSourceKind.Color && s.SupportedFormats.Count > 0)
                .OrderByDescending(s => s.SupportedFormats.Max(f => (long)f.VideoFormat.Width * f.VideoFormat.Height))
                .ThenBy(s => s.Info.MediaStreamType == MediaStreamType.VideoPreview ? 0 : 1)
                .FirstOrDefault();
            if (source == null)
            {
                await CleanupAsync();
                Report(false, "Webcam has no color stream");
                return false;
            }

            CameraName = group.DisplayName;
            var biggest = source.SupportedFormats.OrderByDescending(f => f.VideoFormat.Width * f.VideoFormat.Height).FirstOrDefault();
            MaxWidth = (int)(biggest?.VideoFormat.Width ?? 0);
            MaxHeight = (int)(biggest?.VideoFormat.Height ?? 0);
            if (!shared) await ChooseFormat(source);
            CurrentWidth = (int)(source.CurrentFormat?.VideoFormat.Width ?? 0);
            CurrentHeight = (int)(source.CurrentFormat?.VideoFormat.Height ?? 0);

            // NV12 is what most webcams deliver natively, so Windows doesn't convert all 30 frames/s;
            // we convert to BGRA ourselves only for the few frames we actually analyse.
            _reader = await _capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Nv12);
            _reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
            _reader.FrameArrived += OnFrameArrived;

            var status = await _reader.StartAsync();
            if (status != MediaFrameReaderStartStatus.Success)
            {
                await CleanupAsync();
                Report(false, $"Camera busy ({status})");
                return false;
            }

            Report(true, shared ? "Camera on (shared)" : "Camera on");
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            await CleanupAsync();
            Report(false, "Camera blocked - allow desktop apps in Windows camera privacy settings");
            return false;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Camera start");
            await CleanupAsync();
            Report(false, "Camera unavailable - retrying");
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync();
        try { await CleanupAsync(); }
        finally { _gate.Release(); }
    }

    static MediaCaptureInitializationSettings Settings(MediaFrameSourceGroup group, MediaCaptureSharingMode mode) => new()
    {
        SourceGroup = group,
        SharingMode = mode,
        // Frames stay on the GPU; we copy only the few per second we actually look at.
        MemoryPreference = MediaCaptureMemoryPreference.Auto,
        StreamingCaptureMode = StreamingCaptureMode.Video,
    };

    /// <summary>Prefer the front (user-facing) RGB camera; avoid Windows Hello IR cameras.</summary>
    static int Score(MediaFrameSourceGroup g)
    {
        int score = 0;
        var info = g.SourceInfos.FirstOrDefault()?.DeviceInformation;
        if (info?.EnclosureLocation?.Panel == Panel.Front) score += 2;
        if (g.DisplayName.Contains("IR", StringComparison.Ordinal)) score -= 5;
        return score;
    }

    /// <summary>
    /// Pick the smallest resolution that still gives a face at <see cref="MaxDistanceMeters"/> enough pixels
    /// (~40 px) to be judged reliably. Prefers the camera's native aspect (widest field of view).
    /// </summary>
    async Task ChooseFormat(MediaFrameSource source)
    {
        var formats = source.SupportedFormats.Where(f => f.VideoFormat.Width >= 480).ToList();
        if (formats.Count == 0) return;

        double nativeAspect = MaxHeight == 0 ? 4.0 / 3 : (double)MaxWidth / MaxHeight;
        bool FullView(MediaFrameFormat f) => Math.Abs((double)f.VideoFormat.Width / f.VideoFormat.Height - nativeAspect) < 0.05;

        // width needed so that a face at the max distance is ~40 px:  W = 40 * d * 2 tan(fov/2) / faceWidth
        if (EffectiveMaxDistance < MaxDistanceMeters - 0.01)
            Log.Info($"MaxDistanceMeters {MaxDistanceMeters} is further than this camera can reliably see ({ReliableMaxMeters:F1} m) - using {EffectiveMaxDistance:F1} m");
        double needed = FaceEngine.ReliableFacePx * EffectiveMaxDistance * 2 * Math.Tan(FieldOfViewDegrees * Math.PI / 360)
                        / Platform.AppConfig.FaceWidthMeters;
        needed = Math.Max(needed, 1280);

        var pool = formats.Where(FullView).ToList();
        if (pool.Count == 0) pool = formats;
        var best = pool.Where(f => f.VideoFormat.Width >= needed).OrderBy(f => f.VideoFormat.Width).ThenBy(f => Math.Abs(Fps(f) - 15)).FirstOrDefault()
                   ?? pool.OrderByDescending(f => f.VideoFormat.Width).ThenBy(f => Math.Abs(Fps(f) - 15)).First();

        Log.Info($"Camera format: {best.VideoFormat.Width}x{best.VideoFormat.Height} {best.Subtype} @ {Fps(best):F0} fps " +
                 $"(needed {needed:F0}px wide for {EffectiveMaxDistance:F1} m; camera max {MaxWidth}x{MaxHeight})");
        try { await source.SetFormatAsync(best); }
        catch (Exception ex) { Log.Info("Could not set camera format: " + ex.Message); }
    }

    static double Fps(MediaFrameFormat f) =>
        f.FrameRate.Denominator == 0 ? 0 : (double)f.FrameRate.Numerator / f.FrameRate.Denominator;

    static readonly bool DiagNoDetect = Environment.GetEnvironmentVariable("FEISTYDUCK_DIAG") == "nodetect";

    async void OnFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        long now = Environment.TickCount64;
        Stats.FrameArrived();
        if (DiagNoDetect) return; // troubleshooting switch: camera on, no analysis
        bool previewing = Previewing;
        bool wantPreview = previewing && now - Interlocked.Read(ref _lastPreviewMs) >= 33;
        bool wantDetect = now - Interlocked.Read(ref _lastDetectMs) >= DetectGapMs
                          && Interlocked.CompareExchange(ref _busy, 1, 0) == 0;
        if (!wantPreview && !wantDetect) return;

        Frame? previewFrame = null, detectFrame = null;
        SoftwareBitmap? gpuCopy = null;
        try
        {
            using var mediaFrame = sender.TryAcquireLatestFrame();
            var video = mediaFrame?.VideoMediaFrame;
            var bitmap = video?.SoftwareBitmap;
            if (bitmap == null && video?.Direct3DSurface != null)
            {
                // Frame lives on the GPU: copy just this one to CPU memory.
                gpuCopy = await SoftwareBitmap.CreateCopyFromSurfaceAsync(video.Direct3DSurface, BitmapAlphaMode.Ignore);
                bitmap = gpuCopy;
            }
            if (bitmap != null)
            {
                SoftwareBitmap? converted = null;
                try
                {
                    var bgra = bitmap;
                    if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8)
                    {
                        converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
                        bgra = converted;
                    }
                    int w = bgra.PixelWidth, h = bgra.PixelHeight, size = w * h * 4;
                    Stats.FrameInfo = $"{w}x{h} ({bitmap.BitmapPixelFormat})";

                    byte[] full;
                    if (wantDetect)
                    {
                        if (_detectBuffer == null || _detectBuffer.Length != size) _detectBuffer = new byte[size];
                        full = _detectBuffer;
                    }
                    else
                    {
                        if (_previewSource == null || _previewSource.Length != size) _previewSource = new byte[size];
                        full = _previewSource;
                    }
                    bgra.CopyToBuffer(full.AsBuffer());
                    if (wantDetect) detectFrame = new Frame(full, w, h, w * 4);
                    // The preview only needs ~640 px; a 5MP frame would be far too heavy to display 30x/s.
                    if (wantPreview) previewFrame = Downscale(full, w, h, 640);
                }
                finally
                {
                    converted?.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            if (_errorCount++ < 5) Log.Error(ex, "Frame copy");
        }
        finally
        {
            gpuCopy?.Dispose();
        }

        if (previewFrame != null)
        {
            Interlocked.Exchange(ref _lastPreviewMs, now);
            PreviewFrame?.Invoke(previewFrame);
        }

        if (!wantDetect) return;
        if (detectFrame == null)
        {
            Interlocked.Exchange(ref _busy, 0);
            return;
        }

        Interlocked.Exchange(ref _lastDetectMs, now);
        _ = Task.Run(() =>
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                double fullWidth = detectFrame.Width;
                var analysis = _engine.Process(detectFrame, detail: previewing,
                    scanFar: !previewing && (FarScanWanted?.Invoke() ?? true),
                    faceSizeAt: m => FacePixelsAt(m, fullWidth),
                    maxDistance: EffectiveMaxDistance);
                Stats.Analysis(System.Diagnostics.Stopwatch.GetTimestamp() - t0);
                if (analysis.Faces.Count > 0) Interlocked.Exchange(ref _lastFaceMs, Environment.TickCount64);
                TakePhotoIfRequested(detectFrame, analysis);
                Analyzed?.Invoke(analysis);
                FacesDetected?.Invoke(FaceSnapshot.From(analysis));
            }
            catch (Exception ex)
            {
                if (_errorCount++ < 5) Log.Error(ex, "Face analysis");
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

    static Frame Downscale(byte[] src, int w, int h, int targetWidth)
    {
        int step = Math.Max(1, (int)Math.Ceiling(w / (double)targetWidth));
        int ow = w / step, oh = h / step;
        var dst = new byte[ow * oh * 4];
        for (int y = 0; y < oh; y++)
        {
            int srow = y * step * w * 4, drow = y * ow * 4;
            for (int x = 0; x < ow; x++)
                Buffer.BlockCopy(src, srow + x * step * 4, dst, drow + x * 4, 4);
        }
        return new Frame(dst, ow, oh, ow * 4);
    }

    void TakePhotoIfRequested(Frame frame, FrameAnalysis analysis)
    {
        long requested = Interlocked.Read(ref _photoRequestedMs);
        if (requested == 0) return;
        if (Environment.TickCount64 - requested > 6000)
        {
            Interlocked.CompareExchange(ref _photoRequestedMs, 0, requested); // snooper gone already
            return;
        }

        // Only someone who is really looking right now (not just still "caught").
        var snoopers = analysis.Faces
            .Where(f => f.Identity == FaceIdentity.Stranger && f.LookingNow)
            .Select(f => f.Face).ToList();
        if (snoopers.Count == 0) return;
        // Everyone else (especially you) should be kept out of the shot if possible.
        var avoid = analysis.Faces.Where(f => !snoopers.Contains(f.Face)).Select(f => f.Face).ToList();
        if (Interlocked.CompareExchange(ref _photoRequestedMs, 0, requested) != requested) return;

        // The detection buffer is reused: copy it, then encode/save off this thread.
        var pixels = (byte[])frame.Data.Clone();
        _ = Task.Run(() =>
        {
            string? path = Gatcha.Save(pixels, frame.Width, frame.Height, frame.Stride, snoopers, avoid);
            if (path != null) PhotoSaved?.Invoke(path);
        });
    }

    async Task CleanupAsync()
    {
        if (_reader != null)
        {
            _reader.FrameArrived -= OnFrameArrived;
            try { await _reader.StopAsync(); } catch { }
            _reader.Dispose();
            _reader = null;
        }
        if (_capture != null)
        {
            try { _capture.Dispose(); } catch { }
            _capture = null;
        }
    }

    void Report(bool ok, string message) => StatusChanged?.Invoke(ok, message);
}
