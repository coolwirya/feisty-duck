using System;
using System.Linq;

namespace FeistyDuck.Duck;

/// <summary>
/// Decides which gesture to perform, and when.
///
/// While someone keeps staring at the screen, the duck climbs a "staring ladder":
///   0 s   greets them ("Hi Ahmed!" / "Hi stranger!")            - with Hi stranger on
///   <10 s suspicious (watching you, finger wag...)
///   10 s  "Okay, that's enough."
///   15 s  "Seriously. Eyes off."
///   20 s  "LAST warning!"
///   25 s  pissed: tantrum, steam, fist shaking
///   34 s  gives up: "Fine. Stare. See if I care." - and lets that person be for a few minutes
/// </summary>
public sealed class Director
{
    readonly Random _rng = new();
    Gesture? _last;
    string? _lastLine;
    double _next = 6;
    double _ladderFor = double.NaN; // TrackingSince of the incident the ladder belongs to
    int _rung;

    public Gesture? Current { get; private set; }

    /// <summary>The current character's own lines / switched-off gestures (empty for the duck).</summary>
    public CharacterPersonality Personality { get; set; } = new();
    public double StartedAt { get; private set; }

    public event Action<string>? Say;
    public event Action? Hop;

    /// <summary>Stare time (s) at which each warning plays, and when the duck finally lets it go.</summary>
    public static readonly double[] LadderSeconds = { 10, 15, 20, 25 };
    public const double LetGoAfterSeconds = 34;

    // ---- lines. {who} = the friend's name, or a nickname for a stranger.
    static readonly string[] FriendGreetings =
    {
        "Hi {who}!", "Oh look, it's {who}!", "{who}! My favourite snoop.", "Hey {who}, long time no see!",
        "Sup {who}.", "{who}! I didn't see you there. (I did.)", "Well well well... {who}.", "Ahoy, {who}!",
        "{who}! Did you bring snacks?",
    };
    static readonly string[] StrangerGreetings =
    {
        "Hi stranger!", "Well hello there, stranger.", "Hey you. Yes, YOU.", "Who are you and why are you HERE?",
        "New face! Hi!", "Hello, total stranger.", "Oh, a visitor! Hi!", "Do I know you? No? Hi anyway.",
        "Greetings, mysterious human.",
    };
    static readonly string[] StrangerNicknames = { "stranger", "pal", "buddy", "mystery person", "you" };
    static readonly string[][] LadderLines =
    {
        new[] { "Okay {who}, that's enough.", "Alright {who}, show's over.", "{who}, that's plenty of looking.", "Blink if you need help, {who}." },
        new[] { "Seriously, {who}. Eyes off.", "I'm not kidding, {who}.", "Still here, {who}? Really?", "This screen is NOT a TV, {who}." },
        new[] { "LAST warning, {who}!", "Don't make me come over there!", "I'm counting to three. ONE...", "{who}. I know wing-fu." },
        new[] { "THAT'S IT, {who}!!", "QUACK QUACK QUACK!!", "I'VE HAD IT WITH YOU, {who}!", "#@$%&! {who}!!" },
    };
    static readonly Gesture[] LadderGestures = { Gestures.FingerWag, Gestures.WatchingYou, Gestures.PuffUp, Gestures.Tantrum };
    static readonly string[] LadderKeys = { "enough", "seriously", "lastWarning", "pissed" };
    static readonly string[] LetGoLines =
    {
        "Fine. Stare. See if I care.", "Ugh. Whatever. I'm on break.", "You win, {who}. I'm too pretty to fight.",
        "Okay. Letting it go. Let it gooo~", "I'm not mad. I'm disappointed, {who}.", "Fine! I'm telling the boss.",
    };
    static readonly string[] FriendSuspiciousLines =
    {
        "I see you, {who}.", "{who}... what are you reading?", "Eyes on your OWN screen, {who}.", "Hmm. {who}.",
    };

    public void Play(Gesture g, double now, string? line = null, bool silent = false)
    {
        Current = g;
        StartedAt = now;
        _last = g;
        if (!silent)
        {
            string? text = line ?? PickLine(Personality.For(g.Key, g.Lines));
            if (text != null) Say?.Invoke(text);
        }
        if (g.Hop) Hop?.Invoke();
    }

