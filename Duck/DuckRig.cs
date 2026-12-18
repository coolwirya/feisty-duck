using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FeistyDuck.Duck;

/// <summary>
/// The character rig: layered vector parts (260x280 canvas, feet on y≈258) so every part can move:
/// body, tail, feet, head, eyes with angry eyelids, brows, mouth, and two arms with hands that make gestures.
/// The look comes from a <see cref="CharacterArt"/> (the built-in duck, or a character file); the movement is all here.
/// </summary>
public sealed class DuckRig
{
    public const double CanvasWidth = 260, CanvasHeight = 280;
    public static readonly Point Ground = new(130, 266);

    public Canvas Root { get; } = new() { Width = CanvasWidth, Height = CanvasHeight };
    public CharacterArt Art { get; }

    readonly Color _skin, _rage;
    readonly CharacterPalette _pal;
    readonly SolidColorBrush _headBrush;
    readonly RotateTransform _tailRot = new(0, CharacterArt.TailPivot.X, CharacterArt.TailPivot.Y);
    readonly TranslateTransform _footL = new(), _footR = new();
    readonly RotateTransform _lean = new(0, 130, 248);
    readonly TranslateTransform _bob = new();
    readonly ScaleTransform _puff = new(1, 1, CharacterArt.BodyPivot.X, CharacterArt.BodyPivot.Y);
    readonly RotateTransform _headRot = new(0, CharacterArt.HeadPivot.X, CharacterArt.HeadPivot.Y);
    readonly TranslateTransform _headMove = new();
    readonly TranslateTransform _faceMove = new();
    readonly ScaleTransform _mouth;
    readonly ScaleTransform _veinScale = new();
    readonly Canvas _vein;
    readonly ScaleTransform _capScale = new(0, 0, 130, 60);
    readonly Canvas _cap;
    readonly Eye[] _eyes;
    readonly Arm _armR, _armL;

    sealed class Eye
    {
        public required TranslateTransform Pupil;
        public required ScaleTransform PupilScale;
        public required RotateTransform LidRot;
        public required TranslateTransform LidMove;
        public required RotateTransform BrowRot;
        public required TranslateTransform BrowMove;
        public double MaxX, MaxY, Ry;
        public int Side; // +1 = image-left eye, -1 = image-right eye (inner corner is on the other side)
    }

    sealed class Arm
    {
        public required RotateTransform Rot;
        public required ScaleTransform Reach;
        public required Dictionary<Hand, UIElement> Hands;
        public bool Mirrored;
        public Hand Current = Hand.Wing;

        public void Set(double angle, double reach, Hand hand)
        {
            Rot.Angle = Mirrored ? -angle : angle;
            Reach.ScaleX = reach;
            if (hand != Current)
            {
                Hands[Current].Visibility = Visibility.Collapsed;
                Hands[hand].Visibility = Visibility.Visible;
                Current = hand;
            }
        }
    }

    /// <summary>The built-in duck.</summary>
    public DuckRig() : this(CharacterArt.Duck) { }

