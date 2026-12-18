using System;

namespace FeistyDuck.Duck;

/// <summary>A short acted-out performance. Apply() edits the pose targets for time t (seconds since start).</summary>
public abstract class Gesture
{
    public abstract string Name { get; }
    /// <summary>Short id used by character files ("FistShake", "WatchingYou"...).</summary>
    public string Key => GetType().Name.EndsWith("Gesture") ? GetType().Name[..^7] : GetType().Name;
    public abstract double Duration { get; }
    public virtual string[] Lines => Array.Empty<string>();
    public virtual bool Hop => false;
    public virtual bool KicksUpDust => false;
    public abstract void Apply(ref DuckPose p, double t, in GestureContext c);

    protected static double Pulse(double t, double hz) => Math.Abs(Math.Sin(t * Math.PI * hz));
    protected static double Max0(double v) => Math.Max(0, v);
}

public static class Gestures
{
    public static readonly Gesture WatchingYou = new WatchingYouGesture();
    public static readonly Gesture FingerWag = new FingerWagGesture();
    public static readonly Gesture FistShake = new FistShakeGesture();
    public static readonly Gesture PutEmUp = new PutEmUpGesture();
    public static readonly Gesture Beckon = new BeckonGesture();
    public static readonly Gesture TalkToTheWing = new TalkToTheWingGesture();
    public static readonly Gesture PuffUp = new PuffUpGesture();
    public static readonly Gesture Tantrum = new TantrumGesture();
    public static readonly Gesture Smug = new SmugGesture();
    public static readonly Gesture Dragged = new DraggedGesture();
    public static readonly Gesture Landed = new LandedGesture();
    public static readonly Gesture Poked = new PokedGesture();
    public static readonly Gesture BossWave = new BossWaveGesture();
    public static readonly Gesture FootTap = new FootTapGesture();
    public static readonly Gesture Yawn = new YawnGesture();
    public static readonly Gesture Preen = new PreenGesture();
    public static readonly Gesture Hello = new HelloGesture();
    public static readonly Gesture LetItGo = new LetItGoGesture();
    public static readonly Gesture LockUp = new LockUpGesture();
    public static readonly Gesture Goodbye = new GoodbyeGesture();
    public static readonly Gesture FallAsleep = new FallAsleepGesture();

    /// <summary>Escalation: the longer a stranger keeps looking, the feistier it gets.</summary>
    public static readonly Gesture[] Suspicious = { WatchingYou, FingerWag, PuffUp, Beckon };
    public static readonly Gesture[] Annoyed = { FistShake, PutEmUp, TalkToTheWing, FingerWag, WatchingYou, Beckon };
    public static readonly Gesture[] Furious = { Tantrum, FistShake, PutEmUp, TalkToTheWing, Tantrum, FistShake, WatchingYou };
    public static readonly Gesture[] Idle = { FootTap, Yawn, Preen };

    /// <summary>Shown in the tray "Make it do..." menu.</summary>
    public static readonly Gesture[] Showcase =
        { Hello, WatchingYou, FingerWag, FistShake, PutEmUp, Beckon, TalkToTheWing, PuffUp, Tantrum, LetItGo, LockUp, Goodbye, FallAsleep, Smug, BossWave, Yawn, Preen };
}

sealed class WatchingYouGesture : Gesture
{
    public override string Name => "I'm watching you";
    public override double Duration => 3.4;
    public override string[] Lines => new[] { "I'm watching you.", "I see you...", "Eyes. On. You." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        // two fingers to my eyes -> at you -> my eyes -> point at you
        bool atEyes = t < 1.0 || (t >= 1.95 && t < 2.5);
        p.Anger = 1;
        p.LeftOnHip();
        if (atEyes)
        {
            p.ArmRAngle = -122;
            p.ArmRReach = 0.62 + 0.04 * Math.Sin(t * 22);
            p.HandR = Hand.Vee;
            p.Lid = 0.5;
            p.Lean = -4;
            p.LookX = c.LookX * 0.5;
        }
        else
        {
            p.ArmRAngle = c.PointAngle;
            p.ArmRReach = Math.Max(0.85, c.PointReach);
            p.HandR = t < 1.95 ? Hand.Vee : Hand.Point;
            p.Lid = 0.55;
            p.Lean = 6;
            p.HeadTilt += Math.Sin(t * 7) * 3;
        }
    }
}