    public void Stop(double now)
    {
        Current = null;
        _next = now + 2;
    }

    /// <summary>"Hi Ahmed!" / "Hi stranger!" (start of an incident, with Hi stranger on).</summary>
    public void Greet(Brain brain, double now)
    {
        var lines = brain.TargetIsFriend ? Personality.For("greetFriend", FriendGreetings) : Personality.For("greetStranger", StrangerGreetings);
        Play(Gestures.Hello, now, Fill(PickLine(lines)!, brain));
    }

    public void Update(double now, Brain brain)
    {
        if (Current != null && now - StartedAt >= Current.Duration)
        {
            Current = null;
            _next = now + (brain.Tracking ? Rand(2.0, 4.5) : Rand(12, 26));
        }

        if (brain.Tracking)
        {
            if (brain.TrackingSince != _ladderFor)
            {
                _ladderFor = brain.TrackingSince;
                _rung = 0;
            }
            double watched = now - brain.TrackingSince;

            // Enough is enough: give up and leave them alone for a while.
            if (watched >= LetGoAfterSeconds && (Current == null || Current == LadderGestures[^1] || now - StartedAt > 1.0))
            {
                Play(Gestures.LetItGo, now, Fill(PickLine(Personality.For("letGo", LetGoLines))!, brain));
                brain.LetGo(now);
                _next = now + 8;
                return;
            }

            // The next warning on the ladder interrupts whatever the duck is doing.
            if (_rung < LadderSeconds.Length && watched >= LadderSeconds[_rung])
            {
                var rungGesture = Personality.DisabledGestures.Contains(LadderGestures[_rung].Key) ? Gestures.WatchingYou : LadderGestures[_rung];
                Play(rungGesture, now, Fill(PickLine(Personality.For(LadderKeys[_rung], LadderLines[_rung]))!, brain));
                _rung++;
                return;
            }

            if (Current != null || now < _next) return;
            var pool = watched < 10 ? Gestures.Suspicious : watched < 25 ? Gestures.Annoyed : Gestures.Furious;
            var g = Pick(pool);
            // Friends get some personal treatment between the warnings.
            string? line = brain.TargetIsFriend && watched < 10 && _rng.NextDouble() < 0.6
                ? Fill(PickLine(Personality.For("friendStare", FriendSuspiciousLines))!, brain)
                : null;
            Play(g, now, line);
            return;
        }

        if (Current != null || now < _next) return;
        // Calm mode: never chatty while the boss is around.
        bool silent = brain.OwnerPresent || brain.Paused || _rng.NextDouble() < 0.6;
        Play(Pick(Gestures.Idle), now, silent: silent);
    }

    string Fill(string line, Brain brain)
    {
        string who = brain.TargetIsFriend && !string.IsNullOrWhiteSpace(brain.TargetName)
            ? brain.TargetName!
            : StrangerNicknames[_rng.Next(StrangerNicknames.Length)];
        string text = line.Replace("{who}", who);
        // "you, that's enough" reads oddly at the start of a sentence: capitalise.
        return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : text;
    }

    /// <summary>A line for a key (character's own, or the given defaults), with {who} filled in.</summary>
    public string Line(string key, string[] defaults, Brain brain) => Fill(PickLine(Personality.For(key, defaults))!, brain);

    Gesture Pick(Gesture[] pool)
    {
        var allowed = pool.Where(g => !Personality.DisabledGestures.Contains(g.Key)).ToArray();
        if (allowed.Length == 0) allowed = new[] { Gestures.WatchingYou };
        var options = allowed.Where(g => g != _last).ToArray();
        if (options.Length == 0) options = allowed;
        return options[_rng.Next(options.Length)];
    }

    string? PickLine(string[] lines)
    {
        if (lines.Length == 0) return null;
        var options = lines.Length > 1 ? lines.Where(l => l != _lastLine).ToArray() : lines;
        _lastLine = options[_rng.Next(options.Length)];
        return _lastLine;
    }

    double Rand(double a, double b) => a + _rng.NextDouble() * (b - a);
}
