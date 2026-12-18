using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using FeistyDuck.Duck;
using FeistyDuck.Platform;

namespace FeistyDuck;

/// <summary>
/// "Make your own character": describe it, copy one prompt (instructions + the duck as SVG) for ChatGPT / Claude,
/// bring the answer back (auto-detected on the clipboard, pasted, dropped or picked), preview it doing every
/// gesture, and switch the duck to it. Nothing is written to disk until you click "Use this character".
/// </summary>
public partial class CharacterWindow : Window
{
    static readonly string[] Ideas =
    {
        "a grumpy cat with sunglasses", "a chaotic goose", "a tiny robot", "a sleepy penguin", "a dragon in a hoodie",
        "a frog in a business suit", "a raccoon bandit", "a cyber owl", "a disappointed potato",
    };

    static readonly string[] CopiedQuips =
    {
        "Copied! Off you go to the AI. Good luck... I'm irreplaceable, but sure.",
        "Copied! Go on, ask the robot to replace me. I'll be here. Judging.",
        "Copied! Tell the AI I said hi. And that I'm better.",
        "Copied! May your new character be half as feisty as me. (Unlikely.)",
    };

    readonly App? _app; // null only when rendering README images
    readonly DispatcherTimer _timer;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rng = new();
    DuckRig? _rig;
    CharacterArt _art = CharacterArt.Duck;
    string? _pendingSvg;     // the previewed character, not saved yet
    string? _lastClipboard;
    Gesture? _gesture;
    double _gestureStart, _nextGesture, _bubbleUntil;
    int _gestureIndex;

    static readonly Gesture[] Demo =
    {
        Gestures.Hello, Gestures.WatchingYou, Gestures.FingerWag, Gestures.FistShake, Gestures.PuffUp,
        Gestures.PutEmUp, Gestures.TalkToTheWing, Gestures.Tantrum, Gestures.LetItGo,
    };