sealed class FingerWagGesture : Gesture
{
    public override string Name => "Finger wag";
    public override double Duration => 2.4;
    public override string[] Lines => new[] { "Nuh-uh.", "Don't even think about it.", "Tsk tsk tsk." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = -100;
        p.ArmRReach = 0.85;
        p.HandR = Hand.Point;
        p.ArmRJitter = Math.Sin(t * 14) * 18;
        p.HeadJitter = Math.Sin(t * 7 + 1) * 5;
        p.LeftOnHip();
        p.Lid = 0.45;
        p.Anger = 0.75;
        p.Mouth = t < 0.8 ? Pulse(t, 4) * 0.6 : 0;
    }
}

sealed class FistShakeGesture : Gesture
{
    public override string Name => "Fist shake";
    public override double Duration => 2.6;
    public override string[] Lines => new[] { "#@$%&!", "WHY I OUGHTA...", "Grrr-QUACK!", "You wanna go?!" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = Math.Min(c.PointAngle - 40, -45);
        p.ArmRReach = 0.9;
        p.HandR = Hand.Fist;
        p.ArmRJitter = Math.Sin(t * 40) * 11;
        p.LeftOnHip();
        p.Rage = 1;
        p.Anger = 1;
        p.HeadJitter = Math.Sin(t * 33) * 2.5;
        p.Mouth = Pulse(t, 3) * 0.8;
        p.Lid = 0.3;
        p.Lean = 5;
    }
}

sealed class PutEmUpGesture : Gesture
{
    public override string Name => "Put 'em up";
    public override double Duration => 3.2;
    public override string[] Lines => new[] { "Put 'em up!", "Come at me!", "I know wing-fu." };
    public override bool Hop => true;

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = -40; p.ArmRReach = 0.6; p.HandR = Hand.Fist;
        p.ArmLAngle = -40; p.ArmLReach = 0.6; p.HandL = Hand.Fist;
        if (t > 0.5 && t % 0.6 < 0.18)
        {
            p.ArmRAngle = c.PointAngle; // jab!
            p.ArmRReach = 1.05;
        }
        p.BobY = -Math.Abs(Math.Sin(t * 9)) * 7;
        p.Lean = Math.Sin(t * 4.5) * 6;
        p.Anger = 1;
        p.Lid = 0.3;
    }
}

sealed class BeckonGesture : Gesture
{
    public override string Name => "Come here";
    public override double Duration => 2.6;
    public override string[] Lines => new[] { "C'mere.", "Come closer... I dare you.", "Step up, pal." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = c.PointAngle * 0.5 + 10;
        p.ArmRReach = 0.9;
        p.HandR = ((int)(t / 0.22)) % 2 == 0 ? Hand.Open : Hand.Fist; // curling fingers
        p.LeftOnHip();
        p.Lid = 0.45;
        p.HeadTilt += 8;
        p.Anger = 0.8;
    }
}

sealed class TalkToTheWingGesture : Gesture
{
    public override string Name => "Talk to the wing";
    public override double Duration => 2.8;
    public override string[] Lines => new[] { "Talk to the wing.", "Not listening~", "La la la la." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = c.PointAngle - 15;
        p.ArmRReach = 0.72;
        p.HandR = Hand.Open;
        p.LookX = -0.9;   // looks away, chin up
        p.LookY = -0.5;
        p.HeadTilt = -12;
        p.Lid = 0.85;
        p.Anger = 0.45;
        p.LeftOnHip();
    }
}

sealed class PuffUpGesture : Gesture
{
    public override string Name => "Puff up";
    public override double Duration => 2.4;
    public override string[] Lines => new[] { "You lookin' at me?", "Wanna go, pal?", "Say that to my beak." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.HandsOnHips();
        p.Puff = 1;
        p.Lean = -5;
        p.HeadTilt = 6 + c.LookX * 4;
        p.Lid = 0.5;
        p.Anger = 0.9;
    }
}