    /// <summary>Any character: its parts are placed in the same moving layers, so all animations work.</summary>
    public DuckRig(CharacterArt art)
    {
        Art = art;
        _pal = art.Palette;
        _skin = _pal.Skin;
        _rage = _pal.Rage;
        _headBrush = new SolidColorBrush(_skin);
        _mouth = new ScaleTransform(1, 0, art.MouthPivot.X, art.MouthPivot.Y);

        // Ground shadow
        Ell(Root, 130, 266, 76, 9, "#000000", opacity: 0.18);

        // Feet (stay on the ground while the rest of the body leans/bobs)
        AddLayer(Root, art.FootLeft, _footL);
        AddLayer(Root, art.FootRight, _footR);

        var upper = new Canvas { RenderTransform = Group(_lean, _bob) };
        Root.Children.Add(upper);

        AddLayer(upper, art.Tail, _tailRot);
        AddLayer(upper, art.Body, _puff);

        // Head (shapes in the skin colour share one brush, which turns red in a rage)
        var head = new Canvas { RenderTransform = Group(_headRot, _headMove) };
        upper.Children.Add(head);
        foreach (var shape in art.Head) Draw(head, shape, skinIsRage: true);

        // Security cap, worn on guard duty (pops on/off)
        _cap = new Canvas { RenderTransform = _capScale, Opacity = 0 };
        head.Children.Add(_cap);
        if (art.Cap is { Count: > 0 } cap)
        {
            foreach (var shape in cap) Draw(_cap, shape);
        }
        else
        {
            P(_cap, "M 86,58 C 86,20 174,20 174,58 Z", "#1E3A8A", "#0F1D45", 3.5);
            P(_cap, "M 88,50 L 172,50", null, "#0F1D45", 3);
            P(_cap, "M 122,30 L 138,30 L 138,39 Q 130,47 122,39 Z", "#F5C542", "#9A7409", 2);
            P(_cap, "M 76,60 Q 130,48 184,60 Q 189,67 180,68 Q 130,58 80,68 Q 71,67 76,60 Z", "#13265C", "#0A1533", 3);
        }

        // Anger vein (classic cartoon "cross popping vein"), at the head's upper right
        _vein = new Canvas { RenderTransform = _veinScale, Opacity = 0 };
        Canvas.SetLeft(_vein, art.EyeRight.X + art.EyeRight.Rx + 11);
        Canvas.SetTop(_vein, art.EyeRight.Y - art.EyeRight.Ry + 1);
        head.Children.Add(_vein);
        P(_vein, "M -9,-2 Q -3,-3 -2,-9 M 2,-9 Q 3,-3 9,-2 M 9,2 Q 3,3 2,9 M -2,9 Q -3,3 -9,2", null, "#E63946", 3.4);

        // Face features shift sideways when the head turns (fake 3D)
        var face = new Canvas { RenderTransform = _faceMove };
        head.Children.Add(face);
        _eyes = new[] { BuildEye(face, art.EyeLeft, +1), BuildEye(face, art.EyeRight, -1) };

        // Open mouth, scaled 0..1 vertically from its hinge, then the rest of the face on top
        AddLayer(face, art.Mouth, _mouth);
        foreach (var shape in art.Face) Draw(face, shape);

        // Arms with gesture hands (in front of the head so the "watching you" fingers can reach the eyes)
        _armL = BuildArm(upper, CharacterArt.ShoulderLeft, mirrored: true);
        _armR = BuildArm(upper, CharacterArt.ShoulderRight, mirrored: false);
    }

