using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using FeistyDuck.Duck;
using FeistyDuck.Identity;
using FeistyDuck.Platform;
using FeistyDuck.Tracking;
using FeistyDuck.Vision;
using Frame = FeistyDuck.Vision.Frame;

namespace FeistyDuck;

/// <summary>
/// Guided face capture: ~22 templates over three poses, stored in SQLite. The duck behaves while this is open.
/// </summary>
public partial class RegistrationWindow : Window
{
    const int StraightNeeded = 8, TurnEachNeeded = 4, TiltEachNeeded = 3;
    const int TotalNeeded = StraightNeeded + TurnEachNeeded * 2 + TiltEachNeeded * 2;

    enum Phase { Idle, Straight, Turn, Tilt }

    public sealed record PersonRow(long Id, string Name, string Initials, string Details, string Role, string AvatarBack, string AvatarInk);

    readonly FaceWatcher _watcher;
    readonly FaceStore _store;
    readonly Brain _brain;
    readonly double _currentMaxDistance;
    readonly Action<CalibrationResult> _applyAndRestart;
    readonly List<(float[] Template, float Yaw, float Pitch)> _samples = new();

    // camera check
    const int CalibrationSamples = 12;
    readonly List<float> _calFaces = new();
    int _calFrameWidth;
    bool _calibrating;
    CalibrationResult? _calResult;

    WriteableBitmap? _bitmap;
    int _previewPending, _analysisPending;
    Phase _phase = Phase.Idle;
    DateTime _phaseStarted, _lastSample;
    int _straight, _turnA, _turnB, _tiltUp, _tiltDown;
    float _pitchSum, _basePitch, _irisHSum, _irisVSum, _openSum;
    int _irisVCount;