sealed class TantrumGesture : Gesture
{
    public override string Name => "Tantrum";
    public override double Duration => 3.2;
    public override string[] Lines => new[] { "QUACK QUACK QUACK!", "THAT'S IT!!", "I'VE HAD IT!" };
    public override bool KicksUpDust => true;

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.FootL = Max0(Math.Sin(t * 13)) * 12;
        p.FootR = Max0(-Math.Sin(t * 13)) * 12;
        p.ArmRAngle = -25; p.ArmRReach = 1; p.HandR = Hand.Wing;
        p.ArmLAngle = -25; p.ArmLReach = 1; p.HandL = Hand.Wing;
        p.ArmRJitter = Math.Sin(t * 24) * 40;
        p.ArmLJitter = Math.Sin(t * 24 + 0.7) * 40;
        p.BobY = -Math.Abs(Math.Sin(t * 13)) * 6;
        p.Rage = 1;
        p.Anger = 1;
        p.Mouth = 0.4 + 0.6 * Pulse(t, 5);
        p.HeadJitter = Math.Sin(t * 29) * 4;
        p.Lid = 0.25;
    }
}

sealed class SmugGesture : Gesture
{
    public override string Name => "Keep walking";
    public override double Duration => 2.4;
    public override string[] Lines => new[] { "Yeah, keep walking!", "And STAY out!", "Hmph. Coward." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.HandsOnHips();
        p.Puff = 0.6;
        p.LookX = -0.6;
        p.LookY = -0.3;
        p.Lid = 0.8;
        p.HeadTilt = -10;
        p.Anger = 0.5;
    }
}

sealed class DraggedGesture : Gesture
{
    public override string Name => "Put me down";
    public override double Duration => 9999; // until dropped
    public override string[] Lines => new[] { "HEY! PUT ME DOWN!", "Unhand me!", "I'm calling my lawyer!", "Not the feathers!" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.Surprise = 1;
        p.Anger = 0.6;
        p.Lid = 0;
        p.Mouth = 0.5 + 0.5 * Pulse(t, 4);
        p.ArmRAngle = -60; p.ArmRReach = 1; p.HandR = Hand.Open;
        p.ArmLAngle = -60; p.ArmLReach = 1; p.HandL = Hand.Open;
        p.ArmRJitter = Math.Sin(t * 20) * 35;
        p.ArmLJitter = Math.Sin(t * 20 + 1.3) * 35;
        p.FootL = -8 + Math.Sin(t * 9) * 5;  // legs dangling + kicking
        p.FootR = -8 + Math.Sin(t * 9 + 1.5) * 5;
        p.LookY = 0.8;
        p.LookX = Math.Sin(t * 3) * 0.6;
    }
}

sealed class LandedGesture : Gesture
{
    public override string Name => "Landed";
    public override double Duration => 1.8;
    public override string[] Lines => new[] { "Rude.", "Watch the feathers!", "I'll allow it. Once." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.Puff = 0.5;
        p.ArmRAngle = -20; p.ArmRReach = 0.9; p.HandR = Hand.Wing;
        p.ArmRJitter = Math.Sin(t * 16) * 20; // brushing itself off
        p.LeftOnHip();
        p.Lid = 0.6;
        p.Anger = 0.7;
        p.HeadTilt = -8;
        p.LookX = -0.5;
    }
}

sealed class PokedGesture : Gesture
{
    public override string Name => "Poked";
    public override double Duration => 1.8;
    public override string[] Lines => new[] { "No poking!", "Do I look like a button?", "Hands off the duck." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.Surprise = t < 0.3 ? 1 : 0;
        p.Anger = t < 0.3 ? 0.3 : 0.95;
        p.FingerWagFrom(t);
    }
}

sealed class BossWaveGesture : Gesture
{
    public override string Name => "Hi boss (quiet wave)";
    public override double Duration => 1.6;

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = -75;
        p.ArmRReach = 0.8;
        p.HandR = Hand.Open;
        p.ArmRJitter = Math.Sin(t * 12) * 14;
        p.Anger = 0;
        p.Lid = 0.05;
        p.HeadTilt = 6;
        p.LookX = c.LookX;
        p.LookY = c.LookY;
    }
}

sealed class FootTapGesture : Gesture
{
    public override string Name => "Foot tap";
    public override double Duration => 3.0;
    public override string[] Lines => new[] { "Bored...", "*tap tap tap*" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.HandsOnHips();
        p.FootR = Max0(Math.Sin(t * 9)) * 5;
        p.LookY = -0.6;
        p.LookX = 0.3;
        p.Lid = 0.35;
        p.Anger = 0.35;
    }
}