    public void Apply(in DuckPose p, double time)
    {
        _tailRot.Angle = p.Tail;
        _footL.Y = -p.FootL;
        _footR.Y = -p.FootR;
        _lean.Angle = p.Lean;
        _bob.Y = p.BobY;
        _puff.ScaleX = 1 + 0.1 * p.Puff;
        _puff.ScaleY = 1 + 0.07 * p.Puff;

        _headRot.Angle = p.HeadTilt + p.HeadJitter;
        _headMove.X = p.LookX * 3 + p.HeadX;
        _headMove.Y = p.LookY * 2 + p.HeadY - p.Puff * 5;
        _faceMove.X = p.LookX * 9;
        _faceMove.Y = p.LookY * 5;

        double lx = p.LookX, ly = p.LookY;
        double mag = Math.Sqrt(lx * lx + ly * ly);
        if (mag > 1) { lx /= mag; ly /= mag; }
        double lid = Math.Clamp(p.Lid + p.Blink, 0, 1);
        double pupil = 1 + 0.3 * p.Surprise - 0.15 * p.Anger;
        double calm = 1 - Math.Clamp(p.Surprise, 0, 1);

        foreach (var e in _eyes)
        {
            e.Pupil.X = lx * e.MaxX;
            e.Pupil.Y = ly * e.MaxY;
            e.PupilScale.ScaleX = e.PupilScale.ScaleY = pupil;
            e.LidMove.Y = lid * 2 * e.Ry;
            e.LidRot.Angle = e.Side * (5 + 17 * p.Anger) * calm;
            e.BrowRot.Angle = e.Side * (4 + 22 * p.Anger) * calm;
            e.BrowMove.Y = p.Anger * 3 - p.Surprise * 9;
        }

        _mouth.ScaleY = Math.Clamp(p.Mouth, 0, 1);

        double rage = Math.Clamp(p.Rage, 0, 1) * 0.85;
        _headBrush.Color = Color.FromRgb(
            (byte)(_skin.R + (_rage.R - _skin.R) * rage),
            (byte)(_skin.G + (_rage.G - _skin.G) * rage),
            (byte)(_skin.B + (_rage.B - _skin.B) * rage));

        double cap = Math.Clamp(p.Cap, 0, 1.2);
        _cap.Opacity = Math.Min(1, cap * 3);
        _capScale.ScaleX = _capScale.ScaleY = cap;

        double vein = Math.Clamp((p.Anger - 0.6) / 0.3, 0, 1);
        _vein.Opacity = vein;
        _veinScale.ScaleX = _veinScale.ScaleY = 1 + 0.18 * Math.Sin(time * 11) * vein;

        _armR.Set(p.ArmRAngle + p.ArmRJitter, p.ArmRReach, p.HandR);
        _armL.Set(p.ArmLAngle + p.ArmLJitter, p.ArmLReach, p.HandL);
    }

    // ---------------------------------------------------------------- building blocks

    void AddLayer(Canvas parent, List<ArtShape> shapes, Transform transform)
    {
        var c = new Canvas { RenderTransform = transform };
        parent.Children.Add(c);
        foreach (var shape in shapes) Draw(c, shape);
    }

    /// <summary>Adds one character shape. On the head, shapes in the skin colour use the (rage-tinted) head brush.</summary>
    void Draw(Canvas c, ArtShape s, bool skinIsRage = false)
    {
        Brush? fill = s.Fill is Color f ? (skinIsRage && f == _skin ? _headBrush : Br(f)) : null;
        var p = new Path
        {
            Data = s.Geometry,
            Fill = fill,
            Stroke = s.Stroke is Color st ? Br(st) : null,
            StrokeThickness = s.StrokeWidth,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Opacity = s.Opacity,
        };
        c.Children.Add(p);
    }

    Eye BuildEye(Canvas face, EyeSpot spot, int side)
    {
        double x = spot.X, y = spot.Y, rx = spot.Rx, ry = spot.Ry;
        double prx = rx * 7.5 / 16, pry = ry * 8.5 / 19; // pupil in proportion (the duck's: 7.5x8.5 in a 16x19 eye)
        var host = new Canvas();
        Canvas.SetLeft(host, x);
        Canvas.SetTop(host, y);
        face.Children.Add(host);

        var inner = new Canvas { Clip = new EllipseGeometry(new Point(0, 0), rx, ry) };
        host.Children.Add(inner);
        Ell(inner, 0, 0, rx, ry, _pal.EyeWhite);

        var pupilMove = new TranslateTransform();
        var pupilScale = new ScaleTransform(1, 1);
        var pupil = new Canvas { RenderTransform = Group(pupilScale, pupilMove) };
        inner.Children.Add(pupil);
        Ell(pupil, 0, 0, prx, pry, _pal.Pupil);
        Ell(pupil, -prx * 0.35, -pry * 0.42, prx * 0.34, prx * 0.34, "#FFFFFF");

        // Eyelid: a head-coloured slab that slides down (blink/squint) and tilts (anger)
        var lidRot = new RotateTransform();
        var lidMove = new TranslateTransform();
        var lid = new Canvas { RenderTransform = Group(lidRot, lidMove) };
        inner.Children.Add(lid);
        var slab = new Rectangle { Width = rx * 2 + 16, Height = ry * 3, Fill = _headBrush };
        Canvas.SetLeft(slab, -rx - 8);
        Canvas.SetTop(slab, -ry - ry * 3);
        lid.Children.Add(slab);
        P(lid, FormattableString.Invariant($"M {-rx - 8},{-ry} L {rx + 8},{-ry}"), null, _pal.EyeInk, 3);

        Ell(host, 0, 0, rx, ry, null, CharacterPalette.Hex(_pal.EyeInk), 3);

        var browRot = new RotateTransform();
        var browMove = new TranslateTransform();
        var brow = new Canvas { RenderTransform = Group(browRot, browMove) };
        Canvas.SetLeft(brow, x);
        Canvas.SetTop(brow, y - ry - 9);
        face.Children.Add(brow);
        P(brow, "M -15,3 Q 0,-4 15,3", null, _pal.Brow, 7);

        return new Eye
        {
            Pupil = pupilMove, PupilScale = pupilScale, LidRot = lidRot, LidMove = lidMove,
            BrowRot = browRot, BrowMove = browMove,
            MaxX = Math.Max(1, rx - prx - 2), MaxY = Math.Max(1, ry - pry - 2), Ry = ry, Side = side,
        };
    }

