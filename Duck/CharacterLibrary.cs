using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FeistyDuck.Platform;

namespace FeistyDuck.Duck;

/// <summary>
/// The characters you've added (kept by the app in %AppData%\FeistyDuck\characters - you never need to touch
/// the folder: add them by pasting / dropping / picking a file). The duck is built in and always there.
/// Which one is active is the "Character" setting in appsettings.json ("Duck" or a character's name).
/// </summary>
public static class CharacterLibrary
{
    public const string BuiltInName = "Duck";

    public static string Folder { get; } = Path.Combine(AppSettings.Folder, "characters");

    public sealed record Entry(string Name, string File);

    /// <summary>Added characters (the built-in duck isn't listed here).</summary>
    public static IReadOnlyList<Entry> List()
    {
        try
        {
            if (!Directory.Exists(Folder)) return Array.Empty<Entry>();
            return Directory.GetFiles(Folder, "*.svg")
                .Select(f => new Entry(Path.GetFileNameWithoutExtension(f), f))
                .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Listing characters");
            return Array.Empty<Entry>();
        }
    }

    /// <summary>The character with this name, or the duck (with a warning) if it's missing or broken.</summary>
    public static CharacterArt Load(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Equals(BuiltInName, StringComparison.OrdinalIgnoreCase))
            return CharacterArt.Duck;
        var entry = List().FirstOrDefault(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (entry == null)
        {
            Log.Info($"Character '{name}' not found - using the duck");
            return CharacterArt.Duck;
        }
        try
        {
            var art = SvgCharacter.Load(File.ReadAllText(entry.File), entry.File);
            return art;
        }
        catch (Exception ex)
        {
            Log.Error(ex, $"Loading character '{name}'");
            return CharacterArt.Duck;
        }
    }

    /// <summary>
    /// Checks and stores a character from any text (a file, or a whole ChatGPT / Claude reply).
    /// Returns the loaded art (with its name) - throws with a friendly message if it isn't a character.
    /// </summary>
    public static CharacterArt Add(string text)
    {
        var svg = SvgCharacter.ExtractSvg(text)
                  ?? throw new InvalidDataException("I couldn't find a drawing (<svg>...</svg>) in that. Copy the AI's whole answer, or just the SVG code.");
        var art = SvgCharacter.Load(svg, null); // validates; throws on broken XML
        if (art.Warnings.Count >= 6)
            throw new InvalidDataException("That drawing is missing most of the parts the duck needs (head, body, arms...). Ask the AI to keep every id from the template.");

        Directory.CreateDirectory(Folder);
        string name = SafeName(art.Name);
        if (name.Equals(BuiltInName, StringComparison.OrdinalIgnoreCase)) name = "My duck";
        string path = Path.Combine(Folder, name + ".svg");
        File.WriteAllText(path, svg, Encoding.UTF8);
        Log.Info($"Character added: {name}");
        return SvgCharacter.Load(svg, path) is var stored ? Rename(stored, name) : art;
    }

    /// <summary>
    /// The character as one piece of SVG text, ready to send to someone (they paste it, drop it on their duck,
    /// or add it as a file). For the built-in duck this is the template.
    /// </summary>
    public static string ExportForSharing(CharacterArt art)
    {
        if (art.Source != null && File.Exists(art.Source))
        {
            var svg = SvgCharacter.ExtractSvg(File.ReadAllText(art.Source));
            if (svg != null) return svg;
        }
        return SvgCharacter.ExportTemplate(CharacterArt.Duck);
    }

    /// <summary>A file name for a shared character ("Grumpy Cat.svg").</summary>
    public static string FileNameFor(CharacterArt art) => SafeName(art.Source == null ? BuiltInName : art.Name) + ".svg";

    public static void Remove(string name)
    {
        var e = List().FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (e == null) return;
        try { File.Delete(e.File); Log.Info($"Character removed: {name}"); }
        catch (Exception ex) { Log.Error(ex, "Removing character"); }
    }

    static CharacterArt Rename(CharacterArt a, string name) => a.Name == name ? a : SvgCharacterRename(a, name);

