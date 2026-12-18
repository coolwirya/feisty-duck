using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using FeistyDuck.Identity;
using FeistyDuck.Platform;
using FeistyDuck.Tracking;
using FeistyDuck.Vision;
using Frame = FeistyDuck.Vision.Frame;
using Path = System.IO.Path;

namespace FeistyDuck;

/// <summary>
/// Live gaze tester. The user labels what they're doing ("looking" / "not looking"); every analysed frame of the
/// largest face is recorded with that label: raw landmarks + every derived measurement + the duck's own verdict.
/// Numbers only - no pictures are saved. Data: %AppData%\FeistyDuck\gaze-test.csv
/// </summary>
public partial class GazeTesterWindow : Window
{
    enum Label { None, Looking, NotLooking }

    readonly FaceWatcher _watcher;
    readonly List<float[]> _looking = new(), _notLooking = new();
    /// <summary>Raw (signed) values of "looking" samples: head pitch, iris left/right, iris up/down, openness.</summary>
    readonly List<(float Pitch, float IrisH, float IrisV, float Open)> _lookingRaw = new();
    int _duckAgreeLooking, _duckAgreeNot;
    Label _label = Label.None;
    WriteableBitmap? _bitmap;
    int _previewPending, _analysisPending;
    StreamWriter? _csv;
    DateTime _nextTable;
    readonly TextBlock[,] _cells;

    public static string DataPath => Path.Combine(AppSettings.Folder, "gaze-test.csv");

    public GazeTesterWindow(FaceWatcher watcher)
    {
        InitializeComponent();
        _watcher = watcher;
        _cells = BuildTable();
        FileText.Text = "Numbers only, no pictures: " + DataPath;
        UpdateButtons();

        Loaded += (_, _) =>
        {
            _watcher.PreviewFrame += OnPreviewFrame;
            _watcher.Analyzed += OnAnalyzed;
            _watcher.BeginPreview();
        };
        Closed += (_, _) =>
        {
            _watcher.PreviewFrame -= OnPreviewFrame;
            _watcher.Analyzed -= OnAnalyzed;
            _watcher.EndPreview();
            _closed = true;
            _csv?.Dispose();
            _csv = null;
        };
        // K = looking, F = not looking, Space = pause (press once; it keeps recording that label).
        PreviewKeyDown += (_, e) =>
        {
            if (e.IsRepeat) { e.Handled = true; return; }
            if (e.Key == Key.K) SetLabel(Label.Looking);
            else if (e.Key == Key.F) SetLabel(Label.NotLooking);
            else if (e.Key == Key.Space) SetLabel(Label.None);
            else return;
            e.Handled = true;
        };
    }

    // ------------------------------------------------------------------ recording controls

    void OnLooking(object s, RoutedEventArgs e) => SetLabel(Label.Looking);
    void OnNotLooking(object s, RoutedEventArgs e) => SetLabel(Label.NotLooking);
    void OnPause(object s, RoutedEventArgs e) => SetLabel(Label.None);

    void SetLabel(Label label)
    {
        _label = label;
        UpdateButtons();
    }