    Arm BuildArm(Canvas parent, Point shoulder, bool mirrored)
    {
        var rot = new RotateTransform();
        var reach = new ScaleTransform(1, 1);
        var g = new TransformGroup();
        g.Children.Add(reach);
        if (mirrored) g.Children.Add(new ScaleTransform(-1, 1));
        g.Children.Add(rot);
        g.Children.Add(new TranslateTransform(shoulder.X, shoulder.Y));

        var layer = new Canvas { RenderTransform = g };
        parent.Children.Add(layer);

        foreach (var shape in Art.Arm) Draw(layer, shape);

        var hands = new Dictionary<Hand, UIElement>();
        foreach (Hand h in Enum.GetValues<Hand>())
        {
            // Cartoon hands are a bit oversized (scaled from the wrist).
            var c = new Canvas
            {
                Visibility = h == Hand.Wing ? Visibility.Visible : Visibility.Collapsed,
                RenderTransform = h == Hand.Wing ? Transform.Identity : new ScaleTransform(1.3, 1.3, 58, 0),
            };
            DrawHand(c, h);
            layer.Children.Add(c);
            hands[h] = c;
        }
        return new Arm { Rot = rot, Reach = reach, Hands = hands, Mirrored = mirrored };
    }

    void DrawHand(Canvas c, Hand hand)
    {
        switch (hand)
        {
            case Hand.Wing:
                foreach (var shape in Art.WingTip) Draw(c, shape);
                break;
            // Classic cartoon hand: 4 digits (3 fingers + thumb), chunky rounded shapes, bold outline.
            case Hand.Point:
                Digit(c, 76, -9, 0, 36, 6.2);        // index finger, straight out
                Palm(c);
                Curl(c, 85, 4);                      // middle + ring curled under
                Curl(c, 83, 13);
                Thumb(c, 64, -1, 8, 22);             // thumb tucked across the curled fingers
                break;
            case Hand.Vee:
                Digit(c, 76, -9, -26, 34, 6);        // index
                Digit(c, 78, -2, 8, 34, 6);          // middle
                Palm(c);
                Curl(c, 83, 12);                     // ring curled
                Thumb(c, 64, 5, 6, 20);
                break;
            case Hand.Fist:
                Palm(c);
                Curl(c, 85, -9);
                Curl(c, 87, 0);
                Curl(c, 85, 9);
                Thumb(c, 62, -12, 30, 24);           // thumb wrapped diagonally across
                break;
            case Hand.Open:
                Digit(c, 74, -6, -38, 30, 5.8);
                Digit(c, 78, 0, -4, 32, 5.8);
                Digit(c, 76, 6, 30, 30, 5.8);
                Digit(c, 64, -10, -95, 22, 5.8);     // thumb sticking up
                Palm(c);
                P(c, "M 66,-2 Q 72,3 70,9", null, _pal.HandInk, 2.2); // palm crease
                break;
        }
    }

