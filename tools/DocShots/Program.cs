using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using FeistyDuck;
using FeistyDuck.Duck;
using FeistyDuck.Identity;
using FeistyDuck.Tracking;

namespace DocShots;

/// <summary>
/// Renders the README images from Feisty Duck's real duck rig, gestures and windows, composited on a
/// simulated, empty Windows-style desktop. Faces in "photos" are illustrated silhouettes, not real people.
/// </summary>
static class Program
{
    static string Out = "docs/images";

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--iris-check") { IrisCheck(args[1]); return; }
        if (args.Length >= 1 && args[0] == "--lock-test") { LockTest(); return; }
        if (args.Length >= 1 && args[0] == "--lines-test") { LinesTest(args.Length > 1 ? args[1] : null); return; }
        if (args.Length >= 2 && args[0] == "--char-test") { CharTest(args[1], args.Length > 2 ? args[2] : null); return; }
        bool rigOnly = args.Contains("--rig-only"); // duck images only: no windows are opened
        args = args.Where(x => x != "--rig-only").ToArray();
        bool socialOnly = args.Contains("--social");
        args = args.Where(x => x != "--social").ToArray();
        if (args.Length > 0) Out = args[0];
        Directory.CreateDirectory(Out);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (socialOnly) // only the GitHub social preview + square logo
        {
            SocialPreview();
            app.Shutdown();
            return;
        }
        if (rigOnly)
        {
            Hero();
            SocialPreview();
            Gestures_Sheet();
            GuardMode();
            HiStrangerLadder();
            CharacterGallery();
            LockShows();
            AiFlow();
            ShareFlow();
            FeaturesMenu();
            CharacterMenu();
            CharacterWindowShot();
            app.Shutdown();
            return;
        }

        Hero();
        SocialPreview();
        Gestures_Sheet();
        GuardMode();
        Gatcha();
        Dragged();
        TrackingInfo();
        PhotoPreview();
        Registration();
        HiStrangerLadder();
        FeaturesMenu();
        CharacterMenu();
        CharacterGallery();
        LockShows();
        CharacterWindowShot();
        AiFlow();
        ShareFlow();
        GifFrames();