sealed class YawnGesture : Gesture
{
    public override string Name => "Yawn";
    public override double Duration => 2.6;
    public override string[] Lines => new[] { "*yaaawn*" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        double m = Math.Sin(Math.PI * Math.Clamp((t - 0.3) / 1.8, 0, 1));
        p.Mouth = m;
        p.Lid = 0.3 + 0.55 * m;
        if (t > 0.4 && t < 2.0)
        {
            p.ArmRAngle = -95; p.ArmRReach = 0.75; p.HandR = Hand.Wing;
            p.ArmLAngle = -95; p.ArmLReach = 0.75; p.HandL = Hand.Wing;
        }
        p.HeadTilt = -6 * m;
        p.Anger = 0;
    }
}

sealed class PreenGesture : Gesture
{
    public override string Name => "Preen";
    public override double Duration => 2.4;

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmLAngle = 0; p.ArmLReach = 0.85; p.HandL = Hand.Wing;
        p.HeadTilt = -16;
        p.HeadX = -6;
        p.LookX = -1;
        p.LookY = 0.5;
        p.Mouth = Math.Sin(t * 14) > 0.5 ? 0.35 : 0;
        p.Anger = 0;
        p.Lid = 0.2;
    }
}

static class PoseExtensions
{
    public static void FingerWagFrom(this ref DuckPose p, double t)
    {
        p.ArmRAngle = -100;
        p.ArmRReach = 0.85;
        p.HandR = Hand.Point;
        p.ArmRJitter = Math.Sin(t * 14) * 18;
        p.HeadJitter = Math.Sin(t * 7 + 1) * 5;
        p.LeftOnHip();
        p.Lid = 0.45;
    }
}

/// <summary>"Hi stranger" / "Hi Ahmed!": a big, cheerful two-wing wave with a hop.</summary>
sealed class HelloGesture : Gesture
{
    public override string Name => "Hi there!";
    public override double Duration => 2.0;
    public override bool Hop => true;
    public override string[] Lines => new[] { "Hi stranger!", "Well hello there!", "Oh hi!" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.ArmRAngle = -38;
        p.ArmRReach = 1.0;
        p.HandR = Hand.Open;
        p.ArmRJitter = Math.Sin(t * 13) * 18;
        p.ArmLAngle = t < 1.0 ? -38 : 20;
        p.ArmLReach = 1.0;
        p.HandL = Hand.Open;
        p.ArmLJitter = t < 1.0 ? Math.Sin(t * 13 + 1) * 14 : 0;
        p.Anger = 0;
        p.Surprise = 0.35;
        p.Mouth = 0.35 + 0.35 * Pulse(t, 2.5);
        p.HeadTilt = 8 * Math.Sin(t * 4);
        p.Lid = 0;
        p.LookX = c.LookX;
        p.LookY = c.LookY;
    }
}

/// <summary>The duck gives up on a long stare: big sigh, turns away, hands on hips, calms down.</summary>
sealed class LetItGoGesture : Gesture
{
    public override string Name => "Let it go (gives up)";
    public override double Duration => 3.2;
    public override string[] Lines => new[] { "Fine. Stare. See if I care.", "Ugh. Whatever. I'm on break." };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.HandsOnHips();
        double sigh = t < 1.2 ? Math.Sin(t / 1.2 * Math.PI) : 0;
        p.Puff = 0.8 * sigh;
        p.Rage = 0;
        p.Anger = Math.Max(0, 0.6 - t * 0.25);
        p.LookX = -0.75 * Math.Sign(c.LookX == 0 ? 1 : c.LookX);
        p.LookY = -0.4;
        p.Lid = 0.55 + 0.25 * sigh;
        p.HeadTilt = -14;
        p.Mouth = t > 1.2 && t < 2.2 ? 0.25 : 0;
    }
}

