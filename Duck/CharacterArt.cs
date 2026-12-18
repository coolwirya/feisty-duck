using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace FeistyDuck.Duck;

/// <summary>One drawn shape of a character part, in the rig's 260x280 coordinate space (unless noted).</summary>
/// <param name="Fill">null = no fill.</param>
/// <param name="Stroke">null = no outline.</param>
public sealed record ArtShape(Geometry Geometry, Color? Fill, Color? Stroke, double StrokeWidth, double Opacity = 1);

/// <summary>An eye: where it sits and how big it is. The rig draws the white, pupil, eyelid and brow itself.</summary>
public readonly record struct EyeSpot(double X, double Y, double Rx, double Ry);

/// <summary>
/// A character's look, split into the parts the animation rig moves: feet, tail, body, head, eyes, mouth (opens when
/// talking), face (moves with the gaze), and the right arm + its "wing tip" hand (mirrored for the left arm).
/// The built-in duck is <see cref="Duck"/>; other characters come from SVG files (<see cref="SvgCharacter"/>).
/// All movement, gestures, eye tracking and gesture hands are the rig's, so every character gets every animation.
/// </summary>
public sealed class CharacterArt
{
    public string Name { get; init; } = "Duck";
    public string? Author { get; init; }
    /// <summary>Where it came from (file path), or null for the built-in duck.</summary>
    public string? Source { get; init; }

    public List<ArtShape> FootLeft { get; init; } = new();
    public List<ArtShape> FootRight { get; init; } = new();
    public List<ArtShape> Tail { get; init; } = new();
    public List<ArtShape> Body { get; init; } = new();
    /// <summary>Shapes filled with <see cref="Palette.Skin"/> here turn red when the character is furious.</summary>
    public List<ArtShape> Head { get; init; } = new();
    public List<ArtShape> Face { get; init; } = new();
    /// <summary>The open mouth; squashed to nothing at rest and opened (scaled down from <see cref="MouthPivot"/>) when talking.</summary>
    public List<ArtShape> Mouth { get; init; } = new();
    /// <summary>Right arm in ARM coordinates: shoulder at (0,0), pointing right (+x). The left arm is a mirror image.</summary>
    public List<ArtShape> Arm { get; init; } = new();
    /// <summary>The arm's resting "hand" (the duck's wing tip), in arm coordinates. Swapped for gesture hands.</summary>
    public List<ArtShape> WingTip { get; init; } = new();
    /// <summary>Optional replacement for the security cap (guard duty), in head coordinates.</summary>
    public List<ArtShape>? Cap { get; init; }

    public EyeSpot EyeLeft { get; init; } = new(110, 98, 16, 19);
    public EyeSpot EyeRight { get; init; } = new(150, 98, 16, 19);
    public Point MouthPivot { get; init; } = new(130, 126);

    public CharacterPalette Palette { get; init; } = new();
    public CharacterPersonality Personality { get; init; } = new();

    /// <summary>Things the loader had to work around (missing parts, unreadable shapes...). Empty for a perfect file.</summary>
    public List<string> Warnings { get; } = new();

    // Fixed joints of the rig (the template shows them; characters should keep them).
    public static readonly Point ShoulderRight = new(192, 172), ShoulderLeft = new(68, 172);
    public static readonly Point TailPivot = new(70, 165), HeadPivot = new(130, 150), BodyPivot = new(130, 248);
    public static readonly Point FootLeftAt = new(104, 258), FootRightAt = new(156, 258);

    static CharacterArt? _duck;
    /// <summary>The built-in duck (exactly the original drawing).</summary>
    public static CharacterArt Duck => _duck ??= DuckArt.Create();
}

/// <summary>Colours the rig uses for the parts it draws itself.</summary>
public sealed class CharacterPalette
{
    /// <summary>Head colour: eyelids are painted with it, and head shapes in this colour turn red when furious.</summary>
    public Color Skin { get; set; } = C("#FFD43B");
    public Color Rage { get; set; } = C("#FF4A33");
    public Color Hand { get; set; } = C("#FFD43B");
    public Color HandInk { get; set; } = C("#7A560C");
    public Color EyeWhite { get; set; } = C("#FFFFFF");
    public Color EyeInk { get; set; } = C("#2B2118");
    public Color Pupil { get; set; } = C("#2B2118");
    public Color Brow { get; set; } = C("#3A2A12");

    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static string Hex(Color c) => c.A == 255
        ? $"#{c.R:X2}{c.G:X2}{c.B:X2}"
        : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
}