        app.Shutdown();
        Console.WriteLine("done -> " + System.IO.Path.GetFullPath(Out));
    }

    // =====================================================================================================
    //  Scenes
    // =====================================================================================================

    static void Hero()
    {
        var pose = Pose(Gestures.WatchingYou, 3.0, tracking: true, lx: 0.7, ly: -0.15);
        var desk = Desktop(1100, 640, out var place);
        place(Duck(pose, facing: -1, bubble: "I'm watching you."), 0.9, 0, 0);
        Save(desk, "hero.png");
    }

    /// <summary>
    /// GitHub link thumbnail (Settings → General → Social preview): exactly 1280×640, with the important parts
    /// kept away from the edges. Also a square logo (640×640) for avatars / store listings.
    /// </summary>
    static void SocialPreview()
    {
        var pose = Pose(Gestures.WatchingYou, 3.0, tracking: true, lx: 0.7, ly: -0.15);
        TextBlock Text(string s, string font, double size, string color, FontWeight weight) => new()
        {
            Text = s, FontFamily = new FontFamily(font), FontSize = size, FontWeight = weight, Foreground = Brush(color),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x06, 0x1B, 0x44), BlurRadius = 18, ShadowDepth = 3, Opacity = 0.55 },
        };

        // ---- 1280×640 social preview: name + tagline on the left, the duck on the right
        var card = Desktop(1280, 640, out _, taskbar: false);
        var duck = Duck(pose, facing: -1, bubble: "I'm watching you.");
        duck.LayoutTransform = new ScaleTransform(1.5, 1.5);
        Canvas.SetLeft(duck, 770);
        Canvas.SetTop(duck, 640 - 34 - 540 * 1.5);
        card.Children.Add(duck);

        var text = new StackPanel { Width = 700 };
        text.Children.Add(Text("Feisty Duck", "Segoe UI Black", 112, "#FFFFFF", FontWeights.Black));
        var accent = new Border { Width = 150, Height = 10, CornerRadius = new CornerRadius(5), Background = Brush("#FFC93C"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 4, 0, 26) };
        text.Children.Add(accent);
        var tagline = Text("The desktop duck that yells at people who peek at your screen.", "Segoe UI", 35, "#EAF3FF", FontWeights.SemiBold);
        tagline.TextWrapping = TextWrapping.Wrap;
        tagline.LineHeight = 46;
        tagline.Margin = new Thickness(6, 0, 40, 30);
        text.Children.Add(tagline);
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0) };
        foreach (var c in new[] { "Windows", "100% offline", "Open source · MIT" })
            chips.Children.Add(new Border
            {
                Background = Brush("#33FFFFFF"), BorderBrush = Brush("#66FFFFFF"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(20),
                Padding = new Thickness(18, 7, 18, 9), Margin = new Thickness(0, 0, 12, 0),
                Child = new TextBlock { Text = c, FontFamily = new FontFamily("Segoe UI"), FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
            });
        text.Children.Add(chips);
        text.Measure(new Size(700, double.PositiveInfinity));
        Canvas.SetLeft(text, 84);
        Canvas.SetTop(text, (640 - text.DesiredSize.Height) / 2 - 6);
        card.Children.Add(text);
        SaveVisual(card, 1280, 640, "social-preview.png", null, 0, 1);

        // ---- 640×640 logo: the duck with its name underneath
        var logo = Desktop(640, 640, out _, taskbar: false);
        var d2 = Duck(Pose(null, 0, tracking: true, lx: 0.7, ly: -0.15), facing: -1, bubble: null);
        d2.LayoutTransform = new ScaleTransform(1.55, 1.55);
        Canvas.SetLeft(d2, (640 - 300 * 1.55) / 2 + 26);
        Canvas.SetTop(d2, 500 - 540 * 1.55);
        logo.Children.Add(d2);
        var name = Text("Feisty Duck", "Segoe UI Black", 76, "#FFFFFF", FontWeights.Black);
        name.Width = 640;
        name.TextAlignment = TextAlignment.Center;
        Canvas.SetTop(name, 512);
        logo.Children.Add(name);
        SaveVisual(logo, 640, 640, "logo.png", null, 0, 1);
    }

    static void Gestures_Sheet()
    {
        var shots = new (string Title, string Caption, Gesture? G, double T, bool Tracking, double Cap)[]
        {
            ("Calm", "You're at your desk", null, 0, false, 0),
            ("Pointing", "Snooper spotted", null, 0, true, 0),
            ("I'm watching you", "Two fingers to its eyes...", Gestures.WatchingYou, 0.7, true, 0),
            ("...and at you", "...then at the snooper", Gestures.WatchingYou, 1.5, true, 0),
            ("Finger wag", "\"Nuh-uh.\"", Gestures.FingerWag, 1.0, true, 0),
            ("Fist shake", "\"#@$%&!\" (head turns red)", Gestures.FistShake, 1.3, true, 0),
            ("Put 'em up", "Boxing stance + jabs", Gestures.PutEmUp, 1.25, true, 0),
            ("Come here", "Beckoning fingers", Gestures.Beckon, 0.1, true, 0),
            ("Talk to the wing", "Not listening~", Gestures.TalkToTheWing, 1.0, true, 0),
            ("Puff up", "\"You lookin' at me?\"", Gestures.PuffUp, 1.2, true, 0),
            ("Tantrum", "Stomping, steam", Gestures.Tantrum, 1.12, true, 1),
            ("Keep walking", "Gloats when they leave", Gestures.Smug, 1.2, false, 1),
        };
        int cols = 4, cw = 300, ch = 300;
        var sheet = new Canvas { Width = cols * cw, Height = (shots.Length + cols - 1) / cols * ch, Background = Brush("#F4F5F7") };
        for (int i = 0; i < shots.Length; i++)
        {
            var s = shots[i];
            var cell = new Border
            {
                Width = cw - 16, Height = ch - 16, CornerRadius = new CornerRadius(14), Background = Brushes.White,
                BorderBrush = Brush("#E4E7EC"), BorderThickness = new Thickness(1),
            };
            var grid = new Grid();
            var pose = Pose(s.G, s.T, s.Tracking, 0.7, -0.15);
            pose.Cap = s.Cap;
            var rig = new DuckRig();
            rig.Apply(pose, 0.3);
            // Wider canvas around the rig so outstretched arms aren't clipped
            var frame = new Canvas { Width = 380, Height = 290 };
            Canvas.SetLeft(rig.Root, 60);
            Canvas.SetTop(rig.Root, 6);
            frame.Children.Add(rig.Root);
            var vb = new Viewbox { Child = frame, Width = 270, Height = 206, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 18, 0, 0) };
            grid.Children.Add(vb);
            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 16) };
            label.Children.Add(new TextBlock { Text = s.Title, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold, FontSize = 17, Foreground = Brush("#101828"), HorizontalAlignment = HorizontalAlignment.Center });
            label.Children.Add(new TextBlock { Text = s.Caption, FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Foreground = Brush("#667085"), HorizontalAlignment = HorizontalAlignment.Center });
            grid.Children.Add(label);
            if (s.G == Gestures.Tantrum)
                foreach (var (x, y, r) in new[] { (100.0, 40.0, 8.0), (82, 22, 11), (182, 36, 9), (200, 18, 12), (104, 222, 7), (178, 224, 8) })
                    grid.Children.Add(Puff(x, y, r, y > 200 ? "#E9DFC9" : "#F1F5F9", y > 200 ? "#CDBF9F" : "#94A3B8"));
            cell.Child = grid;
            Canvas.SetLeft(cell, i % cols * cw + 8);
            Canvas.SetTop(cell, i / cols * ch + 8);
            sheet.Children.Add(cell);
        }
        Save(sheet, "gestures.png");
    }

    /// <summary>"Hi stranger": the staring ladder, from hello to "let it go".</summary>
    static void HiStrangerLadder()
    {
        var steps = new (string Title, string Caption, Gesture G, double T, string Bubble, bool Tracking, bool Steam)[]
        {
            ("0 s", "Friend looks at your screen", Gestures.Hello, 0.35, "Hi Ahmed!", false, false),
            ("10 s", "Still staring", Gestures.FingerWag, 1.0, "Okay Ahmed, that's enough.", true, false),
            ("20 s", "Still staring...", Gestures.PuffUp, 1.2, "LAST warning, Ahmed!", true, false),
            ("25 s", "Pissed", Gestures.Tantrum, 1.12, "THAT'S IT, AHMED!!", true, true),
            ("~34 s", "Lets it go (leaves them alone)", Gestures.LetItGo, 1.6, "Fine. Stare. See if I care.", false, false),
        };
        var grid = new WrapPanel { Width = 3 * 376, Background = Brush("#F4F5F7") };
        foreach (var s in steps)
        {
            var pose = Pose(s.G, s.T, s.Tracking, 0.7, -0.15);
            grid.Children.Add(Panel(s.Title, s.Caption, Duck(pose, -1, s.Bubble, steam: s.Steam)));
        }
        var stranger = Pose(Gestures.Hello, 0.12, false, 0.7, -0.15);
        grid.Children.Add(Panel("Not registered?", "Strangers get their own hellos", Duck(stranger, -1, "Hi stranger!")));
        Save(grid, "hi-stranger.png");
    }

    /// <summary>Right-click the duck -> Features: live switches with ticks (drawn like the Windows 11 menu).</summary>
    static void FeaturesMenu() => MenuShot(character: false);
    static void CharacterMenu() => MenuShot(character: true);

    /// <summary>Right-click menu with Features (or Character) open, drawn like the Windows 11 menu.</summary>
    static void MenuShot(bool character)
    {
        var desk = Desktop(1100, 700, out var place);
        var pose = Pose(null, 0, tracking: false, lx: -0.6, ly: 0.1, boss: true);
        CharacterArt art = character ? CatArt() : CharacterArt.Duck;
        place(Duck(pose, 1, null, art: art), 0.9, 0, 30);

        StackPanel Menu(params (string Text, bool Check, bool Arrow, bool Bold, bool Highlight, bool Separator)[] items)
        {
            var sp = new StackPanel();
            foreach (var it in items)
            {
                if (it.Separator)
                {
                    sp.Children.Add(new Border { Height = 1, Background = Brush("#E4E4E7"), Margin = new Thickness(4, 4, 4, 4) });
                    continue;
                }
                var row = new Grid { Height = 30 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                var bg = new Border { CornerRadius = new CornerRadius(4), Background = it.Highlight ? Brush("#E5EFFC") : Brushes.Transparent, Margin = new Thickness(4, 1, 4, 1) };
                Grid.SetColumnSpan(bg, 4);
                row.Children.Add(bg);
                if (it.Check)
                {
                    var tick = new TextBlock { Text = "\uE73E", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, Foreground = Brush("#1F1F1F"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                    row.Children.Add(tick);
                }
                var label = new TextBlock { Text = it.Text, FontFamily = new FontFamily("Segoe UI"), FontSize = 13.5, FontWeight = it.Bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Brush("#1F1F1F"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 24, 0) };
                Grid.SetColumn(label, 1);
                row.Children.Add(label);
                if (it.Arrow)
                {
                    var arrow = new TextBlock { Text = "\uE76C", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Brush("#555"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                    Grid.SetColumn(arrow, 3);
                    row.Children.Add(arrow);
                }
                sp.Children.Add(row);
            }
            return sp;
        }

        Border Shell(UIElement content) => new Border
        {
            Background = Brush("#F9F9F9"), BorderBrush = Brush("#D4D4D8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(0, 4, 0, 4), Child = content,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.25, Direction = 270 },
        };

        var main = Shell(Menu(
            ("Feisty Duck", false, false, true, false, false),
            ("", false, false, false, false, true),
            ("Face registration...", false, false, true, false, false),
            ("Character", false, true, true, character, false),
            ("Features", false, true, true, !character, false),
            ("Gaze tester...", false, false, false, false, false),
            ("Make it do...", false, true, false, false, false),
            ("Open gatcha photos", false, false, false, false, false),
            ("Edit settings (appsettings.json)", false, false, false, false, false),
            ("", false, false, false, false, true),
            ("Flip left/right pointing", false, false, false, false, false),
            ("Move back to corner", false, false, false, false, false),
            ("Hide duck", false, false, false, false, false),
            ("Show tracking info", true, false, false, false, false),
            ("Start with Windows", true, false, false, false, false),
            ("", false, false, false, false, true),
            ("Exit", false, false, false, false, false)));
        Canvas.SetLeft(main, 90); Canvas.SetTop(main, 150); desk.Children.Add(main);
        main.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double mainW = main.DesiredSize.Width;
        double subTop = 150 + 30 + 9 + 30 + (character ? 0 : 30);

        if (character)
        {
            var sub = Shell(Menu(
                ("Duck (the original)", false, false, false, false, false),
                ("Grumpy Cat", true, false, false, false, false),
                ("", false, false, false, false, true),
                ("Make your own (ChatGPT / Claude)...", false, false, true, true, false),
                ("Paste character from clipboard", false, false, false, false, false),
                ("Add character file (.svg)...", false, false, false, false, false),
                ("", false, false, false, false, true),
                ("Copy this character (to share)", false, false, false, false, false),
                ("Save this character as a file (.svg)...", false, false, false, false, false),
                ("Remove a character", false, true, false, false, false)));
            Canvas.SetLeft(sub, 90 + mainW - 6); Canvas.SetTop(sub, subTop); desk.Children.Add(sub);
            AddCursor(desk, 90 + mainW + 140, subTop + 4 + 30 * 2 + 9 + 12);
            Save(desk, "character-menu.png");
            return;
        }

        var feat = Shell(Menu(
            ("Hi stranger (greet, warn, then let it go)", true, false, false, false, false),
            ("Gatcha photos of snoopers", false,false, false, false, false),
            ("Show photo above the duck", true, false, false, false, false),
            ("Guard even while I'm here", false, false, false, true, false),
            ("Lock the PC when I'm away", false, false, false, false, false),
            ("Preview the lock show (doesn't lock)", false, false, false, false, false),
            ("", false, false, false, false, true),
            ("Duck size", false, true, false, false, false),
            ("Guard duty after I'm away for", false, true, false, false, false),
            ("Lock the PC after I'm away for", false, true, false, false, false),
            ("Watch distance", false, true, false, false, false)));
        var dist = Shell(Menu(
            ("1 m", false, false, false, false, false),
            ("1.5 m", false, false, false, false, false),
            ("2 m (recommended)", true, false, false, false, false),
            ("3 m", false, false, false, false, false),
            ("4.5 m", false, false, false, false, false)));
        Canvas.SetLeft(feat, 90 + mainW - 6); Canvas.SetTop(feat, subTop); desk.Children.Add(feat);
        feat.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(dist, 90 + mainW - 6 + feat.DesiredSize.Width - 6); Canvas.SetTop(dist, subTop + 6 * 30 + 9 + 3 * 30); desk.Children.Add(dist);
        AddCursor(desk, 90 + mainW + 120, subTop + 4 + 30 * 3 + 12);
        Save(desk, "features-menu.png");
    }

    static void AddCursor(Canvas desk, double x, double y)
    {
        var cursor = new Path
        {
            Data = Geometry.Parse("M 0,0 L 0,24 L 6,18 L 10,28 L 14,26 L 10,17 L 18,17 Z"),
            Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1.5,
        };
        Canvas.SetLeft(cursor, x);
        Canvas.SetTop(cursor, y);
        desk.Children.Add(cursor);
    }

    static CharacterArt? _cat;
    static CharacterArt CatArt() => _cat ??= SvgCharacter.Load(File.ReadAllText(System.IO.Path.Combine(RepoRoot, "docs", "characters", "grumpy-cat.svg")), "grumpy-cat.svg");
    static string RepoRoot => System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));

    /// <summary>Duck and Grumpy Cat side by side: same gestures, different look.</summary>
    static void CharacterGallery()
    {
        var shots = new (string Title, Gesture? G, double T, bool Tracking, string Bubble, string CatBubble)[]
        {
            ("Hello", Gestures.Hello, 0.35, false, "Hi Ahmed!", "Oh. It's Ahmed. Great."),
            ("Picked up", Gestures.Dragged, 0.5, false, "Not the feathers!", "Not the fur!"),
            ("Pissed", Gestures.Tantrum, 1.12, true, "THAT'S IT!!", "HISSSSS!!"),
            ("Let it go", Gestures.LetItGo, 1.6, false, "Fine. Stare.", "Whatever. (I care.)"),
        };
        var grid = new WrapPanel { Width = 4 * 376, Background = Brush("#F4F5F7") };
        foreach (var (art, label) in new[] { (CharacterArt.Duck, "Duck"), (CatArt(), "Grumpy Cat") })
            foreach (var s2 in shots)
            {
                var pose = Pose(s2.G, s2.T, s2.Tracking, 0.7, -0.15);
                grid.Children.Add(Panel($"{label}: {s2.Title}", label == "Duck" ? "built in" : "made with AI from the duck",
                    Duck(pose, -1, label == "Duck" ? s2.Bubble : s2.CatBubble, steam: s2.G == Gestures.Tantrum, art: art)));
            }
        Save(grid, "characters.png");
    }

    /// <summary>The four lock shows.</summary>
    static void LockShows()
    {
        var row = new WrapPanel { Width = 4 * 376, Background = Brush("#F4F5F7") };
        var count = Pose(Gestures.LockUp, 2.9, false, 0, -0.1);
        row.Children.Add(Panel("Countdown", "3... 2... 1... on its fingers", Duck(count, 1, "2...")));
        var bye = Pose(Gestures.Goodbye, 0.4, false, 0, -0.1);
        row.Children.Add(Panel("Goodbye", "Waves, blows a kiss", Duck(bye, 1, "Bye bye, PC!")));
        var sleep = Pose(Gestures.FallAsleep, 4.5, false, 0, 0.5);
        var sleepy = Duck(sleep, 1, "Zzz...");
        foreach (var (x, y, size) in new[] { (190.0, 300.0, 18.0), (212, 270, 24), (238, 236, 30) })
            sleepy.Children.Add(new TextBlock { Text = "Z", FontFamily = new FontFamily("Comic Sans MS"), FontWeight = FontWeights.Bold, FontSize = size, Foreground = Brush("#3B5BDB"), Margin = new Thickness(x, y, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });
        row.Children.Add(Panel("Falling asleep", "Yawns, nods off", sleepy));
        var curtain = Pose(Gestures.Hello, 0.3, false, 0, -0.1);
        var theatre = Duck(curtain, 1, "Show's over, folks!");
        theatre.Children.Add(Curtains(0.55));
        row.Children.Add(Panel("Curtains", "Show's over: curtains close", theatre));
        Save(row, "lock-shows.png");
    }

    /// <summary>Theatre curtains like the app's (closed = 0..1), sized for the 300x540 stage.</summary>
    static Canvas Curtains(double closed)
    {
        var c = new Canvas { Width = 280, Height = 300, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, ClipToBounds = true };
        foreach (var left in new[] { true, false })
        {
            var panel = new Canvas { RenderTransform = new TranslateTransform((left ? -150 : 150) * (1 - closed), 0) };
            double x0 = left ? 0 : 140;
            panel.Children.Add(new Path
            {
                Data = Geometry.Parse(FormattableString.Invariant($"M {x0},18 L {x0 + 140},18 L {x0 + 140},300 Q {x0 + 122},292 {x0 + 105},300 Q {x0 + 87},292 {x0 + 70},300 Q {x0 + 52},292 {x0 + 35},300 Q {x0 + 17},292 {x0},300 Z")),
                Fill = Brush("#B31B2B"), Stroke = Brush("#5E0B14"), StrokeThickness = 3,
            });
            for (int i = 1; i < 4; i++)
                panel.Children.Add(new Path { Data = Geometry.Parse(FormattableString.Invariant($"M {x0 + 35 * i},22 Q {x0 + 35 * i + 6},160 {x0 + 35 * i},296")), Stroke = Brush("#7A0F1C"), StrokeThickness = 3, Opacity = 0.8 });
            panel.Children.Add(new Path { Data = Geometry.Parse(FormattableString.Invariant($"M {x0},190 L {x0 + 140},190")), Stroke = Brush("#F5C542"), StrokeThickness = 6, Opacity = 0.9 });
            c.Children.Add(panel);
        }
        c.Children.Add(new Path
        {
            Data = Geometry.Parse("M 0,0 L 280,0 L 280,24 Q 262,36 245,24 Q 227,36 210,24 Q 192,36 175,24 Q 157,36 140,24 Q 122,36 105,24 Q 87,36 70,24 Q 52,36 35,24 Q 17,36 0,24 Z"),
            Fill = Brush("#8E1220"), Stroke = Brush("#F5C542"), StrokeThickness = 3,
        });
        return c;
    }

    /// <summary>The real "Make your own character" window, rendered without being shown, with the cat previewed.</summary>
    static void CharacterWindowShot()
    {
        var w = new CharacterWindow(null);
        var content = (FrameworkElement)w.Content;
        w.Content = null;
        var host = new Border { Width = 980, Height = 640, Background = Brush("#F4F5F7"), Child = content };
        host.Measure(new Size(980, 640));
        host.Arrange(new Rect(0, 0, 980, 640));
        host.UpdateLayout();
        typeof(CharacterWindow).GetMethod("Preview", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(w, new object[] { File.ReadAllText(System.IO.Path.Combine(RepoRoot, "docs", "characters", "grumpy-cat.svg")), "Found it on your clipboard!" });
        ((TextBox)w.FindName("IdeaBox")).Text = "a grumpy cat";
        T(w, "CopiedText").Text = "✓ Copied. Now paste it into ChatGPT or Claude.";
        // pose the preview mid-"hello"
        var rig = (DuckRig)typeof(CharacterWindow).GetField("_rig", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!;
        rig.Apply(Pose(Gestures.Hello, 0.35, false, 0.6, -0.1), 0.3);
        T(w, "BubbleText").Text = "Hi! I'm Grumpy Cat!";
        ((UIElement)w.FindName("Bubble")).Visibility = Visibility.Visible;
        host.UpdateLayout();
        SaveVisual(host, 980, 640, "character-window.png", null);
        w.Close();
    }

    /// <summary>How it works, in 3 pictures: copy -> any AI chat -> paste back. (Generic chat, no product UI.)</summary>
    static void AiFlow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brush("#F4F5F7") };
        FrameworkElement Card(string step, string title, UIElement body)
        {
            var sp = new StackPanel { Width = 330, Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock { Text = step, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = 13, Foreground = Brush("#2563EB") });
            sp.Children.Add(new TextBlock { Text = title, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold, FontSize = 18, Foreground = Brush("#101828"), Margin = new Thickness(0, 2, 0, 10) });
            sp.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(14), BorderBrush = Brush("#E4E7EC"), BorderThickness = new Thickness(1), Padding = new Thickness(14), Height = 300, Child = body });
            return sp;
        }
        TextBlock Mono(string t, string color = "#C9D1D9") => new() { Text = t, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, Foreground = Brush(color), TextWrapping = TextWrapping.Wrap };

        var copy = new StackPanel();
        copy.Children.Add(new TextBlock { Text = "What should it be?", FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold, FontSize = 13 });
        copy.Children.Add(new Border { BorderBrush = Brush("#D0D5DD"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 6, 0, 12), Child = new TextBlock { Text = "a grumpy cat", FontSize = 13 } });
        copy.Children.Add(new Border { Background = Brush("#2563EB"), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 9, 14, 9), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "📋  Copy for ChatGPT / Claude", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13 } });
        var toast = new Border { Background = Brush("#1F2937"), CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Margin = new Thickness(0, 22, 0, 0) };
        var tsp = new StackPanel();
        tsp.Children.Add(new TextBlock { Text = "Copied! Go make a monster 🦆", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13 });
        tsp.Children.Add(new TextBlock { Text = "Paste it into ChatGPT or Claude. Good luck... I'm irreplaceable, but sure.", Foreground = Brush("#D1D5DB"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        toast.Child = tsp;
        copy.Children.Add(toast);

        var chat = new StackPanel();
        chat.Children.Add(new Border { Background = Brush("#EFF4FF"), CornerRadius = new CornerRadius(12), Padding = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 250, Child = new TextBlock { Text = "Redraw it as: a grumpy cat ... (instructions + the duck's SVG)", FontSize = 12, TextWrapping = TextWrapping.Wrap } });
        chat.Children.Add(new TextBlock { Text = "AI", FontWeight = FontWeights.Bold, FontSize = 12, Foreground = Brush("#667085"), Margin = new Thickness(0, 8, 0, 4) });
        chat.Children.Add(new Border { Background = Brush("#F2F4F7"), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6, 10, 6), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = "▶ Animated preview: tail wags, arms wave, mouth talks. What should I change?", FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 250 } });
        chat.Children.Add(new Border { Background = Brush("#EFF4FF"), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, Child = new TextBlock { Text = "Grumpier! ...ok, final", FontSize = 12 } });
        var code = new StackPanel();
        code.Children.Add(Mono("<svg viewBox=\"-30 -10 320 290\">"));
        code.Children.Add(Mono("  <metadata>{ \"name\": \"Grumpy Cat\" ...", "#7EE787"));
        code.Children.Add(Mono("  <g id=\"head\"> ...ears, fur... </g>"));
                code.Children.Add(Mono("  <g id=\"arm-right\"> ...paw... </g>"));
        code.Children.Add(Mono("</svg>"));
        chat.Children.Add(new Border { Background = Brush("#0D1117"), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = code });
        chat.Children.Add(new TextBlock { Text = "📋 Copy", FontSize = 12, Foreground = Brush("#667085"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) });

        var result = new Grid();
        var cat = Duck(Pose(Gestures.Hello, 0.35, false, 0.6, -0.1), 1, "Hi! I'm Grumpy Cat!", art: CatArt());
        cat.LayoutTransform = new ScaleTransform(0.62, 0.62);
        cat.Margin = new Thickness(0, -95, 0, 0);
        result.Children.Add(cat);

        row.Children.Add(Card("STEP 1", "Copy the duck", copy));
        row.Children.Add(Card("STEP 2", "Ask any AI chat", chat));
        row.Children.Add(Card("STEP 3", "Paste it back. Ta-da!", result));
        Save(row, "make-your-own.png");
    }

    /// <summary>Sharing a character, in 3 pictures: copy / save -> send it -> the friend pastes or drops it.</summary>
    static void ShareFlow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brush("#F4F5F7") };
        FrameworkElement Card(string step, string title, UIElement body)
        {
            var sp = new StackPanel { Width = 330, Margin = new Thickness(14) };
            sp.Children.Add(new TextBlock { Text = step, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = 13, Foreground = Brush("#2563EB") });
            sp.Children.Add(new TextBlock { Text = title, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold, FontSize = 18, Foreground = Brush("#101828"), Margin = new Thickness(0, 2, 0, 10) });
            sp.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(14), BorderBrush = Brush("#E4E7EC"), BorderThickness = new Thickness(1), Padding = new Thickness(14), Height = 300, ClipToBounds = true, Child = body });
            return sp;
        }
        TextBlock Ui(string t, double size = 12.5, string color = "#101828", bool bold = false) => new()
        {
            Text = t, FontFamily = new FontFamily("Segoe UI"), FontSize = size, Foreground = Brush(color),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
        };
        Border FileChip() => new()
        {
            Background = Brushes.White, BorderBrush = Brush("#D0D5DD"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 12, 7), HorizontalAlignment = HorizontalAlignment.Left,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new Border { Width = 26, Height = 30, CornerRadius = new CornerRadius(4), Background = Brush("#FFF4D6"), BorderBrush = Brush("#E8B92A"), BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 0, 9, 0),
                                 Child = new TextBlock { Text = "svg", FontFamily = new FontFamily("Segoe UI"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brush("#8A6A00"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } },
                    new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Ui("Grumpy Cat.svg", 12.5, bold: true), Ui("drawing + colours + all its lines", 11, "#667085") } },
                },
            },
        };
        Grid Cat(Gesture g, double t, string bubble)
        {
            var cat = Duck(Pose(g, t, false, 0.6, -0.1), 1, bubble, art: CatArt());
            cat.LayoutTransform = new ScaleTransform(0.45, 0.45);
            cat.Margin = new Thickness(0, -62, 0, 0);
            cat.VerticalAlignment = VerticalAlignment.Bottom;
            return cat;
        }

        // 1) the two menu items, with the character that's on screen
        var you = new Grid();
        var menu = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        menu.Children.Add(Ui("Right-click → Character", 12, "#667085"));
        var items = new StackPanel();
        items.Children.Add(new Border { Background = Brush("#E5EEFB"), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 6, 10, 6), Child = Ui("Copy this character (to share)") });
        items.Children.Add(new Border { Padding = new Thickness(10, 6, 10, 6), Child = Ui("Save this character as a file (.svg)...") });
        menu.Children.Add(new Border { Background = Brush("#F9F9F9"), BorderBrush = Brush("#D0D5DD"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(4), Margin = new Thickness(0, 6, 0, 0), Child = items });
        you.Children.Add(Cat(Gestures.Hello, 0.35, "Copied! Send me to a friend."));
        you.Children.Add(menu);

        // 2) any chat or e-mail (generic, no product UI)
        var send = new StackPanel();
        send.Children.Add(new Border { Background = Brush("#EFF4FF"), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 7, 10, 7), HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 250, Child = Ui("You need this on your desktop. Meet my cat.") });
        send.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Child = FileChip() });
        send.Children.Add(Ui("or paste the copied text:", 11.5, "#667085"));
        ((TextBlock)send.Children[^1]).Margin = new Thickness(0, 14, 0, 6);
        ((TextBlock)send.Children[^1]).HorizontalAlignment = HorizontalAlignment.Right;
        var code = new StackPanel();
        foreach (var (t, c) in new[] { ("<svg viewBox=\"-30 -10 320 290\">", "#C9D1D9"), ("  <metadata>{ \"name\": \"Grumpy Cat\" ...", "#7EE787"), ("  <g id=\"head\"> ... </g>", "#C9D1D9"), ("</svg>", "#C9D1D9") })
            code.Children.Add(new TextBlock { Text = t, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, Foreground = Brush(c) });
        send.Children.Add(new Border { Background = Brush("#0D1117"), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = code });
        send.Children.Add(new Border { Background = Brush("#F2F4F7"), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Child = Ui("Ha! Sending it to the whole office.") });

        // 3) the friend's side
        var friend = new Grid();
        var how = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        how.Children.Add(Ui("Character → Paste character from clipboard", 12, bold: true));
        how.Children.Add(Ui("or drop the .svg file onto the duck", 12, "#667085"));
        friend.Children.Add(Cat(Gestures.Hello, 0.35, "Ta-da! I'm Grumpy Cat now."));
        friend.Children.Add(how);

        row.Children.Add(Card("STEP 1", "Copy it, or save it as a file", you));
        row.Children.Add(Card("STEP 2", "Send it to a friend", send));
        row.Children.Add(Card("STEP 3", "They paste or drop it. Same cat!", friend));
        Save(row, "share-character.png");
    }

    static void GuardMode()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brush("#F4F5F7") };
        var calm = Pose(null, 0, tracking: false, lx: -0.3, ly: 0.1, boss: true);
        var guard = Pose(Gestures.PuffUp, 1.2, tracking: false, lx: 0.3, ly: -0.1);
        guard.Cap = 1;
        row.Children.Add(Panel("You're at your desk", "Calm. Keeps a quiet eye on you.", Duck(calm, 1, null)));
        row.Children.Add(Panel($"You've been away {30} s", "Security cap on: guard duty.", Duck(guard, 1, "Boss left. I'm in charge.")));
        Save(row, "guard-mode.png");
    }

    static void Gatcha()
    {
        string photo = System.IO.Path.Combine(Out, "gatcha-example.jpg");
        SnooperPhoto(photo);
        var pose = Pose(Gestures.FistShake, 1.3, tracking: true, lx: 0.7, ly: -0.15);
        pose.Cap = 1;
        var desk = Desktop(1100, 640, out var place);
        var duck = Duck(pose, facing: -1, bubble: "GATCHA!", polaroid: Load(photo), steam: true);
        place(duck, 0.9, 0, 0);
        Save(desk, "gatcha-popup.png");
    }

    static void Dragged()
    {
        var pose = Pose(Gestures.Dragged, 0.0785, tracking: false, lx: 0, ly: 0);
        var desk = Desktop(1000, 620, out var place, taskbar: true);
        var duck = Duck(pose, 1, "HEY! PUT ME DOWN!");
        place(duck, 0.9, -360, -60);
        // mouse cursor grabbing the duck
        var cursor = new Path
        {
            Data = Geometry.Parse("M 0,0 L 0,24 L 6,18 L 10,28 L 14,26 L 10,17 L 18,17 Z"),
            Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1.5,
        };
        Canvas.SetLeft(cursor, 500);
        Canvas.SetTop(cursor, 440);
        desk.Children.Add(cursor);
        Save(desk, "dragged.png");
    }

    static void TrackingInfo()
    {
        var pose = Pose(null, 0, tracking: true, lx: 0.7, ly: -0.15);
        pose.Cap = 1;
        var duck = Duck(pose, -1, null);
        var info = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(2),
            Background = Brush("#CC000000"), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 3, 5, 3),
            Child = new TextBlock
            {
                FontFamily = new FontFamily("Consolas"), FontSize = 11, Foreground = Brush("#9EF59E"),
                Text = "cam: Camera on\nfaces: 2  looking: 1  snoops: 1\nboss: away 47s  GUARDING\nGLARING 3s  I'm watching you",
            },
        };
        ((Grid)duck).Children.Add(info);
        var desk = Desktop(900, 620, out var place);
        place(duck, 1.0, -40, 0);
        Save(desk, "tracking-info.png");
    }

    static void PhotoPreview()
    {
        string photo = System.IO.Path.Combine(Out, "gatcha-example.jpg");
        var w = new PhotoPreviewWindow(System.IO.Path.GetFullPath(photo)) { Left = -20000, Top = -20000, ShowActivated = false };
        w.Show();
        w.UpdateLayout();
        var content = (FrameworkElement)w.Content;
        var whenText = (TextBlock)w.FindName("WhenText");
        whenText.Text = "Thursday 17 December 2026, 10:46:56";
        content.UpdateLayout();
        var desk = Desktop((int)content.ActualWidth + 160, (int)content.ActualHeight + 120, out _, taskbar: false);
        var brush = new VisualBrush(content) { Stretch = Stretch.None };
        var r = new Rectangle { Width = content.ActualWidth, Height = content.ActualHeight, Fill = brush };
        Canvas.SetLeft(r, 80);
        Canvas.SetTop(r, 50);
        desk.Children.Add(r);
        Save(desk, "photo-preview.png");
        w.Close();
    }

    static void Registration()
    {
        // Real registration window with illustrative data (no camera, no real names).
        var store = new FaceStore();
        var engine = new FaceEngine(store);
        var watcher = new FaceWatcher(engine);
        Set(watcher, "CameraName", "HP True Vision 5MP Camera");
        Set(watcher, "MaxWidth", 2560);
        Set(watcher, "MaxHeight", 1920);
        var w = new RegistrationWindow(watcher, store, new Brain(), 2.0, _ => { }) { Left = -20000, Top = -20000, ShowActivated = false };
        w.Show();
        // Let the window finish loading (it reads the real people list on Loaded), THEN replace everything with demo data.
        w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        w.UpdateLayout();

        T(w, "PrivacyText").Text = @"Stored only on this PC as numeric face templates (no photos), in %LocalAppData%\FeistyDuck\faces.db. Nothing is uploaded.";
        var preview = (Image)w.FindName("Preview");
        preview.Source = SilhouetteFrame();
        ((FrameworkElement)w.FindName("FrameGrid")).Width = 640;
        ((FrameworkElement)w.FindName("FrameGrid")).Height = 480;
        ((UIElement)w.FindName("WaitingPanel")).Visibility = Visibility.Collapsed;
        var overlay = (Canvas)w.FindName("Overlay");
        var box = new Rectangle { Width = 150, Height = 180, RadiusX = 10, RadiusY = 10, Stroke = Brush("#2563EB"), StrokeThickness = 3 };
        Canvas.SetLeft(box, 245);
        Canvas.SetTop(box, 118);
        overlay.Children.Add(box);

        ((Border)w.FindName("StatusPill")).Background = Brush("#ECFDF3");
        T(w, "StatusText").Text = "Face detected";
        T(w, "StatusText").Foreground = Brush("#027A48");
        ((Ellipse)w.FindName("StatusDot")).Fill = Brush("#12B76A");
        T(w, "RecognitionText").Text = "Recognized as Alex  ·  84% match";
        T(w, "RecognitionText").Foreground = Brush("#12B76A");
        T(w, "HintText").Text = "Slowly turn your head a little to one side";
        ((TextBox)w.FindName("NameBox")).Text = "Ahmed";
        ((RadioButton)w.FindName("RoleFriend")).IsChecked = true;

        var setStep = typeof(RegistrationWindow).GetMethod("SetStep", BindingFlags.NonPublic | BindingFlags.Static)!;
        setStep.Invoke(null, new object[] { w.FindName("Step1Circle"), w.FindName("Step1Mark"), "1", 2 });
        setStep.Invoke(null, new object[] { w.FindName("Step2Circle"), w.FindName("Step2Mark"), "2", 1 });
        ((ProgressBar)w.FindName("CaptureProgress")).Value = 55;
        T(w, "ProgressText").Text = "55%";
        T(w, "MessageText").Text = "Capturing Ahmed... follow the steps.";
        ((UIElement)w.FindName("StartButton")).IsEnabled = false;
        ((UIElement)w.FindName("CancelButton")).Visibility = Visibility.Visible;

        var people = (ItemsControl)w.FindName("PeopleList");
        people.ItemsSource = new[]
        {
            new RegistrationWindow.PersonRow(1, "Alex", "AL", "22 face templates  ·  registered Dec 17, 2026", "Owner", "#EEF2FF", "#3730A3"),
            new RegistrationWindow.PersonRow(2, "Sam", "SA", "22 face templates  ·  registered Dec 17, 2026", "Friend", "#FEF3C7", "#92400E"),
        };
        ((UIElement)w.FindName("EmptyText")).Visibility = Visibility.Collapsed;
        T(w, "PeopleCount").Text = "2 people";

        // Camera check card, computed by the real calibration code from a 389 px face at 2560 px wide.
        var faces = (List<float>)Get(w, "_calFaces");
        faces.AddRange(new float[] { 380, 389, 395, 386, 392 });
        SetField(w, "_calFrameWidth", 2560);
        typeof(RegistrationWindow).GetMethod("ShowCalibration", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(w, null);

        w.UpdateLayout();
        // Let the gauge (laid out on Loaded) settle
        w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        w.UpdateLayout();

        // The right column scrolls in the real window; compose both columns at full height for the picture.
        var rootGrid = (Grid)w.Content;
        var left = (FrameworkElement)rootGrid.Children[0];
        var right = (FrameworkElement)((ScrollViewer)rootGrid.Children[1]).Content;
        double pad = 24, gap = 24;
        var compose = new Canvas
        {
            Width = pad + left.ActualWidth + gap + right.ActualWidth + pad,
            Height = pad + Math.Max(left.ActualHeight, right.ActualHeight) + pad,
            Background = Brush("#F4F5F7"),
        };
        var lr = new Rectangle { Width = left.ActualWidth, Height = left.ActualHeight, Fill = new VisualBrush(left) { Stretch = Stretch.None } };
        Canvas.SetLeft(lr, pad); Canvas.SetTop(lr, pad); compose.Children.Add(lr);
        var rr = new Rectangle { Width = right.ActualWidth, Height = right.ActualHeight, Fill = new VisualBrush(right) { Stretch = Stretch.None } };
        Canvas.SetLeft(rr, pad + left.ActualWidth + gap); Canvas.SetTop(rr, pad); compose.Children.Add(rr);
        Save(compose, "registration.png");
        var card = (FrameworkElement)w.FindName("CalibrationCard");
        SaveVisual(card, card.ActualWidth, card.ActualHeight, "camera-check.png", Brush("#F4F5F7"), margin: 16);
        w.Close();
    }

    /// <summary>Frames for the animated demo (assembled into a GIF by make-gif.py).</summary>
    static void GifFrames()
    {
        string dir = System.IO.Path.Combine(Out, "gif-frames");
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);

        const double fps = 15, dt = 1 / fps;
        var cur = DuckPose.Rest();
        double facing = 1, hop = -1, bubbleT = -1;
        string? bubble = null;
        var rng = new Random(7);
        var puffs = new List<(double X, double Y, double Vx, double Vy, double R, double Life)>();
        int frame = 0;

        for (double t = 0; t < 8.6; t += dt, frame++)
        {
            Gesture? g = null;
            double gt = 0;
            bool tracking = t >= 1.2;
            if (t >= 1.2 && t < 4.6) { g = Gestures.WatchingYou; gt = t - 1.2; }
            else if (t >= 4.8 && t < 7.4) { g = Gestures.FistShake; gt = t - 4.8; }
            if (Math.Abs(t - 1.2) < dt / 2) { hop = 0; bubble = "I'm watching you."; bubbleT = 0; }
            if (Math.Abs(t - 4.8) < dt / 2) { bubble = "#@$%&!"; bubbleT = 0; }

            double lx = tracking ? 0.7 : Math.Sin(t * 1.3) * 0.5, ly = tracking ? -0.15 : 0;
            var target = Pose(g, gt, tracking, lx, ly, time: t);
            SmoothInto(ref cur, target, dt);
            double facingTarget = tracking ? -1 : 1;
            facing += (facingTarget - facing) * (1 - Math.Exp(-12 * dt));

            var shown = cur;
            if (t % 3.1 < 0.14) shown.Blink = 1 - Math.Abs(t % 3.1 / 0.07 - 1);
            bool talking = bubbleT >= 0 && bubbleT < 0.8;
            if (talking) shown.Mouth = Math.Max(shown.Mouth, 0.3 + 0.7 * Math.Abs(Math.Sin(t * 16)));

            double hopY = 0;
            if (hop >= 0) { hop += dt; double u = hop / 0.36; if (u < 1) hopY = -32 * Math.Sin(Math.PI * u); else hop = -1; }

            if (cur.Rage > 0.55 && rng.NextDouble() < 0.9)
            {
                bool left = rng.NextDouble() < 0.5;
                puffs.Add((left ? 84 : 176, 70 + hopY, (left ? -1 : 1) * (20 + rng.NextDouble() * 30), -70 - rng.NextDouble() * 40, 6, 0.9));
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.Life -= dt; p.X += p.Vx * dt; p.Y += p.Vy * dt; p.R += 22 * dt;
                if (p.Life <= 0) puffs.RemoveAt(i); else puffs[i] = p;
            }

            string? showBubble = null;
            double bubbleScale = 1;
            if (bubbleT >= 0)
            {
                bubbleT += dt;
                if (bubbleT < 2.6) { showBubble = bubble; bubbleScale = bubbleT < 0.22 ? BackOut(bubbleT / 0.22) : 1; }
                else bubbleT = -1;
            }

            var stage = Duck(shown, facing, showBubble, hopY: hopY, bubbleScale: bubbleScale,
                             puffs: puffs.Select(p => (p.X, p.Y, p.R, p.Life / 0.9)).ToList());
            var bg = new Grid { Background = Brush("#EAF1FB"), Width = 400, Height = 540 };
            bg.Children.Add(stage);
            SaveVisual(bg, 400, 540, System.IO.Path.Combine("gif-frames", $"f{frame:000}.png"), null, scale: 1.0);
        }
    }

    // =====================================================================================================
    //  Duck stage (same layout and styles as MainWindow)
    // =====================================================================================================

    static Grid Duck(DuckPose pose, double facing, string? bubble, ImageSource? polaroid = null, bool steam = false,
                     double hopY = 0, double bubbleScale = 1, List<(double X, double Y, double R, double Op)>? puffs = null, CharacterArt? art = null)
    {
        var stage = new Grid { Width = 300, Height = 540 };
        var host = new Canvas { Width = 260, Height = 280, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        var rig = new DuckRig(art ?? CharacterArt.Duck);
        rig.Apply(pose, 0.3);
        host.Children.Add(rig.Root);
        var tg = new TransformGroup();
        tg.Children.Add(new ScaleTransform(facing, 1, 130, 266));
        tg.Children.Add(new TranslateTransform(0, hopY));
        host.RenderTransform = tg;
        stage.Children.Add(host);

        var particles = new Canvas { IsHitTestVisible = false };
        if (steam) puffs = new() { (84, 52, 9, 0.8), (64, 30, 13, 0.55), (178, 50, 10, 0.8), (200, 26, 14, 0.5), (92, 18, 16, 0.3) };
        foreach (var (x, y, r, op) in puffs ?? new())
        {
            double sx = 20 + 130 + (x - 130) * facing, sy = 260 + y;
            var e = Puff(sx, sy, r, "#FFFFFF", "#C8C8C8");
            e.Opacity = 0.85 * op;
            particles.Children.Add(e);
        }
        stage.Children.Add(particles);

        if (polaroid != null)
        {
            var img = new Border { Width = 132, Height = 99, Background = Brush("#222"), ClipToBounds = true, Child = new Image { Source = polaroid, Stretch = Stretch.UniformToFill } };
            var sp = new StackPanel();
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock { Text = "GATCHA!", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0), FontFamily = new FontFamily("Comic Sans MS"), FontWeight = FontWeights.Bold, FontSize = 15, Foreground = Brush("#C62828") });
            var pol = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0),
                Background = Brushes.White, BorderBrush = Brush("#2B2118"), BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(4),
                Padding = new Thickness(7, 7, 7, 4), Child = sp, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-7),
            };
            stage.Children.Add(pol);
        }

        if (bubble != null)
        {
            var sp = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 166, 0, 0),
                RenderTransformOrigin = new Point(0.5, 1), RenderTransform = new ScaleTransform(bubbleScale, bubbleScale),
            };
            sp.Children.Add(new Border
            {
                Background = Brushes.White, BorderBrush = Brush("#2B2118"), BorderThickness = new Thickness(3), CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 7, 14, 7), MaxWidth = 270,
                Child = new TextBlock { Text = bubble, FontFamily = new FontFamily("Comic Sans MS"), FontWeight = FontWeights.Bold, FontSize = 20, Foreground = Brush("#2B2118"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
            });
            sp.Children.Add(new Path { Data = Geometry.Parse("M 0,0 L 6,16 L 16,0"), Fill = Brushes.White, Stroke = Brush("#2B2118"), StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(-20, -4, 0, 0) });
            stage.Children.Add(sp);
        }
        return stage;
    }

    static Ellipse Puff(double cx, double cy, double r, string fill, string stroke)
    {
        var e = new Ellipse { Width = r * 2, Height = r * 2, Fill = Brush(fill), Stroke = Brush(stroke), StrokeThickness = 1.5, Opacity = 0.8 };
        e.HorizontalAlignment = HorizontalAlignment.Left;
        e.VerticalAlignment = VerticalAlignment.Top;
        e.Margin = new Thickness(cx - r, cy - r, 0, 0);
        return e;
    }

    // Same pose logic as MainWindow (base pose + gesture)
    static DuckPose Pose(Gesture? g, double t, bool tracking, double lx, double ly, bool boss = false, double time = 0.3)
    {
        double pointAngle = Math.Clamp(Math.Atan2(ly * 0.9 - 0.45, Math.Abs(lx) + 0.35) * 180 / Math.PI, -70, 35);
        double pointReach = 0.6 + 0.4 * Math.Min(1, Math.Abs(lx) * 1.4);
        var p = DuckPose.Rest();
        p.LookX = lx;
        p.LookY = ly;
        if (tracking)
        {
            p.ArmRAngle = pointAngle; p.ArmRReach = pointReach; p.HandR = Hand.Point; p.LeftOnHip();
            p.Anger = 0.85; p.Lid = 0.3; p.Tail = Math.Sin(time * 9) * 12; p.HeadTilt = lx * 6;
        }
        else
        {
            p.Anger = boss ? 0.05 : 0.3; p.Lid = boss ? 0.08 : 0.18; p.Tail = Math.Sin(time * 2) * 6;
        }
        g?.Apply(ref p, t, new GestureContext(lx, ly, pointAngle, pointReach));
        return p;
    }

    // Same smoothing as MainWindow, for the animation
    static void SmoothInto(ref DuckPose p, in DuckPose t, double dt)
    {
        double K(double k) => 1 - Math.Exp(-k * dt);
        double L(double a, double b, double f) => a + (b - a) * f;
        double arm = K(18), med = K(10), slow = K(6);
        p.LookX = L(p.LookX, t.LookX, K(14)); p.LookY = L(p.LookY, t.LookY, K(14));
        p.HeadTilt = L(p.HeadTilt, t.HeadTilt, med); p.HeadX = L(p.HeadX, t.HeadX, med); p.HeadY = L(p.HeadY, t.HeadY, med);
        p.ArmRAngle = L(p.ArmRAngle, t.ArmRAngle, arm); p.ArmRReach = L(p.ArmRReach, t.ArmRReach, arm);
        p.ArmLAngle = L(p.ArmLAngle, t.ArmLAngle, arm); p.ArmLReach = L(p.ArmLReach, t.ArmLReach, arm);
        p.Lid = L(p.Lid, t.Lid, K(14)); p.Anger = L(p.Anger, t.Anger, slow); p.Surprise = L(p.Surprise, t.Surprise, med);
        p.Mouth = L(p.Mouth, t.Mouth, K(20)); p.Rage = L(p.Rage, t.Rage, K(2.5)); p.Puff = L(p.Puff, t.Puff, med);
        p.Lean = L(p.Lean, t.Lean, med); p.BobY = L(p.BobY, t.BobY, K(20)); p.FootL = L(p.FootL, t.FootL, K(25));
        p.FootR = L(p.FootR, t.FootR, K(25)); p.Tail = L(p.Tail, t.Tail, med); p.Cap = L(p.Cap, t.Cap, K(9));
        p.HandR = t.HandR; p.HandL = t.HandL; p.ArmRJitter = t.ArmRJitter; p.ArmLJitter = t.ArmLJitter; p.HeadJitter = t.HeadJitter;
    }

    static double BackOut(double u)
    {
        const double c1 = 2.0, c3 = c1 + 1;
        double v = u - 1;
        return 1 + c3 * v * v * v + c1 * v * v;
    }

    // =====================================================================================================
    //  Simulated empty Windows-style desktop
    // =====================================================================================================

    static Canvas Desktop(int w, int h, out Action<FrameworkElement, double, double, double> place, bool taskbar = true)
    {
        var desk = new Canvas { Width = w, Height = h, ClipToBounds = true };
        var wall = new Rectangle
        {
            Width = w, Height = h,
            Fill = new LinearGradientBrush(Color.FromRgb(0x0B, 0x2E, 0x6B), Color.FromRgb(0x5A, 0xA9, 0xE6), new Point(0, 0), new Point(1, 1)),
        };
        desk.Children.Add(wall);
        // soft abstract "bloom" shapes
        foreach (var (cx, cy, r, col, op) in new[] { (0.62, 0.55, 0.42, "#9FD4FF", 0.55), (0.48, 0.62, 0.30, "#3F7FD9", 0.5), (0.75, 0.40, 0.25, "#E0F0FF", 0.35) })
        {
            var e = new Ellipse
            {
                Width = w * r * 2, Height = w * r * 1.3,
                Fill = new RadialGradientBrush((Color)ColorConverter.ConvertFromString(col), Colors.Transparent),
                Opacity = op,
            };
            Canvas.SetLeft(e, w * cx - w * r);
            Canvas.SetTop(e, h * cy - w * r * 0.65);
            desk.Children.Add(e);
        }
        double barH = taskbar ? 48 : 0;
        if (taskbar)
        {
            var bar = new Border { Width = w, Height = barH, Background = Brush("#E8F3F4F6"), BorderBrush = Brush("#33FFFFFF"), BorderThickness = new Thickness(0, 1, 0, 0) };
            Canvas.SetTop(bar, h - barH);
            desk.Children.Add(bar);
            var icons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var c in new[] { "#2563EB", "#94A3B8", "#F59E0B", "#10B981", "#64748B", "#8B5CF6" })
                icons.Children.Add(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Background = Brush(c), Margin = new Thickness(7, 0, 7, 0), Opacity = 0.85 });
            icons.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(icons, (w - icons.DesiredSize.Width) / 2);
            Canvas.SetTop(icons, h - barH + 11);
            desk.Children.Add(icons);
            var tray = new StackPanel { Orientation = Orientation.Horizontal };
            try
            {
                var ico = BitmapFrame.Create(new Uri(System.IO.Path.GetFullPath("Assets/app.ico")));
                tray.Children.Add(new Image { Source = ico, Width = 18, Height = 18, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center });
            }
            catch { }
            var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            clock.Children.Add(new TextBlock { Text = "10:46", FontFamily = new FontFamily("Segoe UI"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, Foreground = Brush("#1F2937") });
            clock.Children.Add(new TextBlock { Text = "17/12/2026", FontFamily = new FontFamily("Segoe UI"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, Foreground = Brush("#1F2937") });
            tray.Children.Add(clock);
            tray.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tray, w - tray.DesiredSize.Width - 14);
            Canvas.SetTop(tray, h - barH + (barH - tray.DesiredSize.Height) / 2);
            desk.Children.Add(tray);
        }

        place = (el, scale, ox, oy) =>
        {
            el.LayoutTransform = new ScaleTransform(scale, scale);
            el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(el, w - el.DesiredSize.Width - 12 + ox);
            Canvas.SetTop(el, h - barH - el.DesiredSize.Height + 4 + oy);
            desk.Children.Add(el);
        };
        return desk;
    }


    static FrameworkElement Panel(string title, string caption, FrameworkElement duck)
    {
        var sp = new StackPanel { Margin = new Thickness(18), Width = 340 };
        var card = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(14), BorderBrush = Brush("#E4E7EC"), BorderThickness = new Thickness(1), Padding = new Thickness(10, 6, 10, 16) };
        var inner = new StackPanel();
        duck.LayoutTransform = new ScaleTransform(0.95, 0.95);
        duck.Margin = new Thickness(0, -150, 0, 0); // skip the empty polaroid area above the duck
        card.ClipToBounds = true;
        inner.Children.Add(duck);
        inner.Children.Add(new TextBlock { Text = title, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold, FontSize = 17, Foreground = Brush("#101828"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) });
        inner.Children.Add(new TextBlock { Text = caption, FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Foreground = Brush("#667085"), HorizontalAlignment = HorizontalAlignment.Center });
        card.Child = inner;
        sp.Children.Add(card);
        return sp;
    }

    // =====================================================================================================
    //  Illustrations (no real people)
    // =====================================================================================================

    /// <summary>An illustrated "snooper" photo in the same format the app saves (zoomed crop, red box, stamp).</summary>
    static void SnooperPhoto(string path)
    {
        var c = new Canvas { Width = 1024, Height = 768 };
        c.Children.Add(new Rectangle { Width = 1024, Height = 768, Fill = new LinearGradientBrush(Color.FromRgb(0xD9, 0xD4, 0xCB), Color.FromRgb(0xB8, 0xB0, 0xA3), 90) });
        var window = new Rectangle { Width = 260, Height = 340, Fill = new LinearGradientBrush(Color.FromRgb(0xE8, 0xF3, 0xFF), Color.FromRgb(0xBF, 0xDB, 0xF5), 90), Stroke = Brush("#8C857A"), StrokeThickness = 10 };
        Canvas.SetLeft(window, 60); Canvas.SetTop(window, 60); c.Children.Add(window);
        AddSilhouette(c, 512, 300, 1.0);
        var box = new Rectangle { Width = 230, Height = 270, Stroke = Brush("#E62828"), StrokeThickness = 4 };
        Canvas.SetLeft(box, 397); Canvas.SetTop(box, 150); c.Children.Add(box);
        var stamp = new Border { Background = Brush("#AA000000"), Padding = new Thickness(12, 4, 12, 6), Child = new TextBlock { Text = "GATCHA!  2026-12-17  10:46:56", Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = 26 } };
        Canvas.SetLeft(stamp, 0); Canvas.SetTop(stamp, 768 - 48); c.Children.Add(stamp);
        var label = new TextBlock { Text = "ILLUSTRATION", Foreground = Brush("#66000000"), FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = 18 };
        Canvas.SetLeft(label, 880); Canvas.SetTop(label, 14); c.Children.Add(label);
        c.Measure(new Size(1024, 768)); c.Arrange(new Rect(0, 0, 1024, 768));
        var rtb = new RenderTargetBitmap(1024, 768, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(c);
        var enc = new JpegBitmapEncoder { QualityLevel = 90 };
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var f = File.Create(path);
        enc.Save(f);
    }

    static ImageSource SilhouetteFrame()
    {
        var c = new Canvas { Width = 640, Height = 480 };
        c.Children.Add(new Rectangle { Width = 640, Height = 480, Fill = new LinearGradientBrush(Color.FromRgb(0x4B, 0x55, 0x63), Color.FromRgb(0x1F, 0x29, 0x37), 90) });
        AddSilhouette(c, 320, 200, 0.62);
        c.Measure(new Size(640, 480)); c.Arrange(new Rect(0, 0, 640, 480));
        var rtb = new RenderTargetBitmap(640, 480, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(c);
        rtb.Freeze();
        return rtb;
    }

    static void AddSilhouette(Canvas c, double cx, double headCy, double s)
    {
        var body = new Path
        {
            Data = Geometry.Parse(FormattableString.Invariant(
                $"M {cx - 260 * s},{headCy + 560 * s} C {cx - 250 * s},{headCy + 260 * s} {cx - 150 * s},{headCy + 170 * s} {cx},{headCy + 170 * s} C {cx + 150 * s},{headCy + 170 * s} {cx + 250 * s},{headCy + 260 * s} {cx + 260 * s},{headCy + 560 * s} Z")),
            Fill = Brush("#3A3F47"),
        };
        c.Children.Add(body);
        var neck = new Rectangle { Width = 70 * s, Height = 90 * s, Fill = Brush("#41464F") };
        Canvas.SetLeft(neck, cx - 35 * s); Canvas.SetTop(neck, headCy + 90 * s); c.Children.Add(neck);
        var head = new Ellipse { Width = 190 * s, Height = 235 * s, Fill = Brush("#4A505A") };
        Canvas.SetLeft(head, cx - 95 * s); Canvas.SetTop(head, headCy - 120 * s); c.Children.Add(head);
    }

    // =====================================================================================================
    //  helpers
    // =====================================================================================================

    static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    static ImageSource Load(string path)
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.UriSource = new Uri(System.IO.Path.GetFullPath(path));
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.EndInit();
        return img;
    }

    static TextBlock T(Window w, string name) => (TextBlock)w.FindName(name);

    static void Set(object o, string prop, object value) =>
        o.GetType().GetProperty(prop, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    static object Get(object o, string field) =>
        o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    static void SetField(object o, string field, object value) =>
        o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(o, value);

    static void Save(FrameworkElement el, string name)
    {
        el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        el.Arrange(new Rect(el.DesiredSize));
        el.UpdateLayout();
        SaveVisual(el, el.ActualWidth, el.ActualHeight, name, null);
    }

    static void SaveVisual(FrameworkElement el, double w, double h, string name, Brush? background, double margin = 0, double scale = 1.5)
    {
        if (VisualTreeHelper.GetParent(el) == null && el.ActualWidth == 0)
        {
            el.Measure(new Size(w, h));
            el.Arrange(new Rect(0, 0, w, h));
            el.UpdateLayout();
        }
        var host = new Border { Background = background, Padding = new Thickness(margin) };
        Visual visual = el;
        if (margin > 0 || background != null)
        {
            var rect = new Rectangle { Width = w, Height = h, Fill = new VisualBrush(el) { Stretch = Stretch.None } };
            host.Child = rect;
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            host.Arrange(new Rect(host.DesiredSize));
            host.UpdateLayout();
            visual = host;
            w += margin * 2;
            h += margin * 2;
        }
        var rtb = new RenderTargetBitmap((int)Math.Ceiling(w * scale), (int)Math.Ceiling(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        rtb.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        string path = System.IO.Path.Combine(Out, name);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        using var f = File.Create(path);
        enc.Save(f);
        Console.WriteLine("  " + name);
    }

    /// <summary>
    /// Developer check: an added character never talks like a duck. Loads a character with NO lines of its own
    /// (worst case), the template round trip, and optionally a character file, and looks at every line it can say.
    /// </summary>
    static void LinesTest(string? characterFile)
    {
        var duckWords = new System.Text.RegularExpressions.Regex(@"feather|quack|wing|beak|\bduck", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var gestures = typeof(Gestures).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(Gesture)).Select(f => (Gesture)f.GetValue(null)!).ToList();
        int failures = 0;

        void Check(string label, CharacterArt art, bool expectClean)
        {
            int total = 0, ducky = 0, empty = 0;
            foreach (var g in gestures)
            {
                var lines = art.Personality.For(g.Key, g.Lines);
                if (g.Lines.Length > 0 && lines.Length == 0) empty++;
                foreach (var l in lines) { total++; if (duckWords.IsMatch(l)) { ducky++; if (expectClean) Console.WriteLine($"      duck line in {g.Key}: {l}"); } }
            }
            bool ok = empty == 0 && (!expectClean || ducky == 0);
            if (!ok) failures++;
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {label}: {total} gesture lines, {ducky} duck-only, {empty} gestures left silent");
        }

        Check("built-in duck (keeps its duck lines)", CharacterArt.Duck, expectClean: false);
        string template = SvgCharacter.ExportTemplate(CharacterArt.Duck);
        string noLines = System.Text.RegularExpressions.Regex.Replace(template, @"(?s)<metadata.*?</metadata>", "<metadata id=\"feisty-character\">{ \"name\": \"Robot\" }</metadata>");
        Check("added character with no lines of its own", SvgCharacter.Load(noLines, null), expectClean: true);
        var shared = SvgCharacter.Load(template, null);
        Console.WriteLine($"  {(shared.Warnings.Count == 0 ? "ok  " : "FAIL")} template loads back: {shared.Personality.Lines.Count} line sets, {shared.Warnings.Count} warnings");
        if (shared.Warnings.Count != 0) failures++;
        if (characterFile != null)
        {
            var art = SvgCharacter.Load(File.ReadAllText(characterFile), characterFile);
            Check($"{art.Name} ({System.IO.Path.GetFileName(characterFile)})", art, expectClean: true);
            // What a friend receives is the same text: it must load to the same character.
            var again = SvgCharacter.Load(CharacterLibrary.ExportForSharing(art), null);
            bool same = again.Name == art.Name && again.Personality.Lines.Count == art.Personality.Lines.Count && again.Body.Count == art.Body.Count && again.Head.Count == art.Head.Count;
            if (!same) failures++;
            Console.WriteLine($"  {(same ? "ok  " : "FAIL")} shared copy of {art.Name} loads back the same (name, {again.Personality.Lines.Count} line sets, shapes)");
        }
        Console.WriteLine(failures == 0 ? "all checks passed" : $"{failures} check(s) FAILED");
    }

    /// <summary>Developer check: run YuNet + the iris model on an image file and print the readings.</summary>
    static void IrisCheck(string path)
    {
        var src = new System.Windows.Media.Imaging.FormatConvertedBitmap(
            System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(System.IO.Path.GetFullPath(path))), System.Windows.Media.PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        src.CopyPixels(px, stride, 0);
        var frame = new FeistyDuck.Vision.Frame(px, w, h, stride);
        string models = System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "Models");
        using var det = new FeistyDuck.Vision.YuNetDetector(File.ReadAllBytes(System.IO.Path.Combine(models, "face_detection_yunet_2023mar.onnx")));
        using var iris = new FeistyDuck.Vision.IrisLandmarker(File.ReadAllBytes(System.IO.Path.Combine(models, "iris_landmark.onnx")));
        foreach (var f in det.Detect(frame, 640))
        {
            Console.WriteLine($"face {f.X:F0},{f.Y:F0} {f.W:F0}x{f.H:F0} yaw {f.Yaw:F3} pitch {f.Pitch:F3}");
            var g = iris.Read(frame, f)!;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 50; i++) iris.Read(frame, f);
            Console.WriteLine($"  iris model: {sw.Elapsed.TotalMilliseconds / 50:F2} ms per face (both eyes)");
            sw.Restart();
            for (int i = 0; i < 20; i++) det.Detect(frame, 512);
            Console.WriteLine($"  yunet 512: {sw.Elapsed.TotalMilliseconds / 20:F2} ms");
            foreach (var (name, e) in new[] { ("left", g.Left), ("right", g.Right) })
                Console.WriteLine($"  {name}: irisH {e.IrisH:F3} irisV {e.IrisV:F3} open {e.Openness:F3} eyeW {e.EyeWidthPx:F1} iris ({e.Iris.X:F1},{e.Iris.Y:F1}) corners ({e.CornerA.X:F1},{e.CornerA.Y:F1}) ({e.CornerB.X:F1},{e.CornerB.Y:F1})");
        }
    }

    /// <summary>Developer check: export the duck template, load it back (or load a given character), render, compare.</summary>
    static void CharTest(string outDir, string? characterFile)
    {
        Directory.CreateDirectory(outDir);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        string template = SvgCharacter.ExportTemplate(CharacterArt.Duck);
        File.WriteAllText(System.IO.Path.Combine(outDir, "duck-template.svg"), template);
        var loaded = SvgCharacter.Load(characterFile != null ? File.ReadAllText(characterFile) : template, characterFile ?? "duck-template.svg");
        Console.WriteLine($"loaded '{loaded.Name}', warnings: {loaded.Warnings.Count}");
        foreach (var w in loaded.Warnings) Console.WriteLine("  ! " + w);
        foreach (var (name, art) in new[] { ("builtin", CharacterArt.Duck), ("loaded", loaded) })
        {
            foreach (var (g, t, label) in new (Gesture?, double, string)[] { (null, 0, "rest"), (Gestures.WatchingYou, 1.5, "point"), (Gestures.Tantrum, 1.12, "tantrum"), (Gestures.Hello, 0.35, "hello") })
            {
                var pose = Pose(g, t, g != null && g != Gestures.Hello, 0.7, -0.15);
                pose.Mouth = label == "tantrum" ? 0.8 : pose.Mouth;
                var rig = new DuckRig(art);
                rig.Apply(pose, 0.3);
                var frame = new Canvas { Width = 380, Height = 290, Background = Brushes.White };
                Canvas.SetLeft(rig.Root, 60);
                Canvas.SetTop(rig.Root, 6);
                frame.Children.Add(rig.Root);
                SaveVisual(frame, 380, 290, System.IO.Path.Combine(outDir, $"{name}-{label}.png"), Brushes.White, scale: 1);
            }
        }
        app.Shutdown();
    }

    /// <summary>
    /// Simulates the real Brain for 10 minutes per scenario (no camera, never actually locks) and reports
    /// whether / when it would start the lock countdown. LockPc on, lock after 60 s, guard duty after 30 s.
    /// </summary>
    static void LockTest()
    {
        var owner = new FeistyDuck.Tracking.FaceBox(0.5, 0.45, 0.25, FeistyDuck.Identity.FaceIdentity.Trusted, "Me", true, 1);
        var stranger = new FeistyDuck.Tracking.FaceBox(0.5, 0.45, 0.25, FeistyDuck.Identity.FaceIdentity.Stranger, null, true, 2);
        var none = Array.Empty<FeistyDuck.Tracking.FaceBox>();

        var scenarios = new (string Name, Func<double, IReadOnlyList<FeistyDuck.Tracking.FaceBox>> Faces, Func<double, double> Idle, bool ExpectLock)[]
        {
            ("You at the PC, camera sees you, not touching anything", t => new[] { owner }, t => t, false),
            ("You typing, camera CAN'T see you (dark / covered / turned away)", t => none, t => 0.5, false),
            ("You typing, camera mistakes you for a stranger now and then", t => (int)(t / 3) % 3 == 0 ? new[] { stranger } : new[] { owner }, t => 0.5, false),
            ("You typing, camera thinks you're a stranger the WHOLE time (very bad light)", t => new[] { stranger }, t => 0.5, true),
            ("You reading (no typing) for 10 min, camera sees you", t => new[] { owner }, t => t, false),
            ("You walked away: nobody in view, no input", t => t < 5 ? new[] { owner } : none, t => t, true),
            ("You walked away, a stranger sits down and types", t => t < 5 ? new[] { owner } : new[] { stranger }, t => t < 5 ? t : 0.5, true),
            ("You walked away, then came back after 40 s and typed", t => t < 5 || t > 45 ? new[] { owner } : none, t => t < 45 ? t : 0.5, false),
        };

        int pass = 0;
        foreach (var sc in scenarios)
        {
            var brain = new Brain { OwnerRegistered = true, LockPc = true, LockAfterSeconds = 60, AwaySeconds = 30 };
            double t = 0, lockedAt = -1;
            double now = 0;
            brain.SecondsSinceInput = () => sc.Idle(now);
            brain.LockRequested += () => { if (lockedAt < 0) lockedAt = now; };
            for (t = 0; t <= 600; t += 0.25)
            {
                now = t;
                brain.Push(new FeistyDuck.Tracking.FaceSnapshot(sc.Faces(t), DateTime.UtcNow));
                brain.Update(t);
            }
            bool locked = lockedAt >= 0;
            bool ok = locked == sc.ExpectLock;
            if (ok) pass++;
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {sc.Name}");
            Console.WriteLine($"      -> {(locked ? $"lock countdown at {lockedAt:F0} s" : "never locks")}  (expected: {(sc.ExpectLock ? "lock" : "no lock")})");
        }
        Console.WriteLine($"{pass}/{scenarios.Length} scenarios as expected");
    }
}