/// <summary>Before locking the PC: looks for the boss, counts down 3-2-1 on its fingers, waves "night night".</summary>
sealed class LockUpGesture : Gesture
{
    public override string Name => "Locking up (countdown)";
    public override double Duration => 6.0;
    public override string[] Lines => new[] { "Boss? ...Hello?" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.Anger = 0.1;
        if (t < 1.6)
        {
            // Hand over the eyes, looking left and right for the boss
            p.LookX = Math.Sin(t * 4.2) * 0.9;
            p.LookY = -0.2;
            p.HeadTilt = Math.Sin(t * 4.2) * 8;
            p.ArmRAngle = -118;
            p.ArmRReach = 0.62;
            p.HandR = Hand.Open;
            p.LeftOnHip();
            p.Surprise = 0.2;
        }
        else if (t < 4.6)
        {
            // Counting down on its fingers: 3 (open hand), 2 (two fingers), 1 (one finger)
            double k = t - 1.6;
            p.LookX = 0;
            p.LookY = -0.1;
            p.ArmRAngle = -62 + Math.Sin(k * Math.PI * 2) * 3;
            p.ArmRReach = 0.92;
            p.HandR = k < 1 ? Hand.Open : k < 2 ? Hand.Vee : Hand.Point;
            p.LeftOnHip();
            p.Lid = 0.15;
            p.Mouth = 0.25 * Pulse(k, 1);
        }
        else
        {
            // "Night night": sleepy wave
            p.ArmRAngle = -75;
            p.ArmRReach = 0.8;
            p.HandR = Hand.Open;
            p.ArmRJitter = Math.Sin(t * 11) * 14;
            p.Lid = 0.55;
            p.HeadTilt = 10;
            p.LookX = 0;
        }
    }
}

/// <summary>Lock show: a big two-wing goodbye, then blows a kiss.</summary>
sealed class GoodbyeGesture : Gesture
{
    public override string Name => "Goodbye (lock show)";
    public override double Duration => 5.6;
    public override bool Hop => true;
    public override string[] Lines => new[] { "Bye bye, PC!" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.Anger = 0;
        p.Lid = 0.05;
        p.LookX = 0;
        p.LookY = -0.1;
        if (t < 3.6)
        {
            p.ArmRAngle = -40; p.ArmRReach = 1; p.HandR = Hand.Open; p.ArmRJitter = Math.Sin(t * 12) * 20;
            p.ArmLAngle = -40; p.ArmLReach = 1; p.HandL = Hand.Open; p.ArmLJitter = Math.Sin(t * 12 + 1.2) * 20;
            p.Mouth = 0.3 + 0.3 * Pulse(t, 2);
            p.HeadTilt = Math.Sin(t * 5) * 7;
            p.Surprise = 0.3;
        }
        else
        {
            // blow a kiss: hand to the beak, then out
            double k = t - 3.6;
            p.ArmRAngle = k < 0.8 ? -125 : -55;
            p.ArmRReach = k < 0.8 ? 0.5 : 1;
            p.HandR = Hand.Open;
            p.LeftOnHip();
            p.Lid = 0.4;
            p.HeadTilt = 10;
        }
    }
}

/// <summary>Lock show: big yawn and stretch, eyes droop, nods off.</summary>
sealed class FallAsleepGesture : Gesture
{
    public override string Name => "Falling asleep (lock show)";
    public override double Duration => 5.6;
    public override string[] Lines => new[] { "*yaaawn*" };

    public override void Apply(ref DuckPose p, double t, in GestureContext c)
    {
        p.Anger = 0;
        p.LookX = 0;
        if (t < 1.8)
        {
            // yawn + stretch
            double y = Math.Sin(Math.Min(1, t / 1.6) * Math.PI);
            p.Mouth = y;
            p.Lid = 0.35 + 0.4 * y;
            p.ArmRAngle = 75 - 165 * y; p.ArmRReach = 1;
            p.ArmLAngle = 75 - 165 * y; p.ArmLReach = 1;
            p.HeadTilt = -6 * y;
            p.LookY = -0.4 * y;
        }
        else
        {
            // nodding off: eyes close, head droops, slow breathing
            double k = Math.Min(1, (t - 1.8) / 1.5);
            p.Lid = 0.75 + 0.25 * k;
            p.HeadTilt = 16 * k;
            p.HeadY = 7 * k;
            p.BobY = Math.Sin(t * 2.2) * 2.5;
            p.Puff = 0.25 + 0.25 * Math.Sin(t * 2.2);
            p.LookY = 0.5;
            p.Mouth = 0.08;
        }
    }
}