/// <summary>Optional speech lines and gesture switches from a character file. Anything missing = the duck's own.</summary>
public sealed class CharacterPersonality
{
    /// <summary>Line sets by key (greetFriend, greetStranger, enough, seriously, lastWarning, pissed, letGo, bye,
    /// guardOn, tooClose, or a gesture key like FistShake). "{who}" = the person's name or a nickname.</summary>
    public Dictionary<string, string[]> Lines { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Gesture keys switched off (e.g. "PutEmUp").</summary>
    public HashSet<string> DisabledGestures { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>True for every added character (anything that isn't the built-in duck).</summary>
    public bool Custom { get; init; }

    public string[]? Get(string key) => Lines.TryGetValue(key, out var l) && l.Length > 0 ? l : null;

    // Words that only make sense coming from a duck ("Not the feathers!", "QUACK!", "Talk to the wing.").
    static readonly System.Text.RegularExpressions.Regex DuckWords =
        new(@"feather|quack|wing|beak|\bduck", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// The lines to use for a key: the character's own if it has them; otherwise the built-in ones - and for an
    /// added character, without the duck-only lines (a robot or a cat has no feathers and doesn't quack).
    /// </summary>
    public string[] For(string key, string[] defaults)
    {
        if (Get(key) is { } own) return own;
        if (!Custom) return defaults;
        var neutral = defaults.Where(l => !DuckWords.IsMatch(l)).ToArray();
        return neutral.Length > 0 ? neutral : defaults;
    }
}

/// <summary>The original duck drawing, expressed as character data (same shapes as the hand-written rig had).</summary>
static class DuckArt
{
    const string Yellow = "#FFD43B", YellowDark = "#C9971C", Feather = "#E8B92A", Belly = "#FFF0A8",
                 Beak = "#FF9F1C", BeakDark = "#C56A00", Leg = "#E8890C";

    public static CharacterArt Create()
    {
        var art = new CharacterArt
        {
            Name = "Duck",
            Author = "Feisty Duck",
        };

        // Feet: originally drawn at (104,258) / (156,258) in local coordinates.
        foreach (var (list, at) in new[] { (art.FootLeft, CharacterArt.FootLeftAt), (art.FootRight, CharacterArt.FootRightAt) })
        {
            list.Add(P(Offset("M 0,-24 L 0,-3", at), null, Leg, 7));
            list.Add(P(Offset("M -24,4 C -14,-10 14,-10 24,4 C 16,0 11,8 8,9 C 4,2 -4,2 -8,9 C -11,8 -16,0 -24,4 Z", at), Beak, BeakDark, 3));
        }

        art.Tail.Add(P("M 70,176 C 46,170 36,152 38,134 C 48,150 58,154 68,156 C 58,144 58,130 64,120 C 70,140 80,150 90,156 Z", Yellow, YellowDark, 3.5));

        art.Body.Add(E(130, 190, 72, 58, Yellow, YellowDark, 3.5));
        art.Body.Add(E(130, 205, 48, 36, Belly));
        art.Body.Add(P("M 110,166 Q 116,175 122,166 Q 128,175 134,166 Q 140,175 146,166 Q 151,173 154,167", null, Feather, 2.5));

        // Head: spiky punk tuft (behind) + round head. Both in the skin colour, so both go red in a rage.
        art.Head.Add(P("M 108,50 L 98,18 L 120,40 L 126,6 L 138,38 L 156,14 L 150,50 Z", Yellow, YellowDark, 3.5));
        art.Head.Add(E(130, 96, 58, 58, Yellow, YellowDark, 3.5));

        // Face (slides with the gaze): blush cheeks, upper beak, nostrils.
        art.Face.Add(E(92, 124, 11, 7, "#FF8FA3", opacity: 0.55));
        art.Face.Add(E(168, 124, 11, 7, "#FF8FA3", opacity: 0.55));
        var mouthAt = new Point(130, 126);
        art.Face.Add(P(Offset("M -32,0 C -24,-15 24,-15 32,0 C 24,10 -24,10 -32,0 Z", mouthAt), Beak, BeakDark, 3));
        art.Face.Add(E(123, 120, 2.5, 1.6, BeakDark));
        art.Face.Add(E(137, 120, 2.5, 1.6, BeakDark));

        // Open beak: lower half + mouth inside, hinged under the upper beak.
        art.Mouth.Add(P(Offset("M -22,1 C -16,28 16,28 22,1 Z", mouthAt), "#6B1E1E"));
        art.Mouth.Add(E(130, 143, 10, 5.5, "#FF6F7D"));
        art.Mouth.Add(P(Offset("M -29,0 C -22,38 22,38 29,0 L 22,1 C 16,27 -16,27 -22,1 Z", mouthAt), Beak, BeakDark, 3));

        // Wing (arm coordinates: shoulder at 0,0) + wing tip.
        art.Arm.Add(P("M -10,-15 C 16,-24 42,-17 58,-10 L 58,10 C 42,17 16,22 -10,15 Z", Yellow, YellowDark, 3.5));
        art.Arm.Add(P("M 16,-6 L 42,-4 M 14,5 L 38,5", null, Feather, 2.5));
        art.WingTip.Add(P("M 54,-11 C 68,-13 80,-9 85,-3 L 73,-1 L 83,5 C 74,10 64,11 54,11 Z", Yellow, YellowDark, 3));

        return art;
    }

    static ArtShape P(string data, string? fill, string? stroke = null, double width = 0) =>
        new(Freeze(Geometry.Parse(data)), fill == null ? null : CharacterPalette.C(fill), stroke == null ? null : CharacterPalette.C(stroke), width);

    /// <summary>An ellipse that renders exactly like a WPF Ellipse shape (whose outline is drawn inside its bounds).</summary>
    static ArtShape E(double cx, double cy, double rx, double ry, string? fill, string? stroke = null, double width = 0, double opacity = 1)
    {
        double inset = stroke == null ? 0 : width / 2;
        return new(Freeze(new EllipseGeometry(new Point(cx, cy), rx - inset, ry - inset)),
            fill == null ? null : CharacterPalette.C(fill), stroke == null ? null : CharacterPalette.C(stroke), width, opacity);
    }

    static Geometry Freeze(Geometry g)
    {
        g.Freeze();
        return g;
    }

    /// <summary>Moves path data that only uses absolute M/L/C/Q/Z commands with x,y pairs.</summary>
    static string Offset(string data, Point by)
    {
        var sb = new StringBuilder();
        foreach (var token in data.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (sb.Length > 0) sb.Append(' ');
            int comma = token.IndexOf(',');
            if (comma < 0) { sb.Append(token); continue; }
            double x = double.Parse(token[..comma], CultureInfo.InvariantCulture) + by.X;
            double y = double.Parse(token[(comma + 1)..], CultureInfo.InvariantCulture) + by.Y;
            sb.Append(x.ToString(CultureInfo.InvariantCulture)).Append(',').Append(y.ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