    static readonly Brush Green = Freeze(new SolidColorBrush(Color.FromRgb(0x12, 0xB7, 0x6A)));
    static readonly Brush Amber = Freeze(new SolidColorBrush(Color.FromRgb(0xF7, 0x90, 0x09)));
    static readonly Brush Blue = Freeze(new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)));
    static readonly Brush Grey = Freeze(new SolidColorBrush(Color.FromRgb(0x98, 0xA2, 0xB3)));

    public RegistrationWindow(FaceWatcher watcher, FaceStore store, Brain brain, double currentMaxDistance,
                              Action<CalibrationResult> applyAndRestart)
    {
        InitializeComponent();
        _watcher = watcher;
        _store = store;
        _brain = brain;
        _currentMaxDistance = currentMaxDistance;
        _applyAndRestart = applyAndRestart;

        PrivacyText.Text = "Stored only on this PC as numeric face templates (no photos), in " + FaceStore.DatabasePath + ". Nothing is uploaded.";
        try
        {
            if (Environment.ProcessPath is string exe)
            {
                using var ico = System.Drawing.Icon.ExtractAssociatedIcon(exe);
                if (ico != null)
                    Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
        }
        catch { /* cosmetic */ }

        PreviewBorder.SizeChanged += (_, e) =>
            PreviewBorder.Clip = new RectangleGeometry(new Rect(e.NewSize), 10, 10);

        Loaded += (_, _) =>
        {
            _brain.Paused = true;
            _watcher.PreviewFrame += OnPreviewFrame;
            _watcher.Analyzed += OnAnalyzed;
            _watcher.BeginPreview();
            RefreshPeople();
            NameBox.Focus();
        };
        Closed += (_, _) =>
        {
            _watcher.PreviewFrame -= OnPreviewFrame;
            _watcher.Analyzed -= OnAnalyzed;
            _watcher.EndPreview();
            _watcher.Engine.CaptureMode = false;
            _brain.Paused = false;
        };
    }

    // ------------------------------------------------------------------ camera feed (background threads)

    void OnPreviewFrame(Frame f)
    {
        if (Interlocked.Exchange(ref _previewPending, 1) == 1) return;
        Dispatcher.BeginInvoke(() =>
        {
            try { ShowFrame(f); }
            finally { Interlocked.Exchange(ref _previewPending, 0); }
        });
    }

    void OnAnalyzed(FrameAnalysis a)
    {
        if (Interlocked.Exchange(ref _analysisPending, 1) == 1) return;
        Dispatcher.BeginInvoke(() =>
        {
            try { HandleAnalysis(a); }
            finally { Interlocked.Exchange(ref _analysisPending, 0); }
        });
    }

    void ShowFrame(Frame f)
    {
        if (_bitmap == null || _bitmap.PixelWidth != f.Width || _bitmap.PixelHeight != f.Height)
        {
            _bitmap = new WriteableBitmap(f.Width, f.Height, 96, 96, PixelFormats.Bgr32, null);
            Preview.Source = _bitmap;
            FrameGrid.Width = f.Width;
            FrameGrid.Height = f.Height;
            WaitingPanel.Visibility = Visibility.Collapsed;
        }
        _bitmap.WritePixels(new Int32Rect(0, 0, f.Width, f.Height), f.Data, f.Stride, 0);
    }

    // ------------------------------------------------------------------ analysis -> overlay, status, capture

    void HandleAnalysis(FrameAnalysis a)
    {
        DrawOverlay(a);

        int n = a.Faces.Count;
        if (n == 0) SetStatus("No face detected", Grey, "#F2F4F7", "#475467");
        else if (n == 1) SetStatus("Face detected", Green, "#ECFDF3", "#027A48");
        else SetStatus($"{n} faces detected", Amber, "#FFFAEB", "#B54708");

        var main = a.Faces.OrderByDescending(f => f.Face.W).FirstOrDefault();
        if (!_store.HasTemplates)
        {
            RecognitionText.Text = "No one registered yet";
            RecognitionText.Foreground = (Brush)FindResource("Muted");
        }
        else if (main == null)
        {
            RecognitionText.Text = "Waiting for a face...";
            RecognitionText.Foreground = (Brush)FindResource("Muted");
        }
        else if (main.Identity == FaceIdentity.Trusted)
        {
            RecognitionText.Text = $"Recognized as {main.Name}  ·  {Math.Clamp(main.Similarity, 0, 1) * 100:F0}% match";
            RecognitionText.Foreground = Green;
        }
        else if (main.Identity == FaceIdentity.Friend)
        {
            RecognitionText.Text = $"Recognized as {main.Name} (friend)  ·  {Math.Clamp(main.Similarity, 0, 1) * 100:F0}% match  ·  the duck would say hi";
            RecognitionText.Foreground = Green;
        }
        else if (main.Identity == FaceIdentity.Stranger)
        {
            RecognitionText.Text = "Not recognized — the duck would glare at this person";
            RecognitionText.Foreground = Amber;
        }
        else
        {
            RecognitionText.Text = "Identifying...";
            RecognitionText.Foreground = (Brush)FindResource("Muted");
        }

        if (_phase != Phase.Idle) Capture(a);
        else if (_calibrating) MeasureCamera(a);
    }

    void DrawOverlay(FrameAnalysis a)
    {
        Overlay.Children.Clear();
        // analysis is in full camera pixels; the preview is downscaled
        OverlayScale.ScaleX = OverlayScale.ScaleY = FrameGrid.Width / Math.Max(1, a.FrameWidth);
        foreach (var t in a.Faces)
        {
            var f = t.Face;
            Brush stroke = _phase != Phase.Idle ? Blue
                : t.Identity is FaceIdentity.Trusted or FaceIdentity.Friend ? Green
                : t.Identity == FaceIdentity.Stranger ? Amber : Grey;

            var box = new Rectangle
            {
                Width = f.W, Height = f.H, RadiusX = 10, RadiusY = 10,
                Stroke = stroke, StrokeThickness = Math.Max(2.5, a.FrameWidth / 240.0),
            };
            Canvas.SetLeft(box, f.X);
            Canvas.SetTop(box, f.Y);
            Overlay.Children.Add(box);

            foreach (var p in f.Landmarks)
            {
                double r = Math.Max(2.5, a.FrameWidth / 300.0);
                var dot = new Ellipse { Width = r * 2, Height = r * 2, Fill = stroke, Opacity = 0.9 };
                Canvas.SetLeft(dot, p.X - r);
                Canvas.SetTop(dot, p.Y - r);
                Overlay.Children.Add(dot);
            }
        }
    }

    void Capture(FrameAnalysis a)
    {
        if (a.Faces.Count == 0)
        {
            Hint("Position your face inside the oval");
            return;
        }
        if (a.Faces.Count > 1)
        {
            Hint("Make sure only you are in view");
            return;
        }

        var tf = a.Faces[0];
        if (tf.Template == null) return;
        if (tf.Face.W / a.FrameWidth < 0.08)
        {
            Hint("Move a little closer to the camera");
            return;
        }
        if ((DateTime.UtcNow - _lastSample).TotalMilliseconds < 120) return;

        // Guard against someone else swapping in half-way through.
        if (_samples.Count >= 3)
        {
            float sim = _samples.Take(3).Average(s => SFaceRecognizer.Similarity(s.Template, tf.Template));
            if (sim < 0.3f)
            {
                Hint("Hmm, that looks like someone else. Same person only, please.");
                return;
            }
        }

        float yaw = tf.Face.Yaw, pitch = tf.Face.Pitch;
        double elapsed = (DateTime.UtcNow - _phaseStarted).TotalSeconds;

        switch (_phase)
        {
            case Phase.Straight:
                if (Math.Abs(yaw) < 0.12f)
                {
                    Add(tf.Template, yaw, pitch);
                    _straight++;
                    _pitchSum += pitch;
                    if (tf.Eyes is { } eyes && eyes.EyeWidthPx >= GazeRule.MinEyeWidthPx) { _irisHSum += eyes.IrisH; _irisVSum += eyes.IrisV; _openSum += eyes.Openness; _irisVCount++; }
                    _calFaces.Add(tf.Face.W);           // your face is also the ruler for the camera check
                    _calFrameWidth = a.FrameWidth;
                    Hint("Great — hold still");
                }
                else
                {
                    Hint("Look straight at the camera");
                }
                if (_straight >= StraightNeeded)
                {
                    _basePitch = _pitchSum / _straight;
                    // How this person's head is tilted while reading THIS screen = the "looking at screen" reference.
                    if (RoleFriend.IsChecked != true) (Application.Current as App)?.SetScreenPitch(_basePitch);
                    // ...and where the eyes sit while reading it (iris model).
                    if (_irisVCount >= 3 && RoleFriend.IsChecked != true) (Application.Current as App)?.SetScreenEyes(_irisHSum / _irisVCount, _irisVSum / _irisVCount, _openSum / _irisVCount);
                    EnterPhase(Phase.Turn);
                }
                break;

            case Phase.Turn:
                if (yaw > 0.15f && yaw < 0.8f && _turnA < TurnEachNeeded) { Add(tf.Template, yaw, pitch); _turnA++; }
                else if (yaw < -0.15f && yaw > -0.8f && _turnB < TurnEachNeeded) { Add(tf.Template, yaw, pitch); _turnB++; }

                if (_turnA >= TurnEachNeeded && _turnB < TurnEachNeeded) Hint("Now slowly turn the other way");
                else if (_turnB >= TurnEachNeeded && _turnA < TurnEachNeeded) Hint("Now slowly turn the other way");
                else Hint("Slowly turn your head a little to one side");

                bool turnDone = _turnA >= TurnEachNeeded && _turnB >= TurnEachNeeded;
                bool turnGoodEnough = elapsed > 20 && _turnA + _turnB >= TurnEachNeeded;
                if (turnDone || turnGoodEnough) EnterPhase(Phase.Tilt);
                break;

            case Phase.Tilt:
                float d = pitch - _basePitch;
                if (d < -0.05f && _tiltUp < TiltEachNeeded) { Add(tf.Template, yaw, pitch); _tiltUp++; }
                else if (d > 0.05f && _tiltDown < TiltEachNeeded) { Add(tf.Template, yaw, pitch); _tiltDown++; }

                if (_tiltUp >= TiltEachNeeded && _tiltDown < TiltEachNeeded) Hint("Now tilt your chin slightly down");
                else if (_tiltDown >= TiltEachNeeded && _tiltUp < TiltEachNeeded) Hint("Now tilt your chin slightly up");
                else Hint("Tilt your chin slightly up, then down");

                bool tiltDone = _tiltUp >= TiltEachNeeded && _tiltDown >= TiltEachNeeded;
                bool tiltGoodEnough = elapsed > 20 && _tiltUp + _tiltDown >= TiltEachNeeded;
                if (tiltDone || tiltGoodEnough) Finish();
                break;
        }

        UpdateProgress();
    }

    void Add(float[] template, float yaw, float pitch)
    {
        _samples.Add((template, yaw, pitch));
        _lastSample = DateTime.UtcNow;
    }

    // ------------------------------------------------------------------ flow

    // ------------------------------------------------------------------ camera check

    void OnCheckCamera(object sender, RoutedEventArgs e)
    {
        if (_phase != Phase.Idle) return;
        _calFaces.Clear();
        _calibrating = true;
        CalibrationCard.Visibility = Visibility.Visible;
        CalMeasuring.Visibility = Visibility.Visible;
        CalResult.Visibility = Visibility.Collapsed;
        CalProgress.Value = 0;
        CalCameraName.Text = _watcher.CameraName;
        CalibrationCard.BringIntoView();
        Hint("Sit as usual and look at the camera");
    }

    void MeasureCamera(FrameAnalysis a)
    {
        if (a.Faces.Count != 1)
        {
            Hint(a.Faces.Count == 0 ? "Look at the camera" : "Only you in view, please");
            return;
        }
        var f = a.Faces[0].Face;
        if (Math.Abs(f.Yaw) > 0.15f)
        {
            Hint("Look straight at the camera");
            return;
        }
        _calFaces.Add(f.W);
        _calFrameWidth = a.FrameWidth;
        CalProgress.Value = 100.0 * _calFaces.Count / CalibrationSamples;
        Hint("Measuring... hold still");
        if (_calFaces.Count >= CalibrationSamples)
        {
            _calibrating = false;
            Hint("Position your face inside the oval");
            ShowCalibration();
        }
    }

    void ShowCalibration()
    {
        int maxW = _watcher.MaxWidth > 0 ? _watcher.MaxWidth : _calFrameWidth;
        int maxH = _watcher.MaxHeight > 0 ? _watcher.MaxHeight : (int)(_calFrameWidth * 0.75);
        var r = CameraCalibration.Compute(_watcher.CameraName, maxW, maxH, _calFrameWidth, _calFaces);
        _calResult = r;
        Log.Info($"Camera check: {r.CameraName} {r.MaxWidth}x{r.MaxHeight}, fov {r.FieldOfViewDegrees}°, reliable {r.ReliableMeters} m, recommended {r.RecommendedMeters} m");

        CalibrationCard.Visibility = Visibility.Visible;
        CalMeasuring.Visibility = Visibility.Collapsed;
        CalResult.Visibility = Visibility.Visible;
        CalCameraName.Text = string.IsNullOrWhiteSpace(r.CameraName) ? "Your webcam" : r.CameraName;
        CalResolution.Text = $"{r.MaxWidth} × {r.MaxHeight}";
        CalMegapixels.Text = $"{r.MaxWidth * (double)r.MaxHeight / 1e6:F1} megapixels";
        CalFov.Text = $"{r.FieldOfViewDegrees:F0}°";
        CalRange.Text = $"≈ {r.ReliableMeters:F1} m";
        CalSnippet.Text = FormattableString.Invariant(
            $"\"MaxDistanceMeters\": {r.RecommendedMeters},\n\"CameraFieldOfViewDegrees\": {r.FieldOfViewDegrees:F0}");
        GaugeCurrentText.Text = FormattableString.Invariant($"Current setting ({_currentMaxDistance} m)");
        CalNote.Text = r.RecommendedMeters >= _currentMaxDistance
            ? FormattableString.Invariant($"Your camera can see faces up to about {r.ReliableMeters:F1} m, but whether someone is really LOOKING can only be judged well up close. We suggest {r.RecommendedMeters} m. Apply saves this to appsettings.json and restarts the duck.")
            : (_currentMaxDistance > r.ReliableMeters
                ? FormattableString.Invariant($"Your current setting ({_currentMaxDistance} m) is further than this camera can reliably see ({r.ReliableMeters:F1} m). Expect false alarms and missed snoopers. We suggest {r.RecommendedMeters} m. Apply saves this to appsettings.json and restarts the duck.")
                : FormattableString.Invariant($"Your current setting ({_currentMaxDistance} m) is within what the camera sees ({r.ReliableMeters:F1} m), but beyond {r.RecommendedMeters} m \"is looking\" is judged from a few pixels and false alarms go up. We suggest {r.RecommendedMeters} m. Apply saves this to appsettings.json and restarts the duck."));

        // Gauge 0..8 m (laid out once the card has a width)
        void Layout()
        {
            double w = Gauge.ActualWidth;
            if (w <= 0) return;
            GaugeReliable.Width = w * Math.Min(1, r.ReliableMeters / 8);
            GaugeRecommended.Width = w * Math.Min(1, r.RecommendedMeters / 8);
            GaugeCurrent.Margin = new Thickness(Math.Clamp(w * _currentMaxDistance / 8 - 1.5, 0, w - 3), -4, 0, -4);
        }
        Gauge.SizeChanged += (_, _) => Layout();
        Dispatcher.BeginInvoke(Layout, System.Windows.Threading.DispatcherPriority.Loaded);
        CalibrationCard.BringIntoView();
    }

    void OnCalibrationApply(object sender, RoutedEventArgs e)
    {
        if (_calResult == null) return;
        ApplyCalButton.IsEnabled = false;
        _applyAndRestart(_calResult);
    }

    void OnCalibrationDismiss(object sender, RoutedEventArgs e)
    {
        _calibrating = false;
        CalibrationCard.Visibility = Visibility.Collapsed;
    }

    // ------------------------------------------------------------------ registration flow

    void OnStart(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            Message("Please enter a name first.", error: true);
            NameBox.Focus();
            return;
        }
        if (_bitmap == null)
        {
            Message("The camera isn't ready yet. Check that it's connected and allowed for desktop apps.", error: true);
            return;
        }

        _samples.Clear();
        _calFaces.Clear();
        _calibrating = false;
        _straight = _turnA = _turnB = _tiltUp = _tiltDown = 0;
        _pitchSum = 0;
        _irisVSum = 0;
        _irisHSum = 0;
        _openSum = 0;
        _irisVCount = 0;
        _watcher.Engine.CaptureMode = true;
        NameBox.IsEnabled = false;
        StartButton.IsEnabled = false;
        CancelButton.Visibility = Visibility.Visible;
        Message($"Capturing {name}... follow the steps.", error: false);
        EnterPhase(Phase.Straight);
        UpdateProgress();
    }

    void OnCancel(object sender, RoutedEventArgs e)
    {
        ResetCapture();
        Message("Capture cancelled.", error: false);
    }

    void EnterPhase(Phase phase)
    {
        _phase = phase;
        _phaseStarted = DateTime.UtcNow;
        SetStep(Step1Circle, Step1Mark, "1", phase == Phase.Straight ? 1 : phase > Phase.Straight ? 2 : 0);
        SetStep(Step2Circle, Step2Mark, "2", phase == Phase.Turn ? 1 : phase > Phase.Turn ? 2 : 0);
        SetStep(Step3Circle, Step3Mark, "3", phase == Phase.Tilt ? 1 : 0);
    }

    void Finish()
    {
        string name = NameBox.Text.Trim();
        try
        {
            bool friend = RoleFriend.IsChecked == true;
            _store.AddPerson(name, _samples, friend);
            SetStep(Step3Circle, Step3Mark, "3", 2);
            CaptureProgress.Value = 100;
            ProgressText.Text = "100%";
            Hint("All done!");
            ResetCapture(keepSteps: true);
            NameBox.Text = "";
            Message(friend ? $"✓ {name} is registered as a friend. The duck will say hi to them by name."
                           : $"✓ {name} is registered. Feisty Duck will leave them alone.", error: false, success: true);
            RefreshPeople();
            if (_calFaces.Count >= 5) ShowCalibration();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Saving registration");
            ResetCapture();
            Message("Couldn't save the registration: " + ex.Message, error: true);
        }
    }

    void ResetCapture(bool keepSteps = false)
    {
        _phase = Phase.Idle;
        _watcher.Engine.CaptureMode = false;
        NameBox.IsEnabled = true;
        StartButton.IsEnabled = true;
        CancelButton.Visibility = Visibility.Collapsed;
        if (!keepSteps)
        {
            SetStep(Step1Circle, Step1Mark, "1", 0);
            SetStep(Step2Circle, Step2Mark, "2", 0);
            SetStep(Step3Circle, Step3Mark, "3", 0);
            CaptureProgress.Value = 0;
            ProgressText.Text = "0%";
            Hint("Position your face inside the oval");
        }
    }

    void UpdateProgress()
    {
        int have = Math.Min(_straight, StraightNeeded)
                   + Math.Min(_turnA, TurnEachNeeded) + Math.Min(_turnB, TurnEachNeeded)
                   + Math.Min(_tiltUp, TiltEachNeeded) + Math.Min(_tiltDown, TiltEachNeeded);
        double pct = 100.0 * have / TotalNeeded;
        CaptureProgress.Value = pct;
        ProgressText.Text = $"{pct:F0}%";
    }

    void OnRemove(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not PersonRow row) return;
        var answer = MessageBox.Show(this,
            $"Remove {row.Name}?\n\nTheir face templates will be deleted and the duck will treat them as a stranger again.",
            "Remove registered person", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        _store.DeletePerson(row.Id);
        RefreshPeople();
        Message($"{row.Name} was removed.", error: false);
    }

    void RefreshPeople()
    {
        var rows = _store.People().Select(p => new PersonRow(
            p.Id, p.Name, Initials(p.Name),
            $"{p.TemplateCount} face templates  ·  registered {p.CreatedUtc.ToLocalTime():MMM d, yyyy}",
            p.IsFriend ? "Friend" : "Owner",
            p.IsFriend ? "#FEF3C7" : "#EEF2FF",
            p.IsFriend ? "#92400E" : "#3730A3")).ToList();
        PeopleList.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PeopleCount.Text = rows.Count == 1 ? "1 person" : $"{rows.Count} people";
    }

    // ------------------------------------------------------------------ small UI helpers

    static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1) return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return (parts[0][0].ToString() + parts[^1][0]).ToUpperInvariant();
    }

    void Hint(string text) => HintText.Text = text;

    void Message(string text, bool error, bool success = false)
    {
        MessageText.Text = text;
        MessageText.Foreground = error ? new SolidColorBrush(Color.FromRgb(0xB4, 0x23, 0x18))
            : success ? new SolidColorBrush(Color.FromRgb(0x02, 0x7A, 0x48))
            : (Brush)FindResource("Muted");
    }

    void SetStatus(string text, Brush dot, string background, string foreground)
    {
        StatusText.Text = text;
        StatusDot.Fill = dot;
        StatusPill.Background = (Brush)new BrushConverter().ConvertFromString(background)!;
        StatusText.Foreground = (Brush)new BrushConverter().ConvertFromString(foreground)!;
    }

    /// <summary>state: 0 = upcoming, 1 = active, 2 = done.</summary>
    static void SetStep(Border circle, TextBlock mark, string number, int state)
    {
        switch (state)
        {
            case 1:
                circle.Background = Blue;
                mark.Text = number;
                mark.FontFamily = new FontFamily("Segoe UI");
                mark.Foreground = Brushes.White;
                break;
            case 2:
                circle.Background = Green;
                mark.Text = "";
                mark.FontFamily = new FontFamily("Segoe MDL2 Assets");
                mark.Foreground = Brushes.White;
                break;
            default:
                circle.Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF7));
                mark.Text = number;
                mark.FontFamily = new FontFamily("Segoe UI");
                mark.Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x70, 0x85));
                break;
        }
    }

    static Brush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}
