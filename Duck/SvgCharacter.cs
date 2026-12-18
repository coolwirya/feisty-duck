using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

namespace FeistyDuck.Duck;

/// <summary>
/// Character files: one SVG (viewBox 0 0 260 280) with the parts as groups (&lt;g id="head"&gt;...) and a JSON
/// &lt;metadata id="feisty-character"&gt; block (name, colours, speech lines, gestures).
///
/// Safe by design: only plain shapes are read (path, rect, circle, ellipse, line, polyline, polygon) with flat
/// colours. No scripts, no images, no external references, no DTDs; anything else is ignored.
/// </summary>
public static class SvgCharacter
{
    public const string MetadataId = "feisty-character";
    const int MaxBytes = 2_000_000, MaxShapes = 4000;

    static readonly string[] PartIds =
        { "foot-left", "foot-right", "tail", "body", "head", "eye-left", "eye-right", "mouth", "face", "arm-right", "wingtip-right", "cap" };

    // =====================================================================================================
    //  Export (the template people give to ChatGPT / Claude)
    // =====================================================================================================

    /// <summary>The built-in duck as a commented, labelled SVG template.</summary>
    public static string ExportTemplate(CharacterArt art)
    {
        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;
        sb.AppendLine("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="-30 -10 320 290" width="640" height="580">""");
        sb.AppendLine("""
  <!--
    FEISTY DUCK CHARACTER FILE  (load it: right-click the duck > Character > Paste / Add character file)

    This drawing is split into PARTS (the <g id="..."> groups). The app moves each part to animate it:
      foot-left, foot-right  feet (lift when stomping)          tail      wags around (70,165)
      body                   puffs up from (130,248)             head      tilts around (130,150)
      eye-left, eye-right    just an ellipse each: WHERE the eyes are. The app draws pupils, eyelids, brows itself.
      mouth                  the OPEN mouth: hidden at rest, opens downwards from the top when talking
      face                   nose/beak/cheeks/whiskers: slides a little when it looks around
      arm-right              the right arm. Shoulder joint at (192,172), pointing right. arm-left is drawn as its mirror.
      wingtip-right          the arm's resting "hand" at its end. Gesture hands (pointing, fists...) are drawn by the app.
    Keep: the ids, the coordinates (character inside x 0-260, y 0-280; the view is a bit wider so the arms fit),
          the joints, feet on y=258. Use flat colours (fill/stroke attributes).
    Head shapes in the "skin" colour turn red when the character is furious; eyelids use the skin colour.
  -->
""");
        sb.AppendLine($"""  <metadata id="{MetadataId}">""");
        sb.AppendLine(Metadata(art));
        sb.AppendLine("  </metadata>");

        void Group(string id, IEnumerable<ArtShape> shapes, Matrix? m = null, string indent = "  ", string? extra = null)
        {
            sb.AppendLine($"""{indent}<g id="{id}"{extra}>""");
            foreach (var s in shapes) sb.AppendLine(indent + "  " + ShapeXml(s, m));
            sb.AppendLine($"{indent}</g>");
        }

        Group("foot-left", art.FootLeft);
        Group("foot-right", art.FootRight);
        Group("tail", art.Tail);
        Group("body", art.Body);
        Group("head", art.Head);

        // Eyes: the ellipse is what counts; pupil + brow are only here so the drawing looks finished.
        foreach (var (id, e) in new[] { ("eye-left", art.EyeLeft), ("eye-right", art.EyeRight) })
        {
            var p = art.Palette;
            sb.AppendLine(string.Format(ci,
                """  <ellipse id="{0}" cx="{1}" cy="{2}" rx="{3}" ry="{4}" fill="{5}" stroke="{6}" stroke-width="3"/>""",
                id, e.X, e.Y, e.Rx, e.Ry, CharacterPalette.Hex(p.EyeWhite), CharacterPalette.Hex(p.EyeInk)));
            sb.AppendLine(string.Format(ci, """  <ellipse id="{0}-pupil" cx="{1}" cy="{2}" rx="{3:0.##}" ry="{4:0.##}" fill="{5}"/>""",
                id, e.X, e.Y, e.Rx * 7.5 / 16, e.Ry * 8.5 / 19, CharacterPalette.Hex(p.Pupil)));
        }

        Group("mouth", art.Mouth, extra: """ data-note="the OPEN mouth (the app hides it until the character talks)" """.TrimEnd());
        Group("face", art.Face);

        // Arms: stored in arm coordinates; drawn here at the shoulders. The left arm is a mirror (display only).
        var right = Matrix.Identity;
        right.Translate(CharacterArt.ShoulderRight.X, CharacterArt.ShoulderRight.Y);
        var left = new Matrix(-1, 0, 0, 1, CharacterArt.ShoulderLeft.X, CharacterArt.ShoulderLeft.Y);
        sb.AppendLine("""  <g id="arm-left" data-note="mirror of arm-right, for display only: edit arm-right">""");
        foreach (var s in art.Arm.Concat(art.WingTip)) sb.AppendLine("    " + ShapeXml(s, left));
        sb.AppendLine("  </g>");
        sb.AppendLine("""  <g id="arm-right">""");
        foreach (var s in art.Arm) sb.AppendLine("    " + ShapeXml(s, right));
        Group("wingtip-right", art.WingTip, right, "    ");
        sb.AppendLine("  </g>");
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    static string Metadata(CharacterArt art)
    {
        var p = art.Palette;
        // Every line the character can say, so the AI can rewrite all of them in the new character's own nature.
        var lines = new JsonObject
        {
            ["greetFriend"] = Arr("Hi {who}!", "Oh look, it's {who}!"),
            ["greetStranger"] = Arr("Hi stranger!", "Hey you. Yes, YOU."),
            ["friendStare"] = Arr("I see you, {who}.", "Eyes on your OWN screen, {who}."),
            ["enough"] = Arr("Okay {who}, that's enough."),
            ["seriously"] = Arr("Seriously, {who}. Eyes off."),
            ["lastWarning"] = Arr("LAST warning, {who}!", "{who}. I know wing-fu."),
            ["pissed"] = Arr("THAT'S IT, {who}!!", "QUACK QUACK QUACK!!"),
            ["letGo"] = Arr("Fine. Stare. See if I care."),
            ["bye"] = Arr("Bye {who}!"),
            ["tooClose"] = Arr("BACK UP!!", "Personal space!!"),
            ["guardOn"] = Arr("Boss left. I'm in charge."),
            ["lockCancelled"] = Arr("Oh! You're here. Never mind!", "Phew. Thought you left me."),
        };
        foreach (var g in new[]
                 {
                     Gestures.Dragged, Gestures.Landed, Gestures.Poked, Gestures.FootTap, Gestures.Yawn, Gestures.WatchingYou,
                     Gestures.FingerWag, Gestures.FistShake, Gestures.PutEmUp, Gestures.Beckon, Gestures.TalkToTheWing,
                     Gestures.PuffUp, Gestures.Tantrum, Gestures.Smug,
                 })
            lines[g.Key] = Arr(g.Lines);

        var json = new JsonObject
        {
            ["name"] = art.Name,
            ["author"] = art.Author ?? "",
            ["colors"] = new JsonObject
            {
                ["skin"] = CharacterPalette.Hex(p.Skin),
                ["rage"] = CharacterPalette.Hex(p.Rage),
                ["hand"] = CharacterPalette.Hex(p.Hand),
                ["handOutline"] = CharacterPalette.Hex(p.HandInk),
                ["eyeWhite"] = CharacterPalette.Hex(p.EyeWhite),
                ["eyeOutline"] = CharacterPalette.Hex(p.EyeInk),
                ["pupil"] = CharacterPalette.Hex(p.Pupil),
                ["brow"] = CharacterPalette.Hex(p.Brow),
            },
            ["lines"] = lines,
            ["gestures"] = new JsonObject
            {
                ["WatchingYou"] = true, ["FingerWag"] = true, ["FistShake"] = true, ["PutEmUp"] = true, ["Beckon"] = true,
                ["TalkToTheWing"] = true, ["PuffUp"] = true, ["Tantrum"] = true,
            },
        };
        var text = json.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        // It sits inside XML: lines like "#@$%&!" must be escaped there (the loader unescapes them again).
        text = text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        return string.Join('\n', text.Split('\n').Select(l => "    " + l.TrimEnd('\r')));
    }

    static JsonArray Arr(params string[] s) => new(s.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());

    static string ShapeXml(ArtShape s, Matrix? m)
    {
        var ci = CultureInfo.InvariantCulture;
        var g = s.Geometry;
        string paint = $"fill=\"{(s.Fill is Color f ? CharacterPalette.Hex(f) : "none")}\"" +
                       (s.Stroke is Color st ? string.Format(ci, " stroke=\"{0}\" stroke-width=\"{1}\" stroke-linejoin=\"round\" stroke-linecap=\"round\"", CharacterPalette.Hex(st), s.StrokeWidth) : "") +
                       (s.Opacity < 1 ? string.Format(ci, " opacity=\"{0}\"", s.Opacity) : "");

        if (g is EllipseGeometry e && m == null)
        {
            // Same geometry the app draws (outline centred on it, exactly like SVG): loads back pixel-identical.
            return string.Format(ci, "<ellipse cx=\"{0}\" cy=\"{1}\" rx=\"{2}\" ry=\"{3}\" {4}/>",
                e.Center.X, e.Center.Y, e.RadiusX, e.RadiusY, paint);
        }
        // Path data with the transform applied to every point (an affine transform keeps curves as curves).
        var total = g.Transform?.Value ?? Matrix.Identity;
        if (m is Matrix mm) total.Append(mm);
        var path = PathGeometry.CreateFromGeometry(g);
        return $"<path d=\"{PathData(path, total)}\" {paint}/>";
    }

    static string PathData(PathGeometry g, Matrix m)
    {
        var ci = CultureInfo.InvariantCulture;
        // CreateFromGeometry keeps the source transform on the PathGeometry, not in the points: apply it ourselves.
        string P(Point p) { p = m.Transform(p); return string.Format(ci, "{0:0.##},{1:0.##}", p.X, p.Y); }
        var sb = new StringBuilder();
        foreach (var f in g.Figures)
        {
            sb.Append("M ").Append(P(f.StartPoint)).Append(' ');
            foreach (var seg in f.Segments)
            {
                switch (seg)
                {
                    case LineSegment l: sb.Append("L ").Append(P(l.Point)).Append(' '); break;
                    case PolyLineSegment pl: foreach (var pt in pl.Points) sb.Append("L ").Append(P(pt)).Append(' '); break;
                    case BezierSegment b: sb.Append("C ").Append(P(b.Point1)).Append(' ').Append(P(b.Point2)).Append(' ').Append(P(b.Point3)).Append(' '); break;
                    case PolyBezierSegment pb:
                        for (int i = 0; i + 2 < pb.Points.Count; i += 3)
                            sb.Append("C ").Append(P(pb.Points[i])).Append(' ').Append(P(pb.Points[i + 1])).Append(' ').Append(P(pb.Points[i + 2])).Append(' ');
                        break;
                    case QuadraticBezierSegment q: sb.Append("Q ").Append(P(q.Point1)).Append(' ').Append(P(q.Point2)).Append(' '); break;
                    case PolyQuadraticBezierSegment pq:
                        for (int i = 0; i + 1 < pq.Points.Count; i += 2)
                            sb.Append("Q ").Append(P(pq.Points[i])).Append(' ').Append(P(pq.Points[i + 1])).Append(' ');
                        break;
                    case ArcSegment a:
                        sb.Append(string.Format(ci, "A {0:0.##},{1:0.##} {2:0.##} {3} {4} ", a.Size.Width, a.Size.Height, a.RotationAngle,
                            a.IsLargeArc ? 1 : 0, a.SweepDirection == SweepDirection.Clockwise ? 1 : 0)).Append(P(a.Point)).Append(' ');
                        break;
                }
            }
            if (f.IsClosed) sb.Append("Z ");
        }
        return sb.ToString().Trim();
    }

    // =====================================================================================================
    //  Import
    // =====================================================================================================

    /// <summary>Pulls an &lt;svg&gt;...&lt;/svg&gt; out of any text (e.g. a whole ChatGPT / Claude reply with ``` fences).</summary>
    public static string? ExtractSvg(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        int start = text.IndexOf("<svg", StringComparison.OrdinalIgnoreCase);
        int end = text.LastIndexOf("</svg>", StringComparison.OrdinalIgnoreCase);
        return start >= 0 && end > start ? text[start..(end + 6)] : null;
    }

    /// <summary>Is this text a Feisty Duck character (an SVG with our part ids)?</summary>
    public static bool LooksLikeCharacter(string? text)
    {
        var svg = ExtractSvg(text);
        return svg != null && Regex.IsMatch(svg, @"id\s*=\s*[""']head[""']") && Regex.IsMatch(svg, @"id\s*=\s*[""']body[""']");
    }

    public static CharacterArt Load(string svgText, string? source)
    {
        var svg = ExtractSvg(svgText) ?? throw new InvalidDataException("That doesn't contain an <svg> drawing.");
        if (svg.Length > MaxBytes) throw new InvalidDataException("The drawing is too big (over 2 MB).");
        // AI chats often write a bare "&" in a speech line ("#@$%&!", "Tom & Jerry"), which isn't valid XML: fix it.
        svg = Regex.Replace(svg, @"&(?!(?:amp|lt|gt|quot|apos|#\d+|#x[0-9a-fA-F]+);)", "&amp;");

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,  // no entities / external DTDs
            XmlResolver = null,                      // never fetch anything
            MaxCharactersInDocument = MaxBytes,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        XElement root;
        using (var r = XmlReader.Create(new StringReader(svg), settings))
            root = XElement.Load(r);

        var warnings = new List<string>();
        var gradients = ReadGradientColors(root);

        // ---- metadata (JSON)
        var meta = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "metadata" && (string?)e.Attribute("id") == MetadataId)
                   ?? root.Descendants().FirstOrDefault(e => e.Name.LocalName == "metadata");
        JsonNode? json = null;
        if (meta != null)
        {
            string raw = meta.Value.Trim();
            int a = raw.IndexOf('{'), b = raw.LastIndexOf('}');
            if (a >= 0 && b > a)
            {
                try { json = JsonNode.Parse(raw[a..(b + 1)], documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
                catch (JsonException) { warnings.Add("The settings block (metadata) isn't valid JSON, so default colours and lines are used."); }
            }
        }

        var duck = CharacterArt.Duck;
        var palette = ReadPalette(json?["colors"], duck.Palette);
        int shapeCount = 0;

        List<ArtShape> Part(string id, List<ArtShape> fallback, Matrix? toLocal = null, bool required = true)
        {
            var g = root.Descendants().FirstOrDefault(e => (string?)e.Attribute("id") == id);
            if (g == null)
            {
                if (required) warnings.Add($"No \"{id}\" part, so the duck's is used.");
                return fallback;
            }
            var list = new List<ArtShape>();
            Collect(g, Inherited(g), list, warnings, gradients, ref shapeCount, skipIds: id == "arm-right" ? new[] { "wingtip-right" } : null);
            if (toLocal is Matrix m)
            {
                list = list.Select(s =>
                {
                    var geo = s.Geometry.Clone();
                    var total = geo.Transform?.Value ?? Matrix.Identity;
                    total.Append(m);
                    geo.Transform = new MatrixTransform(total);
                    geo.Freeze();
                    return s with { Geometry = geo };
                }).ToList();
            }
            if (list.Count == 0 && required) warnings.Add($"The \"{id}\" part is empty.");
            return list;
        }

        var toArm = new Matrix(1, 0, 0, 1, -CharacterArt.ShoulderRight.X, -CharacterArt.ShoulderRight.Y);
        string name = Clean((string?)json?["name"]) ?? Path.GetFileNameWithoutExtension(source) ?? "My character";

        var art = new CharacterArt
        {
            Name = name,
            Author = Clean((string?)json?["author"]),
            Source = source,
            FootLeft = Part("foot-left", duck.FootLeft),
            FootRight = Part("foot-right", duck.FootRight),
            Tail = Part("tail", duck.Tail, required: false),
            Body = Part("body", duck.Body),
            Head = Part("head", duck.Head),
            Face = Part("face", duck.Face, required: false),
            Mouth = Part("mouth", duck.Mouth),
            Arm = Part("arm-right", duck.Arm, toArm),
            WingTip = Part("wingtip-right", duck.WingTip, toArm, required: false),
            Cap = root.Descendants().Any(e => (string?)e.Attribute("id") == "cap") ? Part("cap", new List<ArtShape>(), required: false) : null,
            EyeLeft = ReadEye(root, "eye-left", duck.EyeLeft, warnings),
            EyeRight = ReadEye(root, "eye-right", duck.EyeRight, warnings),
            Palette = palette,
            Personality = ReadPersonality(json),
        };
        if (art.Mouth.Count > 0)
        {
            // The mouth opens downwards from its top edge.
            var bounds = Rect.Empty;
            foreach (var s in art.Mouth) bounds.Union(s.Geometry.Bounds);
            if (!bounds.IsEmpty) art = Copy(art, new Point(bounds.X + bounds.Width / 2, bounds.Y));
        }
        if (shapeCount >= MaxShapes) warnings.Add($"Only the first {MaxShapes} shapes were used.");
        art.Warnings.AddRange(warnings.Distinct());
        return art;
    }

    static CharacterArt Copy(CharacterArt a, Point mouthPivot) => new()
    {
        Name = a.Name, Author = a.Author, Source = a.Source,
        FootLeft = a.FootLeft, FootRight = a.FootRight, Tail = a.Tail, Body = a.Body, Head = a.Head, Face = a.Face,
        Mouth = a.Mouth, Arm = a.Arm, WingTip = a.WingTip, Cap = a.Cap, EyeLeft = a.EyeLeft, EyeRight = a.EyeRight,
        Palette = a.Palette, Personality = a.Personality, MouthPivot = mouthPivot,
    };

    static string? Clean(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length > 40 ? s[..40] : s;
    }

    static EyeSpot ReadEye(XElement root, string id, EyeSpot fallback, List<string> warnings)
    {
        var e = root.Descendants().FirstOrDefault(x => (string?)x.Attribute("id") == id);
        if (e == null) { warnings.Add($"No \"{id}\", so the duck's eye position is used."); return fallback; }
        // An <ellipse>/<circle>, or a group containing one.
        var shape = e.Name.LocalName is "ellipse" or "circle" ? e
            : e.Descendants().FirstOrDefault(x => x.Name.LocalName is "ellipse" or "circle");
        if (shape == null) { warnings.Add($"\"{id}\" should be an ellipse."); return fallback; }
        double cx = Num(shape, "cx"), cy = Num(shape, "cy");
        double rx = shape.Name.LocalName == "circle" ? Num(shape, "r") : Num(shape, "rx");
        double ry = shape.Name.LocalName == "circle" ? Num(shape, "r") : Num(shape, "ry");
        var m = Accumulated(shape);
        var c = m.Transform(new Point(cx, cy));
        double sx = Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12), sy = Math.Sqrt(m.M21 * m.M21 + m.M22 * m.M22);
        rx *= sx; ry *= sy;
        if (rx < 3 || ry < 3 || double.IsNaN(c.X)) { warnings.Add($"\"{id}\" is too small."); return fallback; }
        return new EyeSpot(c.X, c.Y, Math.Min(rx, 40), Math.Min(ry, 40));
    }

    static CharacterPalette ReadPalette(JsonNode? colors, CharacterPalette d)
    {
        Color Get(string key, Color fallback) => TryColor((string?)colors?[key], out var c) ? c : fallback;
        return new CharacterPalette
        {
            Skin = Get("skin", d.Skin),
            Rage = Get("rage", d.Rage),
            Hand = Get("hand", d.Hand),
            HandInk = Get("handOutline", d.HandInk),
            EyeWhite = Get("eyeWhite", d.EyeWhite),
            EyeInk = Get("eyeOutline", d.EyeInk),
            Pupil = Get("pupil", d.Pupil),
            Brow = Get("brow", d.Brow),
        };
    }

    static CharacterPersonality ReadPersonality(JsonNode? json)
    {
        var p = new CharacterPersonality { Custom = true };
        if (json?["lines"] is JsonObject lines)
        {
            foreach (var (key, value) in lines)
            {
                if (value is not JsonArray arr) continue;
                var list = arr.Select(v => Line((string?)v)).Where(v => v != null).Cast<string>().Take(20).ToArray();
                if (list.Length > 0) p.Lines[key] = list;
            }
        }
        if (json?["gestures"] is JsonObject g)
            foreach (var (key, value) in g)
                if (value is JsonValue v && v.TryGetValue<bool>(out bool on) && !on) p.DisabledGestures.Add(key);
        return p;
    }

    static string? Line(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length > 70 ? s[..70] : s;
    }

    // ---------------------------------------------------------------- shapes

    sealed record Paint(Color? Fill, Color? Stroke, double StrokeWidth, double Opacity);

    static Paint Inherited(XElement e)
    {
        // Paint inherited from the ancestors of a part group (SVG default: black fill, no stroke).
        var chain = e.Ancestors().Reverse().ToList();
        var p = new Paint(Colors.Black, null, 1, 1);
        foreach (var a in chain) p = Apply(a, p, null);
        return p;
    }

    static void Collect(XElement e, Paint inherited, List<ArtShape> output, List<string> warnings,
                        Dictionary<string, Color> gradients, ref int count, string[]? skipIds = null)
    {
        var paint = Apply(e, inherited, gradients);
        string tag = e.Name.LocalName;
        if (tag is "script" or "image" or "foreignObject" or "use" or "style" or "metadata" or "defs" or "title" or "desc"
            or "linearGradient" or "radialGradient" or "pattern" or "mask" or "clipPath" or "filter" or "text")
            return;
        if (skipIds != null && skipIds.Contains((string?)e.Attribute("id"))) return;
        if (string.Equals((string?)e.Attribute("display"), "none", StringComparison.OrdinalIgnoreCase)) return;

        if (tag is "g" or "svg" or "a")
        {
            foreach (var child in e.Elements()) Collect(child, paint, output, warnings, gradients, ref count, skipIds);
            return;
        }
        if (count >= MaxShapes) return;

        Geometry? g = null;
        try
        {
            g = tag switch
            {
                "path" => ParsePath((string?)e.Attribute("d"), (string?)e.Attribute("fill-rule") ?? Style(e, "fill-rule")),
                "rect" => RectGeometryOf(e),
                "circle" => new EllipseGeometry(new Point(Num(e, "cx"), Num(e, "cy")), Num(e, "r"), Num(e, "r")),
                "ellipse" => new EllipseGeometry(new Point(Num(e, "cx"), Num(e, "cy")), Num(e, "rx"), Num(e, "ry")),
                "line" => new LineGeometry(new Point(Num(e, "x1"), Num(e, "y1")), new Point(Num(e, "x2"), Num(e, "y2"))),
                "polyline" => Poly((string?)e.Attribute("points"), closed: false),
                "polygon" => Poly((string?)e.Attribute("points"), closed: true),
                _ => null,
            };
        }
        catch (Exception)
        {
            warnings.Add($"A <{tag}> shape couldn't be read and was skipped.");
            return;
        }
        if (g == null || g.Bounds.IsEmpty) return;

        var m = Accumulated(e);
        if (!m.IsIdentity) g.Transform = new MatrixTransform(m);
        g.Freeze();
        double scale = Math.Sqrt(Math.Abs(m.Determinant));
        if (scale <= 0 || double.IsNaN(scale)) scale = 1;

        if (paint.Fill == null && paint.Stroke == null) return;
        output.Add(new ArtShape(g, paint.Fill, paint.Stroke, paint.Stroke == null ? 0 : paint.StrokeWidth * scale, paint.Opacity));
        count++;
    }

    static Paint Apply(XElement e, Paint p, Dictionary<string, Color>? gradients)
    {
        Color? fill = p.Fill, stroke = p.Stroke;
        double width = p.StrokeWidth, opacity = p.Opacity;
        string? v;
        if ((v = Attr(e, "fill")) != null) fill = PaintColor(v, fill, gradients);
        if ((v = Attr(e, "stroke")) != null) stroke = PaintColor(v, stroke, gradients);
        if ((v = Attr(e, "stroke-width")) != null && TryNum(v, out double w)) width = w;
        double own = 1;
        if ((v = Attr(e, "opacity")) != null && TryNum(v, out double o)) own *= Math.Clamp(o, 0, 1);
        if ((v = Attr(e, "fill-opacity")) != null && TryNum(v, out double fo) && fill is Color fc)
            fill = Color.FromArgb((byte)(fc.A * Math.Clamp(fo, 0, 1)), fc.R, fc.G, fc.B);
        if ((v = Attr(e, "stroke-opacity")) != null && TryNum(v, out double so) && stroke is Color sc)
            stroke = Color.FromArgb((byte)(sc.A * Math.Clamp(so, 0, 1)), sc.R, sc.G, sc.B);
        return new Paint(fill, stroke, width, opacity * own);
    }

    /// <summary>An attribute, or the same property inside style="...".</summary>
    static string? Attr(XElement e, string name) => (string?)e.Attribute(name) ?? Style(e, name);

    static string? Style(XElement e, string name)
    {
        var style = (string?)e.Attribute("style");
        if (style == null) return null;
        foreach (var part in style.Split(';'))
        {
            int colon = part.IndexOf(':');
            if (colon > 0 && part[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                return part[(colon + 1)..].Trim();
        }
        return null;
    }

    static Color? PaintColor(string v, Color? current, Dictionary<string, Color>? gradients)
    {
        v = v.Trim();
        if (v.Equals("none", StringComparison.OrdinalIgnoreCase) || v.Equals("transparent", StringComparison.OrdinalIgnoreCase)) return null;
        if (v.Equals("inherit", StringComparison.OrdinalIgnoreCase) || v.Equals("currentColor", StringComparison.OrdinalIgnoreCase)) return current;
        var url = Regex.Match(v, @"url\(\s*#([^)\s]+)\s*\)");
        if (url.Success) return gradients != null && gradients.TryGetValue(url.Groups[1].Value, out var gc) ? gc : current;
        return TryColor(v, out var c) ? c : current;
    }

    static bool TryColor(string? v, out Color c)
    {
        c = default;
        if (string.IsNullOrWhiteSpace(v)) return false;
        v = v.Trim();
        var rgb = Regex.Match(v, @"^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)\s*(?:,\s*([\d.]+)\s*)?\)$");
        if (rgb.Success)
        {
            byte B(string s) => (byte)Math.Clamp(double.Parse(s, CultureInfo.InvariantCulture), 0, 255);
            double alpha = rgb.Groups[4].Success ? double.Parse(rgb.Groups[4].Value, CultureInfo.InvariantCulture) : 1;
            c = Color.FromArgb((byte)(Math.Clamp(alpha, 0, 1) * 255), B(rgb.Groups[1].Value), B(rgb.Groups[2].Value), B(rgb.Groups[3].Value));
            return true;
        }
        if (Regex.IsMatch(v, "^#[0-9a-fA-F]{3}$")) v = "#" + v[1] + v[1] + v[2] + v[2] + v[3] + v[3];
        try
        {
            c = (Color)ColorConverter.ConvertFromString(v);
            return true;
        }
        catch (Exception) { return false; }
    }

    /// <summary>Gradients aren't drawn; a shape filled with one gets its first colour (keeps AI drawings working).</summary>
    static Dictionary<string, Color> ReadGradientColors(XElement root)
    {
        var map = new Dictionary<string, Color>();
        foreach (var g in root.Descendants().Where(e => e.Name.LocalName is "linearGradient" or "radialGradient"))
        {
            var id = (string?)g.Attribute("id");
            var stop = g.Elements().FirstOrDefault(e => e.Name.LocalName == "stop");
            if (id != null && stop != null && TryColor(Attr(stop, "stop-color"), out var c)) map[id] = c;
        }
        return map;
    }

    static Geometry? ParsePath(string? d, string? fillRule)
    {
        if (string.IsNullOrWhiteSpace(d)) return null;
        // SVG's default fill rule is "nonzero" (F1 in WPF's path language); WPF's default would be even-odd.
        string rule = string.Equals(fillRule, "evenodd", StringComparison.OrdinalIgnoreCase) ? "F0 " : "F1 ";
        return Geometry.Parse(rule + NormalizeArcFlags(d));
    }

    /// <summary>SVG allows arc flags without separators ("a5 5 0 015 5"); WPF needs them separated.</summary>
    static string NormalizeArcFlags(string d)
    {
        if (d.IndexOf('a') < 0 && d.IndexOf('A') < 0) return d;
        return Regex.Replace(d, @"([aA])((?:\s*[-+]?[\d.]+(?:e[-+]?\d+)?[\s,]*){3})([01])\s*,?\s*([01])\s*,?\s*", m => $"{m.Groups[1].Value}{m.Groups[2].Value} {m.Groups[3].Value} {m.Groups[4].Value} ");
    }

    static Geometry RectGeometryOf(XElement e)
    {
        double x = Num(e, "x"), y = Num(e, "y"), w = Num(e, "width"), h = Num(e, "height");
        double rx = Num(e, "rx"), ry = e.Attribute("ry") != null ? Num(e, "ry") : rx;
        if (e.Attribute("ry") != null && e.Attribute("rx") == null) rx = ry;
        return new RectangleGeometry(new Rect(x, y, Math.Max(0, w), Math.Max(0, h)), rx, ry);
    }

    static Geometry? Poly(string? points, bool closed)
    {
        if (string.IsNullOrWhiteSpace(points)) return null;
        var nums = Regex.Matches(points, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        if (nums.Count < 4) return null;
        var fig = new PathFigure { StartPoint = new Point(nums[0], nums[1]), IsClosed = closed, IsFilled = true };
        for (int i = 2; i + 1 < nums.Count; i += 2) fig.Segments.Add(new LineSegment(new Point(nums[i], nums[i + 1]), true));
        return new PathGeometry(new[] { fig }) { FillRule = FillRule.Nonzero };
    }

    static double Num(XElement e, string name) => TryNum((string?)e.Attribute(name), out double v) ? v : 0;

    static bool TryNum(string? s, out double v)
    {
        v = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim();
        if (s.EndsWith("px", StringComparison.OrdinalIgnoreCase)) s = s[..^2];
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
    }

    /// <summary>The element's own transform combined with all its ancestors' (SVG transform syntax).</summary>
    static Matrix Accumulated(XElement e)
    {
        var m = Matrix.Identity;
        for (var x = e; x != null; x = x.Parent)
        {
            var t = ParseTransform((string?)x.Attribute("transform"));
            m.Append(t); // apply own first, then parent's
        }
        return m;
    }

    static Matrix ParseTransform(string? t)
    {
        var m = Matrix.Identity;
        if (string.IsNullOrWhiteSpace(t)) return m;
        var ops = Regex.Matches(t, @"(matrix|translate|scale|rotate|skewX|skewY)\s*\(([^)]*)\)");
        var list = new List<Matrix>();
        foreach (Match op in ops)
        {
            var a = Regex.Matches(op.Groups[2].Value, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")
                         .Select(x => double.Parse(x.Value, CultureInfo.InvariantCulture)).ToArray();
            var k = Matrix.Identity;
            switch (op.Groups[1].Value)
            {
                case "matrix" when a.Length >= 6: k = new Matrix(a[0], a[1], a[2], a[3], a[4], a[5]); break;
                case "translate" when a.Length >= 1: k.Translate(a[0], a.Length > 1 ? a[1] : 0); break;
                case "scale" when a.Length >= 1: k.Scale(a[0], a.Length > 1 ? a[1] : a[0]); break;
                case "rotate" when a.Length >= 1:
                    if (a.Length >= 3) k.RotateAt(a[0], a[1], a[2]); else k.Rotate(a[0]);
                    break;
                case "skewX" when a.Length >= 1: k.Skew(a[0], 0); break;
                case "skewY" when a.Length >= 1: k.Skew(0, a[0]); break;
            }
            list.Add(k);
        }
        // "translate(...) scale(...)" applies the RIGHT-most operation first.
        for (int i = list.Count - 1; i >= 0; i--) m.Append(list[i]);
        return m;
    }

    /// <summary>Gesture keys a character can switch off (see "gestures" in the metadata).</summary>
    public static IEnumerable<string> PartNames => PartIds;
}