    /// <summary>A rounded finger from (x,y), rotated by angle, of the given length and radius.</summary>
    void Digit(Canvas c, double x, double y, double angle, double length, double r)
    {
        var f = new Canvas { RenderTransform = new RotateTransform(angle, x, y) };
        c.Children.Add(f);
        double end = x + length - r;
        P(f, FormattableString.Invariant(
            $"M {x - 4},{y - r} L {end},{y - r} A {r},{r} 0 0 1 {end},{y + r} L {x - 4},{y + r} Z"), _pal.Hand, _pal.HandInk, 3);
        // little knuckle crease near the tip, for that cartoon-glove look
        P(f, FormattableString.Invariant($"M {end - 9},{y - r + 2.5} Q {end - 7},{y} {end - 9},{y + r - 2.5}"), null, _pal.HandInk, 1.8);
    }

    void Palm(Canvas c) =>
        P(c, "M 58,-12 C 62,-17 78,-17 82,-10 C 87,-2 87,8 82,14 C 77,20 62,20 58,13 Z", _pal.Hand, _pal.HandInk, 3.2);

    void Curl(Canvas c, double x, double y) => Ell(c, x, y, 7.5, 5.4, _pal.Hand, _pal.HandInk, 2.8);

    void Thumb(Canvas c, double x, double y, double angle, double length) => Digit(c, x, y, angle, length, 5.6);

    // ---------------------------------------------------------------- tiny drawing helpers

    static readonly Dictionary<string, Brush> Brushes = new();

    static Brush Br(Color c) => Br(CharacterPalette.Hex(c));

    static Brush Br(string hex)
    {
        if (!Brushes.TryGetValue(hex, out var b))
        {
            b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            Brushes[hex] = b;
        }
        return b;
    }

    static TransformGroup Group(params Transform[] transforms)
    {
        var g = new TransformGroup();
        foreach (var t in transforms) g.Children.Add(t);
        return g;
    }

    static Ellipse Ell(Canvas c, double cx, double cy, double rx, double ry, Color fill, Color? stroke = null, double thickness = 0) =>
        Ell(c, cx, cy, rx, ry, CharacterPalette.Hex(fill), stroke is Color s ? CharacterPalette.Hex(s) : null, thickness);

    static Ellipse Ell(Canvas c, double cx, double cy, double rx, double ry, string? fill, string? stroke = null, double thickness = 0, double opacity = 1)
    {
        var e = new Ellipse
        {
            Width = rx * 2,
            Height = ry * 2,
            Fill = fill == null ? null : Br(fill),
            Stroke = stroke == null ? null : Br(stroke),
            StrokeThickness = thickness,
            Opacity = opacity,
        };
        Canvas.SetLeft(e, cx - rx);
        Canvas.SetTop(e, cy - ry);
        c.Children.Add(e);
        return e;
    }

    static Path P(Canvas c, string data, Color? fill, Color? stroke, double thickness) =>
        P(c, data, fill is Color f ? CharacterPalette.Hex(f) : null, stroke is Color s ? CharacterPalette.Hex(s) : null, thickness);

    static Path P(Canvas c, string data, string? fill, string? stroke = null, double thickness = 0, double x = 0, double y = 0)
    {
        var p = new Path
        {
            Data = Geometry.Parse(data),
            Fill = fill == null ? null : Br(fill),
            Stroke = stroke == null ? null : Br(stroke),
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        Canvas.SetLeft(p, x);
        Canvas.SetTop(p, y);
        c.Children.Add(p);
        return p;
    }
}