    public CharacterWindow(App? app)
    {
        InitializeComponent();
        _app = app;

        foreach (var idea in Ideas)
        {
            var chip = new Button { Content = idea, Style = (Style)FindResource("Chip") };
            chip.Click += (_, _) => IdeaBox.Text = idea;
            Chips.Children.Add(chip);
        }
        foreach (var g in new[] { Gestures.Hello, Gestures.WatchingYou, Gestures.FistShake, Gestures.Tantrum, Gestures.LetItGo })
        {
            var b = new Button { Content = g.Name.Split(' ', '(')[0] == "Let" ? "Let it go" : g.Name, Style = (Style)FindResource("Chip") };
            var gesture = g;
            b.Click += (_, _) => Play(gesture);
            TryButtons.Children.Add(b);
        }

        ShowArt(_app?.CurrentCharacter ?? CharacterArt.Duck, saved: true);
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) =>
        {
            _timer.Start();
            _lastClipboard = ReadClipboard(); // don't pick up whatever was there before
        };
        Activated += (_, _) => CheckClipboard();   // coming back from the browser: look for the AI's answer
        Closed += (_, _) => _timer.Stop();
        Drop += OnDrop;
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Text) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
    }

    // ------------------------------------------------------------------ step 1: copy

    void OnCopy(object sender, RoutedEventArgs e)
    {
        string prompt = CharacterLibrary.BuildPrompt(IdeaBox.Text);
        try
        {
            Clipboard.SetText(prompt);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Copying the character prompt");
            CopiedText.Text = "Couldn't reach the clipboard. Try again?";
            return;
        }
        _lastClipboard = prompt;
        string quip = CopiedQuips[_rng.Next(CopiedQuips.Length)];
        CopiedText.Text = "✓ Copied. Now paste it into ChatGPT or Claude.";
        Say(quip, 4.5);
        _app?.Notify("Copied! Go make a monster 🦆", "Paste it into ChatGPT or Claude. It'll show you an animated preview first - tweak it, say \"final\", copy the answer and come back. Good luck... I'm irreplaceable, but sure.");
        Play(Gestures.TalkToTheWing);
    }

    void OnLink(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error(ex, "Opening link"); }
        e.Handled = true;
    }

    // ------------------------------------------------------------------ step 2: bring it back

    void CheckClipboard()
    {
        string? text = ReadClipboard();
        if (text == null || text == _lastClipboard) return;
        _lastClipboard = text;
        if (SvgCharacter.LooksLikeCharacter(text)) Preview(text, "Found it on your clipboard!");
    }

    void OnPaste(object sender, RoutedEventArgs e)
    {
        string? text = ReadClipboard();
        if (text == null) { FoundText.Text = "Your clipboard is empty. Copy the AI's answer first."; return; }
        _lastClipboard = text;
        Preview(text, "Pasted!");
    }

    void OnAddFile(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Character drawing (*.svg)|*.svg", Title = "Pick a character" };
        if (dlg.ShowDialog(this) == true) Preview(SafeRead(dlg.FileName), "Loaded " + Path.GetFileName(dlg.FileName));
    }

    void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) Preview(SafeRead(files[0]), "Dropped!");
        else if (e.Data.GetData(DataFormats.Text) is string text) Preview(text, "Dropped!");
    }

    void Preview(string? text, string how)
    {
        if (text == null) return;
        try
        {
            var svg = SvgCharacter.ExtractSvg(text) ?? throw new InvalidDataException("No drawing (<svg>...</svg>) in there. Copy the AI's whole answer, or just its SVG code.");
            var art = SvgCharacter.Load(svg, null);
            if (art.Warnings.Count >= 6)
                throw new InvalidDataException("That drawing is missing most parts (head, body, arms...). Ask the AI to keep every id from the template.");
            _pendingSvg = svg;
            ShowArt(art, saved: false);
            FoundText.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#027A48")!;
            FoundText.Text = $"🎉 {how} Meet {art.Name}. Watch it go, then click \"Use this character\".";
            UseButton.IsEnabled = true;
            Play(Gestures.Hello, $"Hi! I'm {art.Name}!");
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException)
        {
            FoundText.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#B42318")!;
            FoundText.Text = "Hmm. " + (ex is System.Xml.XmlException ? "The SVG is broken (the AI may have cut it off). Ask it to send the complete SVG again." : ex.Message);
            Say("That's not a character. That's a crime.", 3);
        }
    }

    // ------------------------------------------------------------------ step 3: use it

    void OnUse(object sender, RoutedEventArgs e)
    {
        if (_pendingSvg == null) return;
        try
        {
            var art = CharacterLibrary.Add(_pendingSvg);
            _app?.UseCharacter(art.Name);
            ShowArt(art, saved: true);
            UseButton.IsEnabled = false;
            _pendingSvg = null;
            FoundText.Text = $"✓ {art.Name} is on duty now. (Right-click it → Character to switch back.)";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Adding character");
            FoundText.Text = "Couldn't save it: " + ex.Message;
        }
    }

    void OnBackToDuck(object sender, RoutedEventArgs e)
    {
        _app?.UseCharacter(CharacterLibrary.BuiltInName);
        _pendingSvg = null;
        UseButton.IsEnabled = false;
        ShowArt(CharacterArt.Duck, saved: true);
        Play(Gestures.Hello, "I'm back, baby!");
    }

    // ------------------------------------------------------------------ preview

    void ShowArt(CharacterArt art, bool saved)
    {
        _art = art;
        PreviewHost.Children.Clear();
        _rig = new DuckRig(art);
        Canvas.SetLeft(_rig.Root, 60);
        Canvas.SetTop(_rig.Root, 10);
        PreviewHost.Children.Add(_rig.Root);
        PreviewTitle.Text = art.Name;
        PreviewSubtitle.Text = art.Source == null && !saved ? "Preview (not saved yet)"
            : art == CharacterArt.Duck ? "The original. Accept no substitutes."
            : (saved ? "Your character" : "Preview (not saved yet)") + (art.Author is { Length: > 0 } a ? " · by " + a : "");
        WarningsText.Text = art.Warnings.Count == 0 ? "" : "Heads-up: " + string.Join(" ", art.Warnings.Take(3));
        _gesture = null;
        _nextGesture = 0;
    }

    void Play(Gesture g, string? line = null)
    {
        _gesture = g;
        _gestureStart = _clock.Elapsed.TotalSeconds;
        _nextGesture = _gestureStart + g.Duration + 0.8;
        var lines = _art.Personality.For(g.Key, g.Lines);
        string? text = line ?? (lines.Length > 0 ? Pick(lines) : null);
        if (text != null) Say(text.Replace("{who}", "you"), 2.4);
    }

    string Pick(string[] a) => a[_rng.Next(a.Length)];

    void Say(string text, double seconds)
    {
        BubbleText.Text = text;
        Bubble.Visibility = Visibility.Visible;
        _bubbleUntil = _clock.Elapsed.TotalSeconds + seconds;
    }

    void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        if (now >= _nextGesture)
        {
            var g = Demo[_gestureIndex++ % Demo.Length];
            Play(g);
        }
        if (Bubble.Visibility == Visibility.Visible && now > _bubbleUntil) Bubble.Visibility = Visibility.Collapsed;

        double t = _gesture == null ? 0 : now - _gestureStart;
        var gesture = _gesture != null && t < _gesture.Duration ? _gesture : null;
        bool tracking = gesture != null && gesture != Gestures.Hello && gesture != Gestures.LetItGo;
        var pose = PosePreview.Make(gesture, t, tracking, 0.6, -0.1, now);
        if (now % 3.3 < 0.12) pose.Blink = 1;
        if (now < _bubbleUntil - 1.2) pose.Mouth = Math.Max(pose.Mouth, 0.3 + 0.6 * Math.Abs(Math.Sin(now * 14)));
        _rig?.Apply(pose, now);
    }

    static string? ReadClipboard()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
        catch (Exception) { return null; } // clipboard busy
    }

    static string? SafeRead(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 2_000_000) return null;
            return File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Reading character file");
            return null;
        }
    }
}