    static CharacterArt SvgCharacterRename(CharacterArt a, string name)
    {
        var copy = new CharacterArt
        {
            Name = name, Author = a.Author, Source = a.Source,
            FootLeft = a.FootLeft, FootRight = a.FootRight, Tail = a.Tail, Body = a.Body, Head = a.Head, Face = a.Face,
            Mouth = a.Mouth, Arm = a.Arm, WingTip = a.WingTip, Cap = a.Cap, EyeLeft = a.EyeLeft, EyeRight = a.EyeRight,
            MouthPivot = a.MouthPivot, Palette = a.Palette, Personality = a.Personality,
        };
        copy.Warnings.AddRange(a.Warnings);
        return copy;
    }

    static string SafeName(string? name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var s = new string((name ?? "").Where(c => !invalid.Contains(c)).ToArray()).Trim().TrimEnd('.');
        if (s.Length == 0) s = "My character";
        return s.Length > 40 ? s[..40] : s;
    }

    // ---------------------------------------------------------------- the prompt for ChatGPT / Claude

    /// <summary>Everything an AI chat needs, in one paste: instructions + the duck itself (as the template).</summary>
    public static string BuildPrompt(string idea)
    {
        idea = string.IsNullOrWhiteSpace(idea) ? "a grumpy cat" : idea.Trim();
        string template = SvgCharacter.ExportTemplate(CharacterArt.Duck);
        return $$"""
            You are helping me make a new character for "Feisty Duck", a cartoon desktop buddy (a Windows app) that
            sits on my screen, watches people, and acts out gestures. Below is the duck as an SVG file.

            Please redraw it as: **{{idea}}**

            ==================================================================================================
            HOW WE'LL WORK (please follow this order)
            ==================================================================================================
            STEP 1 - Show me a LIVE ANIMATED PREVIEW first, not the final file.
              Make one self-contained HTML page (show it as a preview / artifact / canvas if you can) with your new
              character as inline SVG, plus CSS animations that move the parts EXACTLY the way the app will:
                - #tail        rotate -15deg <-> 15deg around (70px, 165px)
                - #head        rotate -8deg <-> 8deg around (130px, 150px)   (the eyes and face ride along)
                - #arm-right   rotate 0deg -> -70deg -> 0deg around (192px, 172px)   (like a wave / pointing up)
                - #arm-left    the mirror: rotate 0deg -> 70deg -> 0deg around (68px, 172px)
                - #mouth       scaleY 0 -> 1 -> 0 from its top edge (talking)
                - #foot-left / #foot-right  translateY 0 -> -10px, taking turns (stomping)
                - #body        scale 1 -> 1.08 around (130px, 248px) (puffing up)
              Use "transform-box: view-box" and "transform-origin: <x>px <y>px" so the pivots are right, and add
              buttons to play each movement on its own. Then ask me what to change.
            STEP 2 - I'll ask for tweaks. Update the preview each time, until I say "final".
            STEP 3 - When I say "final": reply with the complete, clean SVG (no HTML, no CSS, no animation) inside
              ONE code block marked ```svg, so the chat shows a COPY button on it - I'll click Copy and paste it into
              the app. Put the whole file in that one block (don't split it, don't shorten it with "..."), with
              nothing after it except an optional one-line note. If you can also offer it as a downloadable .svg
              file, that's welcome too, but ALWAYS include the copyable code block.

            ==================================================================================================
            FIXED RULES - breaking any of these can make the character NOT WORK in the app
            ==================================================================================================
            1. Keep the root <svg> and viewBox="-30 -10 320 290". Keep the same coordinate system: the character
               stands inside x 0-260, y 0-280, feet on y=258.
            2. Keep EVERY id, spelled exactly: foot-left, foot-right, tail, body, head, eye-left, eye-right, mouth,
               face, arm-left, arm-right, wingtip-right, and <metadata id="feisty-character">. Put each part's
               shapes INSIDE its group. wingtip-right stays nested inside arm-right.
            3. Keep the joints: shoulders at (192,172) and (68,172); arms stick out SIDEWAYS from the shoulders
               (arm-right extends to the right, ending around x=250-280). Tail attached near (70,165). Head centred
               near (130,96). The app rotates parts around these points; moved joints = detached limbs.
            4. eye-left and eye-right must each stay ONE plain <ellipse> (cx, cy, rx, ry). Don't draw pupils,
               eyelids or eyebrows: the app draws and animates them (it follows people with its eyes, blinks, glares).
            5. "mouth" = the OPEN mouth only (the app hides it and opens it downward when talking). Put noses,
               beaks, muzzles, cheeks and whiskers in "face" (drawn on top of the mouth).
            6. arm-left is display-only: the app mirrors arm-right for the left arm. Change both the same way.
            7. Gesture hands (pointing, fists, two fingers, open hand) are drawn by the app in "hand" /
               "handOutline" colours from the metadata. "wingtip-right" is only the resting hand/paw/claw.
            8. Allowed shapes ONLY: path, ellipse, circle, rect, polygon, polyline, line, g. Flat colours via
               fill / stroke / stroke-width / opacity attributes. NOT allowed (ignored or rejected): gradients,
               filters, masks, clip paths, images, text, <style>, CSS classes, <use>, scripts, external links.
            9. Head shapes in the "skin" colour turn red when the character is furious, and the eyelids are
               painted with "skin" - so set "skin" to the main head colour.
            10. The metadata must stay valid JSON. Keep the keys: name (short!), author, colors {skin, rage, hand,
                handOutline, eyeWhite, eyeOutline, pupil, brow}, lines {...}, gestures {...}.

            ==================================================================================================
            MAKE IT YOURS (encouraged)
            ==================================================================================================
            - Shapes and colours of everything: ears, horns, fur, scales, hats, glasses (glasses go in "face"),
              tails, paws, claws. Bold dark outlines (stroke-width 3-3.5) look best at small sizes.
            - Switch off gestures that don't suit it, e.g. "PutEmUp": false.
            - Make it cute, funny and a bit feisty!

            ==================================================================================================
            GIVE IT ITS OWN NATURE (important - please don't skip this)
            ==================================================================================================
            The template's "lines" are a DUCK talking: feathers, wings, a beak, quacking. Your character is not
            a duck, so REWRITE EVERY LINE to fit what it IS - what it's made of, the sounds it makes, how it
            moves and what it cares about. Think about its nature first, then write each line from there.
              Examples of the same moment (being picked up with the mouse), by nature:
                duck:   "Not the feathers!"            robot:  "Your hands are cold!" / "Mind my circuits!"
                cat:    "Not the fur! I just groomed!" dragon: "Careful, I'm flammable!"
                ghost:  "You can TOUCH me?!"           potato: "I bruise easily!"
              Swap the body words (feathers / wing / beak -> fur, scales, metal, bolts, paws, claws, visor...),
              the sounds (QUACK -> BEEP, MEOW, ROAR, HISS...) and the jokes (wing-fu -> whatever suits it).
              Do NOT mention ducks, feathers, wings, beaks or quacking - unless the character really is a bird.
            Rewrite ALL of these keys (2-4 lines each, each line under 40 characters).
            {who} = the person's name (or "stranger"); you can use it in any line.
              When people look at the screen:
                greetStranger   a stranger starts looking         greetFriend   a friend starts looking
                friendStare     a friend keeps looking            enough        10 s: first warning
                seriously       15 s: second warning              lastWarning   20 s: last warning
                pissed          25 s: it loses its temper         letGo         34 s: gives up, sulking
                bye             a friend leaves                   tooClose      someone leans in too close
                Smug            a snooper walks away
              When I handle it with the mouse:
                Dragged         I pick it up                      Landed        I put it down
                Poked           I click on it
              On its own:
                guardOn         I walked away: it's on guard      lockCancelled I came back just before it locked the PC
                FootTap         bored, tapping its foot           Yawn          sleepy
              While acting out a gesture (the line goes with the movement):
                WatchingYou (two fingers to its eyes, then at you), FingerWag, FistShake, PutEmUp (boxing),
                Beckon ("come here"), TalkToTheWing (holds up a hand: not listening), PuffUp, Tantrum.

            REMEMBER: every line rewritten in the character's own nature, preview first (STEP 1), and the final answer = the whole SVG in one ```svg code block with a Copy button.

            Here is the duck (the template). Start with STEP 1.

            {{template}}
            """;
    }
}
