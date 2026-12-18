using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using FeistyDuck.Duck;
using FeistyDuck.Platform;

namespace FeistyDuck;

public partial class MainWindow : Window
{
    const double RigLeft = 20, RigTop = 260; // RigHost position inside the 300x540 stage

    public Brain Brain { get; } = new();
    public Director Director { get; } = new();

    /// <summary>Raised on right-click so the app can show the same menu as the tray icon.</summary>
    public event Action? MenuRequested;

    readonly AppSettings _settings;
    DuckRig _duck = new();

    /// <summary>The current character rig.</summary>
    public DuckRig Rig => _duck;

    /// <summary>Swap the character (same pose, same animations, new look).</summary>
    public void SetCharacter(CharacterArt art)
    {
        if (ReferenceEquals(_duck.Art, art)) return;
        RigHost.Children.Remove(_duck.Root);
        _duck = new DuckRig(art);
        RigHost.Children.Insert(0, _duck.Root);
        _duck.Apply(_pose, _now);
        Director.Personality = art.Personality;
        Log.Info($"Character: {art.Name}" + (art.Warnings.Count > 0 ? $" ({art.Warnings.Count} fixes)" : ""));
    }
    readonly Random _rng = new();
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly ScaleTransform _rootScale = new(1, 1, DuckRig.Ground.X, DuckRig.Ground.Y);
    readonly TranslateTransform _rootMove = new();
    readonly List<Puff> _puffs = new();

    DuckPose _pose = DuckPose.Rest();
    DispatcherTimer? _frameTimer;
    IntPtr _hwnd;
    double _now, _last;
    double _worldLookX, _worldLookY, _facing = 1, _facingTarget = 1;
    double _nextBlink = 2, _blinkT = -1, _hopT = -1, _talkUntil;
    double _bubbleT = -1, _bubbleDuration;
    double _nextSteam, _nextDust, _nextDebug;
    string _cameraStatus = "starting...";
    bool _cameraOk, _cameraComplained;

    sealed class Puff
    {
        public required Ellipse Shape;
        public double X, Y, Vx, Vy, R, Grow, Life, MaxLife;
    }

    public MainWindow(AppSettings settings, double scale)
    {
        InitializeComponent();
        _settings = settings;
        Brain.MirrorCamera = settings.MirrorCamera;
        StageScale.ScaleX = StageScale.ScaleY = scale;
        DebugPanel.Visibility = settings.ShowDebug ? Visibility.Visible : Visibility.Collapsed;

        RigHost.Children.Add(_duck.Root);
        RigHost.RenderTransform = new TransformGroup { Children = { _rootScale, _rootMove } };
        RigHost.MouseLeftButtonDown += OnGrab;
        Polaroid.MouseLeftButtonUp += OnPolaroidClick;
        RigHost.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            MenuRequested?.Invoke();
        };