    void UpdateButtons()
    {
        void Style(Button b, bool on, string color)
        {
            b.Background = on ? (Brush)new BrushConverter().ConvertFrom(color)! : Brushes.White;
            b.Foreground = on ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x34, 0x40, 0x54));
            b.BorderBrush = on ? b.Background : new SolidColorBrush(Color.FromRgb(0xD0, 0xD5, 0xDD));
        }
        Style(LookingButton, _label == Label.Looking, "#16A34A");
        Style(NotLookingButton, _label == Label.NotLooking, "#DC2626");
        Style(PauseButton, _label == Label.None, "#475467");
        UpdateCounts();
    }

    void UpdateCounts()
    {
        string state = _label switch
        {
            Label.Looking => "● RECORDING: looking (K)",
            Label.NotLooking => "● RECORDING: not looking (F)",
            _ => "paused (press K or F to record)",
        };
        CountsText.Text = $"{state}    |    looking samples: {_looking.Count}    not looking samples: {_notLooking.Count}";

        int n = _looking.Count + _notLooking.Count;
        AgreementText.Text = n == 0
            ? "Record some samples to see how often the duck agrees with you."
            : FormattableString.Invariant(
                $"Duck agreed with you: {(_duckAgreeLooking + _duckAgreeNot) * 100.0 / n:F0}%  ") +
                FormattableString.Invariant($"(caught {Pct(_duckAgreeLooking, _looking.Count)} of your 'looking', ignored {Pct(_duckAgreeNot, _notLooking.Count)} of your 'not looking'). ") +
                "Note: it needs 1 s of steady looking first, so the start of each 'looking' run counts against it.";
    }

    static string Pct(int a, int b) => b == 0 ? "-" : FormattableString.Invariant($"{a * 100.0 / b:F0}%");

    void OnClear(object s, RoutedEventArgs e)
    {
        _looking.Clear();
        _notLooking.Clear();
        _lookingRaw.Clear();
        _duckAgreeLooking = _duckAgreeNot = 0;
        _csv?.Dispose();
        _csv = null;
        try { File.Delete(DataPath); } catch (Exception ex) { Log.Error(ex, "Clearing gaze data"); }
        UpdateCounts();
        RefreshTable(force: true);
    }

    /// <summary>Your "looking" samples -> your personal reading reference (head tilt, iris position, eye openness).</summary>
    void OnUseReference(object s, RoutedEventArgs e)
    {
        if (_lookingRaw.Count < 20)
        {
            MessageBox.Show(this, "Record at least a few seconds of 'looking' (press K) with your eyes visible first.", "Gaze tester");
            return;
        }
        static float Median(IEnumerable<float> v) { var a = v.OrderBy(x => x).ToArray(); return a[a.Length / 2]; }
        float pitch = Median(_lookingRaw.Select(r => r.Pitch));
        float irisH = Median(_lookingRaw.Select(r => r.IrisH));
        float irisV = Median(_lookingRaw.Select(r => r.IrisV));
        float open = Median(_lookingRaw.Select(r => r.Open));
        var app = Application.Current as App;
        app?.SetScreenPitch(pitch);
        app?.SetScreenEyes(irisH, irisV, open);
        MessageBox.Show(this, FormattableString.Invariant(
            $"Saved your reading reference:\n  head tilt {pitch:0.000}\n  iris left/right {irisH:+0.000;-0.000}\n  iris up/down {irisV:+0.000;-0.000}\n  eye openness {open:0.000}\n\nThe duck uses it from now on."), "Gaze tester");
        RefreshTable(force: true);
    }

    void OnOpenFolder(object s, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            if (File.Exists(DataPath)) Process.Start("explorer.exe", $"/select,\"{DataPath}\"");
            else Process.Start("explorer.exe", $"\"{AppSettings.Folder}\"");
        }
        catch (Exception ex) { Log.Error(ex, "Opening gaze data folder"); }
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
        // Recording happens for every analysed frame (no dropping), drawing only when the UI is free.
        Dispatcher.BeginInvoke(() => Record(a));
        if (Interlocked.Exchange(ref _analysisPending, 1) == 1) return;
        Dispatcher.BeginInvoke(() =>
        {
            try { ShowAnalysis(a); }
            finally { Interlocked.Exchange(ref _analysisPending, 0); }
        });
    }

    void ShowFrame(Frame f)
    {
        if (_bitmap == null || _bitmap.PixelWidth != f.Width || _bitmap.PixelHeight != f.Height)
        {
            _bitmap = new WriteableBitmap(f.Width, f.Height, 96, 96, PixelFormats.Bgr32, null);
            Preview.Source = _bitmap;
            Preview.Stretch = Stretch.Fill;
            WaitingText.Visibility = Visibility.Collapsed;
        }
        _bitmap.WritePixels(new Int32Rect(0, 0, f.Width, f.Height), f.Data, f.Stride, 0);
    }

    static TrackedFace? Biggest(FrameAnalysis a) => a.Faces.Count == 0 ? null : a.Faces.MaxBy(f => f.Face.W);

    // ------------------------------------------------------------------ live verdict + overlay

    void ShowAnalysis(FrameAnalysis a)
    {
        _lastAnalysis = a;
        if (FrameGrid.Width != a.FrameWidth || FrameGrid.Height != a.FrameHeight)
        {
            FrameGrid.Width = a.FrameWidth;
            FrameGrid.Height = a.FrameHeight;
            Overlay.Width = a.FrameWidth;
            Overlay.Height = a.FrameHeight;
            MirrorTransform.CenterX = a.FrameWidth / 2.0;
        }

        Overlay.Children.Clear();
        double ink = Math.Max(2, a.FrameWidth / 320.0);
        foreach (var t in a.Faces)
        {
            var color = t.LookingNow ? Color.FromRgb(0x22, 0xC5, 0x5E) : t.Watching ? Color.FromRgb(0xF5, 0x9E, 0x0B) : Color.FromRgb(0x94, 0xA3, 0xB8);
            var box = new Rectangle { Width = t.Face.W, Height = t.Face.H, Stroke = new SolidColorBrush(color), StrokeThickness = ink, RadiusX = ink * 3, RadiusY = ink * 3 };
            Canvas.SetLeft(box, t.Face.X);
            Canvas.SetTop(box, t.Face.Y);
            Overlay.Children.Add(box);
            var dotColors = new[] { Colors.DeepSkyBlue, Colors.DeepSkyBlue, Colors.Gold, Colors.HotPink, Colors.HotPink };
            for (int i = 0; i < t.Face.Landmarks.Length && i < 5; i++)
            {
                double r = Math.Max(3, t.Face.W / 40);
                var dot = new Ellipse { Width = r * 2, Height = r * 2, Fill = new SolidColorBrush(dotColors[i]), Stroke = Brushes.Black, StrokeThickness = ink / 2 };
                Canvas.SetLeft(dot, t.Face.Landmarks[i].X - r);
                Canvas.SetTop(dot, t.Face.Landmarks[i].Y - r);
                Overlay.Children.Add(dot);
            }
            if (t.Eyes is { } eyes)
            {
                foreach (var eye in new[] { eyes.Left, eyes.Right })
                {
                    double ir = Math.Max(2, eye.EyeWidthPx * 0.2);
                    var irisDot = new Ellipse { Width = ir * 2, Height = ir * 2, Stroke = Brushes.Lime, StrokeThickness = ink };
                    Canvas.SetLeft(irisDot, eye.Iris.X - ir);
                    Canvas.SetTop(irisDot, eye.Iris.Y - ir);
                    Overlay.Children.Add(irisDot);
                    Overlay.Children.Add(new Line { X1 = eye.CornerA.X, Y1 = eye.CornerA.Y, X2 = eye.CornerB.X, Y2 = eye.CornerB.Y, Stroke = Brushes.Lime, StrokeThickness = ink / 2, Opacity = 0.7 });
                }
            }
        }

        var main = Biggest(a);
        if (main == null)
        {
            SetVerdict("no face", "", "#F2F4F7", "#344054");
        }
        else
        {
            var f = main.Face;
            float sp = _watcher.Engine.ScreenPitch;
            double meters = _watcher.FacePixelsAt(1, a.FrameWidth) / Math.Max(1, f.W);
            string who = main.Identity switch { FaceIdentity.Trusted => main.Name ?? "registered", FaceIdentity.Friend => (main.Name ?? "friend") + " (friend)", FaceIdentity.Stranger => "stranger", _ => "checking..." };
            var g = main.Gaze;
            string head = FormattableString.Invariant($"{who}, {meters:F1} m, face {f.W:F0} px") + "\n" +
                FormattableString.Invariant($"head: turn {f.Yaw:+0.00;-0.00} (±{GazeRule.HeadYaw:0.00})   up/down {f.Pitch - sp:+0.00;-0.00} (±{GazeRule.HeadPitch:0.00})   tilt {f.Roll * 180 / MathF.PI:+0;-0}° (±{GazeRule.MaxRoll * 180 / MathF.PI:0}°)");
            string eyesText = main.Eyes is { } e
                ? FormattableString.Invariant(
                    $"eyes: left/right {e.IrisH:+0.00;-0.00}   up/down {e.IrisV:+0.00;-0.00}   open {e.Openness:0.00} (min {GazeRule.MinOpenness:0.00})   eye {e.EyeWidthPx:F0} px") + "\n" +
                  FormattableString.Invariant(
                    $"gaze (head + eyes): left/right {g.GazeH:+0.00;-0.00} (±{GazeRule.GazeHLimit:0.00})   up/down {g.GazeV:+0.00;-0.00} (±{GazeRule.GazeVLimit:0.00})")
                : "eyes: too small to read (head direction only)";
            string detail = head + "\n" + eyesText;
            if (main.LookingNow) SetVerdict("LOOKING ✓", detail, "#DCFCE7", "#166534");
            else if (main.Watching) SetVerdict("caught (still counts)", detail, "#FEF3C7", "#92400E");
            else SetVerdict(g.Facing ? "facing — needs 1 s" : "not looking — " + g.Reason, detail, "#F2F4F7", "#344054");
        }

        if (DateTime.Now >= _nextTable) RefreshTable(force: false);
    }

    void SetVerdict(string text, string detail, string bg, string fg)
    {
        VerdictText.Text = text;
        VerdictDetail.Text = detail;
        VerdictBadge.Background = (Brush)new BrushConverter().ConvertFrom(bg)!;
        VerdictText.Foreground = (Brush)new BrushConverter().ConvertFrom(fg)!;
    }

    // ------------------------------------------------------------------ recording

    bool _closed;

    void Record(FrameAnalysis a)
    {
        if (_closed || _label == Label.None) return; // a frame queued just before the window closed
        var main = Biggest(a);
        if (main == null) return;
        var f = main.Face;
        float sp = _watcher.Engine.ScreenPitch;
        var values = GazeFeatures.Read(f, main.Eyes, sp);
        bool looking = _label == Label.Looking;
        (looking ? _looking : _notLooking).Add(values);
        if (looking && main.Eyes is { } le && le.EyeWidthPx >= GazeRule.MinEyeWidthPx)
            _lookingRaw.Add((f.Pitch, le.IrisH, le.IrisV, le.Openness));
        if (looking && main.LookingNow) _duckAgreeLooking++;
        if (!looking && !main.Watching) _duckAgreeNot++;

        try
        {
            if (_csv == null)
            {
                Directory.CreateDirectory(AppSettings.Folder);
                // A file from an older version (different columns) is kept aside, not mixed in.
                if (File.Exists(DataPath) && !(File.ReadLines(DataPath).FirstOrDefault() ?? "").Contains("gaze_h"))
                    File.Move(DataPath, Path.Combine(AppSettings.Folder, $"gaze-test-old-{DateTime.Now:yyyyMMdd-HHmmss}.csv"));
                bool isNew = !File.Exists(DataPath);
                _csv = new StreamWriter(DataPath, append: true) { AutoFlush = true };
                if (isNew)
                {
                    var head = new List<string> { "time", "label", "track", "identity", "meters", "frame_w", "frame_h", "screen_pitch",
                        "box_x", "box_y", "box_w", "box_h", "score" };
                    string[] pts = { "eye_l", "eye_r", "nose", "mouth_l", "mouth_r" }; // image-left / image-right
                    foreach (var p in pts) { head.Add(p + "_x"); head.Add(p + "_y"); }
                    head.AddRange(GazeFeatures.All.Select(x => x.Key));
                    head.AddRange(new[] { "duck_looking_now", "duck_watching", "duck_facing_frame", "used_eyes", "gaze_h", "gaze_v",
                        "l_iris_h", "l_iris_v", "l_open", "l_eye_w", "l_iris_x", "l_iris_y", "l_corner_a_x", "l_corner_a_y", "l_corner_b_x", "l_corner_b_y",
                        "r_iris_h", "r_iris_v", "r_open", "r_eye_w", "r_iris_x", "r_iris_y", "r_corner_a_x", "r_corner_a_y", "r_corner_b_x", "r_corner_b_y" });
                    _csv.WriteLine(string.Join(",", head));
                }
            }
            var ci = CultureInfo.InvariantCulture;
            var row = new List<string>
            {
                DateTime.Now.ToString("HH:mm:ss.fff", ci), looking ? "looking" : "not_looking", main.TrackId.ToString(ci),
                main.Identity.ToString(), (_watcher.FacePixelsAt(1, a.FrameWidth) / Math.Max(1, f.W)).ToString("F2", ci),
                a.FrameWidth.ToString(ci), a.FrameHeight.ToString(ci), sp.ToString("F4", ci),
                f.X.ToString("F1", ci), f.Y.ToString("F1", ci), f.W.ToString("F1", ci), f.H.ToString("F1", ci), f.Score.ToString("F3", ci),
            };
            for (int i = 0; i < 5; i++)
            {
                var p = i < f.Landmarks.Length ? f.Landmarks[i] : default;
                row.Add(p.X.ToString("F1", ci));
                row.Add(p.Y.ToString("F1", ci));
            }
            row.AddRange(values.Select(v => float.IsNaN(v) ? "" : v.ToString("F4", ci)));
            row.Add(main.LookingNow ? "1" : "0");
            row.Add(main.Watching ? "1" : "0");
            row.Add(main.Gaze.Facing ? "1" : "0");
            row.Add(main.Gaze.UsedEyes ? "1" : "0");
            row.Add(main.Gaze.GazeH.ToString("F4", ci));
            row.Add(main.Gaze.GazeV.ToString("F4", ci));
            foreach (var eye in main.Eyes is { } ee ? new EyeReading?[] { ee.Left, ee.Right } : new EyeReading?[] { null, null })
            {
                if (eye is not { } r) { for (int i = 0; i < 10; i++) row.Add(""); continue; }
                foreach (var v in new[] { r.IrisH, r.IrisV, r.Openness, r.EyeWidthPx, r.Iris.X, r.Iris.Y, r.CornerA.X, r.CornerA.Y, r.CornerB.X, r.CornerB.Y })
                    row.Add(v.ToString("F4", ci));
            }
            _csv.WriteLine(string.Join(",", row));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Writing gaze data");
        }
        UpdateCounts();
    }

    // ------------------------------------------------------------------ per-measurement table

    static readonly string[] Headers = { "Measurement", "Now", "Looking (avg, range)", "Not looking (avg, range)", "Best cut", "Accuracy alone" };

    TextBlock[,] BuildTable()
    {
        var widths = new[] { 2.3, 0.8, 1.5, 1.5, 1.2, 1.0 };
        foreach (var w in widths) Table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
        int rows = GazeFeatures.All.Length;
        for (int r = 0; r <= rows; r++) Table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int c = 0; c < Headers.Length; c++)
        {
            var h = new TextBlock { Text = Headers[c], FontWeight = FontWeights.SemiBold, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x70, 0x85)), Margin = new Thickness(0, 0, 8, 8), TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(h, c);
            Table.Children.Add(h);
        }

        var cells = new TextBlock[rows, Headers.Length];
        for (int r = 0; r < rows; r++)
        {
            var bg = new Border { Background = new SolidColorBrush(r % 2 == 0 ? Color.FromRgb(0xF9, 0xFA, 0xFB) : Colors.White), CornerRadius = new CornerRadius(4) };
            Grid.SetRow(bg, r + 1);
            Grid.SetColumnSpan(bg, Headers.Length);
            Table.Children.Add(bg);
            for (int c = 0; c < Headers.Length; c++)
            {
                var t = new TextBlock { FontSize = 12.5, Margin = new Thickness(c == 0 ? 6 : 0, 7, 8, 7), Foreground = new SolidColorBrush(Color.FromRgb(0x10, 0x18, 0x28)), TextWrapping = TextWrapping.Wrap };
                if (c > 0) t.FontFamily = new FontFamily("Consolas");
                Grid.SetRow(t, r + 1);
                Grid.SetColumn(t, c);
                Table.Children.Add(t);
                cells[r, c] = t;
            }
            var feat = GazeFeatures.All[r];
            cells[r, 0].Inlines.Add(new System.Windows.Documents.Run(feat.Name) { FontWeight = FontWeights.SemiBold });
            if (feat.Hint.Length > 0)
                cells[r, 0].Inlines.Add(new System.Windows.Documents.Run("\n" + feat.Hint) { FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x70, 0x85)) });
        }
        return cells;
    }

    void RefreshTable(bool force)
    {
        _nextTable = DateTime.Now.AddMilliseconds(400);
        var ci = CultureInfo.InvariantCulture;

        // Live "now" column from the latest face.
        var now = _lastNow();
        for (int r = 0; r < GazeFeatures.All.Length; r++)
        {
            var feat = GazeFeatures.All[r];
            _cells[r, 1].Text = now == null || float.IsNaN(now[r]) ? "-" : now[r].ToString(feat.Format, ci);

            var lk = _looking.Select(v => v[r]).ToArray();
            var nl = _notLooking.Select(v => v[r]).ToArray();
            _cells[r, 2].Text = Summary(lk, feat.Format);
            _cells[r, 3].Text = Summary(nl, feat.Format);
            if (lk.Length > 0 && nl.Length > 0)
            {
                var (cut, low, acc) = GazeFeatures.BestSplit(lk, nl);
                _cells[r, 4].Text = (low ? "looking ≤ " : "looking ≥ ") + cut.ToString(feat.Format, ci);
                _cells[r, 5].Text = (acc * 100).ToString("F0", ci) + "%";
                _cells[r, 5].Foreground = new SolidColorBrush(acc >= 0.9 ? Color.FromRgb(0x16, 0xA3, 0x4A) : acc >= 0.75 ? Color.FromRgb(0xD9, 0x77, 0x06) : Color.FromRgb(0xDC, 0x26, 0x26));
                _cells[r, 5].FontWeight = FontWeights.Bold;
            }
            else
            {
                _cells[r, 4].Text = "-";
                _cells[r, 5].Text = "-";
            }
        }
    }

    float[]? _lastNow()
    {
        var a = _lastAnalysis;
        var main = a == null ? null : Biggest(a);
        return main == null ? null : GazeFeatures.Read(main.Face, main.Eyes, _watcher.Engine.ScreenPitch);
    }

    FrameAnalysis? _lastAnalysis;

    static string Summary(float[] v, string fmt)
    {
        v = Array.FindAll(v, x => !float.IsNaN(x));
        if (v.Length == 0) return "-";
        var ci = CultureInfo.InvariantCulture;
        return $"{v.Average().ToString(fmt, ci)}\n{v.Min().ToString(fmt, ci)} – {v.Max().ToString(fmt, ci)}";
    }
}