        // Drop a character (.svg file, or the AI's answer as text) right onto the duck.
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Text) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            string? text = null;
            try
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && new System.IO.FileInfo(files[0]).Length < 2_000_000)
                    text = System.IO.File.ReadAllText(files[0]);
                else if (e.Data.GetData(DataFormats.Text) is string t)
                    text = t;
            }
            catch (Exception ex) { Log.Error(ex, "Reading dropped character"); }
            (Application.Current as App)?.AddCharacterFromText(text);
        };

        Director.Say += text => Say(text);
        Director.Hop += StartHop;
        Brain.Acquired += () =>
        {
            if (IsBusyWithUser()) return;
            if (Brain.HiStranger)
            {
                Director.Greet(Brain, _now); // "Hi Ahmed!" / "Hi stranger!"
                return;
            }
            StartHop();
            Director.Play(_rng.NextDouble() < 0.7 ? Gestures.WatchingYou : Gestures.PuffUp, _now);
        };
        Brain.Lost += trackedFor =>
        {
            if (IsBusyWithUser()) return;
            if (Brain.TargetIsFriend)
            {
                string[] byes = { "Bye {who}!", "See ya, {who}!", "Later, {who}.", "Come back with snacks, {who}!" };
                Director.Play(Gestures.BossWave, _now, Director.Line("bye", byes, Brain));
            }
            else if (trackedFor > 3) Director.Play(Gestures.Smug, _now);
        };
        Brain.TooClose += () =>
        {
            if (IsBusyWithUser()) return;
            string[] lines = { "BACK UP!!", "Personal space!!" };
            Director.Play(_rng.NextDouble() < 0.5 ? Gestures.FistShake : Gestures.TalkToTheWing, _now, Director.Line("tooClose", lines, Brain));
        };
        Brain.GuardStarted += () =>
        {
            if (!Brain.OwnerRegistered || IsBusyWithUser()) return; // no boss registered = permanent guard, no fuss
            StartHop();
            string[] lines = { "Boss left. I'm in charge.", "Guard duty: ON.", "Nobody touches this PC." };
            Director.Play(Gestures.PuffUp, _now, Director.Line("guardOn", lines, Brain));
        };
        Brain.BossReturned += () =>
        {
            if (!IsBusyWithUser()) Director.Play(Gestures.BossWave, _now, silent: true); // quiet "welcome back"
        };

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.MakeOverlay(_hwnd);
        };
        Loaded += (_, _) =>
        {
            PlaceWindow();
            _last = _clock.Elapsed.TotalSeconds;
            // A ~30 fps timer instead of CompositionTarget.Rendering: subscribing to Rendering keeps WPF's render
            // loop spinning at the monitor refresh rate, which is very expensive for a transparent overlay window.
            _frameTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _frameTimer.Tick += OnRender;
            _frameTimer.Start();
        };

        var topmost = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        topmost.Tick += (_, _) => NativeMethods.KeepOnTop(_hwnd);
        topmost.Start();

        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.WorkArea)) PlaceWindow();
        };
    }

    // ------------------------------------------------------------------ public controls (tray menu)

    public void Perform(Gesture g) => Director.Play(g, _now);

    /// <summary>Duck size (from appsettings.json), applied live.</summary>
    public void SetScale(double scale)
    {
        if (Math.Abs(StageScale.ScaleX - scale) < 0.001) return;
        StageScale.ScaleX = StageScale.ScaleY = scale;
        // SizeChanged -> PlaceWindow keeps it in its corner / on screen
    }

    public void SetMirror(bool mirror)
    {
        Brain.MirrorCamera = mirror;
        _settings.MirrorCamera = mirror;
        _settings.Save();
    }

    public void SetDebug(bool show)
    {
        DebugPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _settings.ShowDebug = show;
        _settings.Save();
    }

    public void ResetPosition()
    {
        _settings.Left = _settings.Top = null;
        _settings.Save();
        PlaceWindow();
    }

    public void SetCameraStatus(bool ok, string message)
    {
        _cameraOk = ok;
        _cameraStatus = message;
        if (!ok && !_cameraComplained && (message.Contains("blocked") || message.Contains("No webcam")))
        {
            _cameraComplained = true;
            Say("I can't see! (camera)", 3.5);
        }
    }

    public void SayNow(string text, double seconds = 2.6) => Say(text, seconds);

    /// <summary>Animation clock (seconds), as used by the Brain.</summary>
    public double Now => _now;

    // ---- lock countdown: a little show before Windows locks; touching the PC or showing your face cancels it
    double _lockStart = -1;
    int _lockStep;
    Func<bool>? _lockCancelIf;
    Action? _lockAction, _lockCancelled;
    enum LockShow { Countdown, Curtains, Goodbye, Sleep }
    LockShow _lockShow;
    (double At, string Line)[] _lockScript = Array.Empty<(double, string)>();
    public const double LockAfterCountdown = 5.6;
    readonly TranslateTransform _curtainL = new(-150, 0), _curtainR = new(150, 0);
    readonly List<(TextBlock Z, double Born)> _zzz = new();
    double _nextZ;

    static readonly Dictionary<LockShow, (double At, string Line)[][]> LockScripts = new()
    {
        [LockShow.Countdown] = new[]
        {
            new[] { (0.0, "Boss? ...Hello?"), (1.6, "Locking up in 3..."), (2.6, "2..."), (3.6, "1..."), (4.6, "Night night, PC!") },
        },
        [LockShow.Curtains] = new[]
        {
            new[] { (0.0, "Show's over, folks!"), (2.9, "Thank you! You've been great!"), (4.5, "*locks the doors*") },
            new[] { (0.0, "And that's a wrap!"), (2.9, "No encores. Goodnight!"), (4.5, "*click*") },
        },
        [LockShow.Goodbye] = new[]
        {
            new[] { (0.0, "Boss left? Locking up!"), (1.9, "Bye bye, PC!"), (3.6, "Mwah! See you later!") },
            new[] { (0.0, "Everybody out!"), (1.9, "See you later, alligator!"), (3.6, "In a while, crocodile!") },
        },
        [LockShow.Sleep] = new[]
        {
            new[] { (0.0, "*yaaawn*"), (1.9, "Nap time... locking up..."), (3.6, "Zzz...") },
            new[] { (0.0, "*yaaawn* Nobody here?"), (1.9, "Then I'm off duty..."), (3.6, "Zzz... honk... zzz") },
        },
    };

    void BuildCurtains()
    {
        Curtains.Children.Clear();
        foreach (var (move, left) in new[] { (_curtainL, true), (_curtainR, false) })
        {
            var panel = new Canvas { RenderTransform = move };
            double x0 = left ? 0 : 140;
            // Deep red velvet with folds and a gold tie-band
            var cloth = new Path
            {
                Data = Geometry.Parse(FormattableString.Invariant(
                    $"M {x0},18 L {x0 + 140},18 L {x0 + 140},300 Q {x0 + 122},292 {x0 + 105},300 Q {x0 + 87},292 {x0 + 70},300 Q {x0 + 52},292 {x0 + 35},300 Q {x0 + 17},292 {x0},300 Z")),
                Fill = new SolidColorBrush(Color.FromRgb(0xB3, 0x1B, 0x2B)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x5E, 0x0B, 0x14)), StrokeThickness = 3,
            };
            panel.Children.Add(cloth);
            for (int i = 1; i < 4; i++)
                panel.Children.Add(new Path
                {
                    Data = Geometry.Parse(FormattableString.Invariant($"M {x0 + 35 * i},22 Q {x0 + 35 * i + 6},160 {x0 + 35 * i},296")),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x7A, 0x0F, 0x1C)), StrokeThickness = 3, Opacity = 0.8,
                });
            panel.Children.Add(new Path
            {
                Data = Geometry.Parse(FormattableString.Invariant($"M {x0},190 L {x0 + 140},190")),
                Stroke = new SolidColorBrush(Color.FromRgb(0xF5, 0xC5, 0x42)), StrokeThickness = 6, Opacity = 0.9,
            });
            Curtains.Children.Add(panel);
        }
        // Valance (top) with gold trim
        Curtains.Children.Add(new Path
        {
            Data = Geometry.Parse("M 0,0 L 280,0 L 280,24 Q 262,36 245,24 Q 227,36 210,24 Q 192,36 175,24 Q 157,36 140,24 Q 122,36 105,24 Q 87,36 70,24 Q 52,36 35,24 Q 17,36 0,24 Z"),
            Fill = new SolidColorBrush(Color.FromRgb(0x8E, 0x12, 0x20)),
            Stroke = new SolidColorBrush(Color.FromRgb(0xF5, 0xC5, 0x42)), StrokeThickness = 3,
        });
    }

    /// <summary>Plays a lock show without locking (menu: Make it do... / preview).</summary>
    public void PreviewLockShow() => StartLockCountdown(() => false, () => { }, () => { });

    public void StartLockCountdown(Func<bool> cancelIf, Action onLock, Action onCancel)
    {
        _lockStart = _now;
        _lockStep = 0;
        _lockCancelIf = cancelIf;
        _lockAction = onLock;
        _lockCancelled = onCancel;
        _lockShow = (LockShow)_rng.Next(4);
        var scripts = LockScripts[_lockShow];
        _lockScript = scripts[_rng.Next(scripts.Length)];
        _nextZ = 0;
        if (_lockShow == LockShow.Curtains)
        {
            if (Curtains.Children.Count == 0) BuildCurtains();
            _curtainL.X = -150;
            _curtainR.X = 150;
            Curtains.Visibility = Visibility.Visible;
        }
        var gesture = _lockShow switch
        {
            LockShow.Curtains => Gestures.Hello,
            LockShow.Goodbye => Gestures.Goodbye,
            LockShow.Sleep => Gestures.FallAsleep,
            _ => Gestures.LockUp,
        };
        if (gesture != Gestures.FallAsleep) StartHop();
        Director.Play(gesture, _now, silent: true);
        Log.Info($"Lock show: {_lockShow}");
    }

    void EndLockShow()
    {
        _lockStart = -1;
        Curtains.Visibility = Visibility.Collapsed;
        foreach (var (z, _) in _zzz) Particles.Children.Remove(z);
        _zzz.Clear();
    }

    void UpdateZzz(double t)
    {
        for (int i = _zzz.Count - 1; i >= 0; i--)
        {
            var (z, born) = _zzz[i];
            double age = _now - born;
            if (age > 2.4) { Particles.Children.Remove(z); _zzz.RemoveAt(i); continue; }
            Canvas.SetLeft(z, 190 + age * 22 + Math.Sin(age * 4) * 6);
            Canvas.SetTop(z, 330 - age * 40);
            z.Opacity = Math.Min(1, 2.4 - age);
            z.FontSize = 16 + age * 9;
        }
        if (_lockShow == LockShow.Sleep && _lockStart >= 0 && t > 2.4 && _now >= _nextZ)
        {
            _nextZ = _now + 0.55;
            var z = new TextBlock
            {
                Text = "Z", FontFamily = new FontFamily("Comic Sans MS"), FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x3B, 0x5B, 0xDB)),
            };
            Particles.Children.Add(z);
            _zzz.Add((z, _now));
        }
    }

    void UpdateLockCountdown()
    {
        if (_lockStart < 0)
        {
            if (_zzz.Count > 0) UpdateZzz(0);
            return;
        }
        double t = _now - _lockStart;
        UpdateZzz(t);
        if (_lockShow == LockShow.Curtains)
        {
            // curtains swish shut between 1.2 s and 2.6 s (ease-in-out)
            double u = Math.Clamp((t - 1.2) / 1.4, 0, 1);
            u = u * u * (3 - 2 * u);
            _curtainL.X = -150 * (1 - u);
            _curtainR.X = 150 * (1 - u);
        }
        if (t > 0.4 && _lockCancelIf?.Invoke() == true)
        {
            EndLockShow();
            string[] lines = { "Oh! You're here. Never mind!", "Phew. Thought you left me.", "Abort! Abort! Boss detected." };
            Director.Play(Gestures.BossWave, _now, Director.Line("lockCancelled", lines, Brain));
            _lockCancelled?.Invoke();
            return;
        }
        while (_lockStep < _lockScript.Length && t >= _lockScript[_lockStep].At)
        {
            double until = _lockStep + 1 < _lockScript.Length ? _lockScript[_lockStep + 1].At : LockAfterCountdown + 0.4;
            Say(_lockScript[_lockStep].Line, Math.Max(0.9, until - _lockScript[_lockStep].At - 0.15));
            _lockStep++;
        }
        if (t >= LockAfterCountdown)
        {
            var action = _lockAction;
            EndLockShow();
            action?.Invoke();
        }
    }

    // ------------------------------------------------------------------ gatcha polaroid

    string? _polaroidPath;
    double _polaroidT = -1;
    const double PolaroidSeconds = 15;

    /// <summary>Pop a clickable polaroid of the snooper above the duck.</summary>
    public void ShowGatcha(string path)
    {
        try
        {
            var img = new System.Windows.Media.Imaging.BitmapImage();
            img.BeginInit();
            img.UriSource = new Uri(path);
            img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; // don't lock the file
            img.DecodePixelWidth = 320;
            img.EndInit();
            img.Freeze();
            PolaroidImage.Source = img;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Loading gatcha thumbnail");
            return;
        }
        _polaroidPath = path;
        _polaroidT = 0;
        PolaroidTilt.Angle = _rng.NextDouble() < 0.5 ? -7 : 6;
        Polaroid.Visibility = Visibility.Visible;
        Say("GATCHA!", 2.2);
    }

    void UpdatePolaroid(double dt)
    {
        if (_polaroidT < 0) return;
        _polaroidT += dt;
        double s = _polaroidT < 0.3 ? BackOut(_polaroidT / 0.3) : 1;
        double fade = _polaroidT > PolaroidSeconds ? 1 - (_polaroidT - PolaroidSeconds) / 0.4 : 1;
        if (fade <= 0)
        {
            HidePolaroid();
            return;
        }
        PolaroidScale.ScaleX = PolaroidScale.ScaleY = s;
        Polaroid.Opacity = fade;
    }

    void HidePolaroid()
    {
        _polaroidT = -1;
        Polaroid.Visibility = Visibility.Collapsed;
        PolaroidImage.Source = null;
    }

    void OnPolaroidClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_polaroidPath == null) return;
        var path = _polaroidPath;
        HidePolaroid();
        new PhotoPreviewWindow(path).Show();
    }

    // ------------------------------------------------------------------ dragging

    void OnGrab(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        double startLeft = Left, startTop = Top;
        Director.Play(Gestures.Dragged, _now);
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // mouse was already released
        }

        bool moved = Math.Abs(Left - startLeft) > 3 || Math.Abs(Top - startTop) > 3;
        Director.Stop(_now);
        if (moved)
        {
            Director.Play(Gestures.Landed, _now);
            _settings.Left = Left;
            _settings.Top = Top;
            _settings.Save();
        }
        else
        {
            Director.Play(Gestures.Poked, _now);
        }
    }

    bool IsBusyWithUser() => Director.Current == Gestures.Dragged;

    void PlaceWindow()
    {
        if (ActualWidth <= 0) return;
        double w = ActualWidth, h = ActualHeight;

        if (_settings.Left is double l && _settings.Top is double t)
        {
            // Keep it reachable if a monitor was unplugged.
            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
            double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
            Left = Math.Clamp(l, vl - w * 0.5, vr - w * 0.5);
            Top = Math.Clamp(t, vt - h * 0.5, vb - h * 0.5);
        }
        else
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Right - w - 12;
            Top = wa.Bottom - h + 4;
        }
    }

    // ------------------------------------------------------------------ the 60 fps loop

    void OnRender(object? sender, EventArgs e)
    {
        double t = _clock.Elapsed.TotalSeconds;
        if (t - _last < 0.01) return;
        long t0 = Stopwatch.GetTimestamp();
        try { Tick(t); }
        finally { Stats.Render(Stopwatch.GetTimestamp() - t0); Stats.MaybeFlush(); }
    }

    void Tick(double t)
    {
        _now = t;
        double dt = Math.Clamp(_now - _last, 0, 0.1);
        _last = _now;

        Brain.Update(_now);
        Director.Update(_now, Brain);
        UpdateLockCountdown();
        bool tracking = Brain.Tracking;

        // Where to look (world space), then turn to face that side.
        double kLook = tracking ? 9 : 3.5;
        _worldLookX = Damp(_worldLookX, Brain.LookX, kLook, dt);
        _worldLookY = Damp(_worldLookY, Brain.LookY, kLook, dt);
        double flipAt = tracking ? 0.15 : 0.6;
        if (Director.Current != Gestures.Dragged)
        {
            if (_worldLookX > flipAt) _facingTarget = 1;
            else if (_worldLookX < -flipAt) _facingTarget = -1;
        }
        _facing = Damp(_facing, _facingTarget, 12, dt);

        double lx = _worldLookX * _facingTarget, ly = _worldLookY;
        double pointAngle = Math.Clamp(Math.Atan2(ly * 0.9 - 0.45, Math.Abs(lx) + 0.35) * 180 / Math.PI, -70, 35);
        double pointReach = 0.6 + 0.4 * Math.Min(1, Math.Abs(lx) * 1.4);

        // Base pose
        var target = DuckPose.Rest();
        target.LookX = lx;
        target.LookY = ly;
        if (tracking)
        {
            target.ArmRAngle = pointAngle;
            target.ArmRReach = pointReach;
            target.HandR = Hand.Point;
            target.LeftOnHip();
            target.Anger = 0.85;
            target.Lid = 0.3;
            target.Tail = Math.Sin(_now * 9) * 12;
            target.FootR = Math.Max(0, Math.Sin(_now * 8)) * 4; // impatient tapping
            target.HeadTilt = lx * 6;
        }
        else
        {
            bool boss = Brain.OwnerPresent;
            target.Anger = boss ? 0.05 : 0.3;
            target.Lid = boss ? 0.08 : 0.18;
            target.Tail = Math.Sin(_now * 2) * 6;
            target.HeadTilt = Math.Sin(_now * 0.8) * 3;
            target.ArmRJitter = Math.Sin(_now * 1.7) * 3;
            target.ArmLJitter = Math.Sin(_now * 1.7 + 1) * 3;
        }

        target.Cap = Brain.Guarding && Brain.OwnerRegistered ? 1 : 0;

        var gesture = Director.Current;
        gesture?.Apply(ref target, _now - Director.StartedAt, new GestureContext(lx, ly, pointAngle, pointReach));

        Smooth(target, dt);

        // Blinking
        double blink = 0;
        if (_blinkT < 0 && _now > _nextBlink) _blinkT = 0;
        if (_blinkT >= 0)
        {
            _blinkT += dt;
            double u = _blinkT / 0.14;
            if (u >= 1)
            {
                _blinkT = -1;
                _nextBlink = _now + (_rng.NextDouble() < 0.15 ? 0.12 : 2 + _rng.NextDouble() * 4);
            }
            else
            {
                blink = 1 - Math.Abs(u * 2 - 1);
            }
        }

        var shown = _pose;
        shown.Blink = blink;
        if (_now < _talkUntil) shown.Mouth = Math.Max(shown.Mouth, 0.3 + 0.7 * Math.Abs(Math.Sin(_now * 16)));
        _duck.Apply(shown, _now);

        // Whole-body: breathing, hop, facing flip
        double sx = 1 - 0.008 * Math.Sin(_now * 2.4), sy = 1 + 0.018 * Math.Sin(_now * 2.4), hopY = 0;
        if (_hopT >= 0)
        {
            _hopT += dt;
            double u = _hopT / 0.36;
            if (u < 1)
            {
                hopY = -32 * Math.Sin(Math.PI * u);
                sy *= 1 + 0.06 * Math.Sin(Math.PI * u);
            }
            else if (u < 1.45)
            {
                double v = (u - 1) / 0.45;
                sy *= 1 - 0.12 * Math.Sin(Math.PI * v);
                sx *= 1 + 0.1 * Math.Sin(Math.PI * v);
            }
            else
            {
                _hopT = -1;
            }
        }
        _rootScale.ScaleX = _facing * sx;
        _rootScale.ScaleY = sy;
        _rootMove.Y = hopY;

        // Steam out of the head when furious, dust when stomping
        if (_pose.Rage > 0.55 && _now > _nextSteam)
        {
            _nextSteam = _now + 0.07;
            bool left = _rng.NextDouble() < 0.5;
            var p = ToStage(left ? 84 : 176, 64);
            Spawn(p.X, p.Y, (left ? -1 : 1) * (20 + _rng.NextDouble() * 30), -70 - _rng.NextDouble() * 40, 6, 22, 0.9, "#FFFFFF", "#C8C8C8");
        }
        if (gesture?.KicksUpDust == true && _now > _nextDust)
        {
            _nextDust = _now + 0.1;
            var p = ToStage(_rng.NextDouble() < 0.5 ? 100 : 160, 262);
            Spawn(p.X, p.Y, (_rng.NextDouble() - 0.5) * 140, -20 - _rng.NextDouble() * 30, 5, 18, 0.7, "#E9DFC9", "#CDBF9F");
        }
        UpdatePuffs(dt);
        UpdateBubble(dt);
        UpdatePolaroid(dt);

        // Smooth 30 fps while it's acting out, a relaxed 15 fps while it's calmly idling (saves CPU:
        // transparent overlay windows are partly rendered on the CPU).
        bool busy = tracking || gesture != null || _lockStart >= 0 || _zzz.Count > 0 || _hopT >= 0 || _bubbleT >= 0 || _puffs.Count > 0 || (_polaroidT >= 0 && _polaroidT < 0.5)
                    || Math.Abs(_facing - _facingTarget) > 0.02;
        var interval = TimeSpan.FromMilliseconds(busy ? 33 : 66);
        if (_frameTimer != null && _frameTimer.Interval != interval) _frameTimer.Interval = interval;

        if (DebugPanel.Visibility == Visibility.Visible && _now > _nextDebug)
        {
            _nextDebug = _now + 0.1; // near-instant live stats
            DebugText.Text =
                $"cam: {_cameraStatus}\n" +
                $"faces: {Brain.FaceCount}  looking: {Brain.WatcherCount}  snoops: {Brain.StrangerCount}\n" +
                $"boss: {(!Brain.OwnerRegistered ? "not registered" : Brain.OwnerPresent ? Brain.OwnerName ?? "here" : $"away {Brain.OwnerAwayFor:F0}s")}" +
                $"{(Brain.Guarding ? "  GUARDING" : "")}\n" +
                $"{(tracking ? $"GLARING {_now - Brain.TrackingSince:F0}s" : "calm")}  {gesture?.Name ?? ""}" +
                (FeistyDuck.Identity.FaceEngine.Diagnostics is { Length: > 0 } d ? "\n" + d : "");
        }
    }

    void Smooth(in DuckPose t, double dt)
    {
        double arm = K(18, dt), med = K(10, dt), slow = K(6, dt);
        ref var p = ref _pose;
        p.LookX = L(p.LookX, t.LookX, K(14, dt));
        p.LookY = L(p.LookY, t.LookY, K(14, dt));
        p.HeadTilt = L(p.HeadTilt, t.HeadTilt, med);
        p.HeadX = L(p.HeadX, t.HeadX, med);
        p.HeadY = L(p.HeadY, t.HeadY, med);
        p.ArmRAngle = L(p.ArmRAngle, t.ArmRAngle, arm);
        p.ArmRReach = L(p.ArmRReach, t.ArmRReach, arm);
        p.ArmLAngle = L(p.ArmLAngle, t.ArmLAngle, arm);
        p.ArmLReach = L(p.ArmLReach, t.ArmLReach, arm);
        p.Lid = L(p.Lid, t.Lid, K(14, dt));
        p.Anger = L(p.Anger, t.Anger, slow);
        p.Surprise = L(p.Surprise, t.Surprise, med);
        p.Mouth = L(p.Mouth, t.Mouth, K(20, dt));
        p.Rage = L(p.Rage, t.Rage, K(2.5, dt));
        p.Puff = L(p.Puff, t.Puff, med);
        p.Lean = L(p.Lean, t.Lean, med);
        p.BobY = L(p.BobY, t.BobY, K(20, dt));
        p.FootL = L(p.FootL, t.FootL, K(25, dt));
        p.FootR = L(p.FootR, t.FootR, K(25, dt));
        p.Tail = L(p.Tail, t.Tail, med);
        p.Cap = L(p.Cap, t.Cap, K(9, dt));
        p.HandR = t.HandR;
        p.HandL = t.HandL;
        p.ArmRJitter = t.ArmRJitter;
        p.ArmLJitter = t.ArmLJitter;
        p.HeadJitter = t.HeadJitter;
    }

    static double K(double k, double dt) => 1 - Math.Exp(-k * dt);
    static double L(double a, double b, double f) => a + (b - a) * f;
    static double Damp(double a, double b, double k, double dt) => L(a, b, K(k, dt));

    Point ToStage(double x, double y) => new(
        RigLeft + DuckRig.Ground.X + (x - DuckRig.Ground.X) * _rootScale.ScaleX,
        RigTop + DuckRig.Ground.Y + (y - DuckRig.Ground.Y) * _rootScale.ScaleY + _rootMove.Y);

    // ------------------------------------------------------------------ hop / bubble / particles

    void StartHop()
    {
        if (_hopT < 0) _hopT = 0;
    }

    void Say(string text, double seconds = 2.4)
    {
        BubbleText.Text = text;
        _bubbleT = 0;
        _bubbleDuration = seconds + text.Length * 0.03;
        _talkUntil = _now + Math.Min(1.0, 0.25 + text.Length * 0.04);
    }

    void UpdateBubble(double dt)
    {
        if (_bubbleT < 0) return;
        _bubbleT += dt;
        double u = _bubbleT / 0.22;
        double scale = u < 1 ? BackOut(u) : 1;
        double opacity = 1;
        if (_bubbleT > _bubbleDuration)
        {
            opacity = 1 - (_bubbleT - _bubbleDuration) / 0.25;
            if (opacity <= 0)
            {
                opacity = 0;
                _bubbleT = -1;
            }
        }
        BubbleScale.ScaleX = BubbleScale.ScaleY = scale;
        Bubble.Opacity = opacity;
    }

    static double BackOut(double u)
    {
        const double c1 = 2.0, c3 = c1 + 1;
        double v = u - 1;
        return 1 + c3 * v * v * v + c1 * v * v;
    }

    void Spawn(double x, double y, double vx, double vy, double r, double grow, double life, string fill, string stroke)
    {
        if (_puffs.Count > 60) return;
        var e = new Ellipse
        {
            Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fill)),
            Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(stroke)),
            StrokeThickness = 1.5,
        };
        Particles.Children.Add(e);
        _puffs.Add(new Puff { Shape = e, X = x, Y = y, Vx = vx, Vy = vy, R = r, Grow = grow, Life = life, MaxLife = life });
    }

    void UpdatePuffs(double dt)
    {
        for (int i = _puffs.Count - 1; i >= 0; i--)
        {
            var p = _puffs[i];
            p.Life -= dt;
            if (p.Life <= 0)
            {
                Particles.Children.Remove(p.Shape);
                _puffs.RemoveAt(i);
                continue;
            }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vx *= Math.Exp(-2 * dt);
            p.R += p.Grow * dt;
            p.Shape.Width = p.Shape.Height = p.R * 2;
            Canvas.SetLeft(p.Shape, p.X - p.R);
            Canvas.SetTop(p.Shape, p.Y - p.R);
            p.Shape.Opacity = 0.85 * p.Life / p.MaxLife;
        }
    }
}
