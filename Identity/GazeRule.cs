using System;
using FeistyDuck.Vision;

namespace FeistyDuck.Identity;

/// <summary>What the gaze rule concluded for one face in one frame.</summary>
/// <param name="Facing">Strictly looking at the screen in this frame (the 1-second rule is applied on top).</param>
/// <param name="Roughly">Loosely towards the screen: keeps an already-caught person caught.</param>
/// <param name="Reason">Short human reason, e.g. "eyes away", "head turned".</param>
/// <param name="UsedEyes">true = iris model was used; false = head direction only (face too small / far).</param>
/// <param name="GazeH">Combined left/right direction (head + eyes). 0 = straight at the screen.</param>
/// <param name="GazeV">Combined up/down direction vs. your reading direction. + = lower.</param>
public readonly record struct GazeVerdict(bool Facing, bool Roughly, string Reason, bool UsedEyes, float GazeH, float GazeV);

/// <summary>
/// "Is this person looking at the screen?" - one place for the rule and its numbers.
///
/// Head direction comes from the 5 face points (nose vs. eyes / mouth). Where the face is close enough
/// (eyes ≥ <see cref="MinEyeWidthPx"/> wide) the iris model adds where the EYES point inside the head:
///   gaze left/right = head turn + KH × (iris left/right − your reading iris position)
///   gaze up/down    = head tilt (vs. your reading tilt) + KV × (iris up/down − your reading iris position)
/// Constants fitted on a labelled gaze-tester run (1,218 frames incl. "head turned, eyes on the screen"; see README).
/// Turning your head but keeping your eyes on the screen cancels out (still looking); keeping your head still
/// but looking away with your eyes no longer counts as looking. Closed / nearly closed eyes never count.
/// </summary>
public static class GazeRule
{
    // ---- head-only rule (far faces): tuned on real captures, see README
    public const float HeadYaw = 0.18f, HeadPitch = 0.08f;
    public const float StayYaw = 0.38f, StayPitch = 0.16f;
    public const float MaxRoll = 0.26f, StayRoll = 0.42f; // radians (~15° / ~24°)

    // ---- eyes rule (close faces)
    /// <summary>Eyes narrower than this (px, corner to corner) are too small for the iris model.</summary>
    public const float MinEyeWidthPx = 14;
    /// <summary>Head-turn units per iris left/right unit (fitted on "head turned, eyes on the screen" samples).</summary>
    public static float KH = 2.0f;
    /// <summary>Head-tilt units per iris up/down unit (fitted).</summary>
    public static float KV = 2.0f;
    /// <summary>Beyond this head turn / tilt the eyes can't bring the gaze back to the screen (iris model is skipped).</summary>
    public const float EyesCanCompensateYaw = 0.7f, EyesCanCompensatePitch = 0.3f;
    public static float GazeHLimit = 0.12f, GazeVLimit = 0.08f;
    public static float StayGazeH = 0.16f, StayGazeV = 0.11f;
    /// <summary>Your normal eyelid gap ÷ eye width while reading this screen (measured during registration).</summary>
    public static float OpennessRef = 0.28f;
    /// <summary>Eyes narrower than this share of your normal openness count as closed / looking far down.</summary>
    public static float MinOpennessShare = 0.55f;
    public static float MinOpenness => OpennessRef * MinOpennessShare;

    /// <summary>Iris left/right position while reading this screen (measured during registration).</summary>
    public static float IrisHRef = 0.025f;
    /// <summary>Iris up/down position while reading this screen (measured during registration).</summary>
    public static float IrisVRef = -0.025f;

    public static GazeVerdict Evaluate(DetectedFace f, EyeGaze? eyes, float screenPitch)
    {
        float yaw = f.Yaw, pitch = f.Pitch - screenPitch, roll = MathF.Abs(f.Roll);

        if (eyes == null || eyes.EyeWidthPx < MinEyeWidthPx)
        {
            bool facing = MathF.Abs(yaw) < HeadYaw && MathF.Abs(pitch) < HeadPitch && roll < MaxRoll;
            bool roughly = MathF.Abs(yaw) < StayYaw && MathF.Abs(pitch) < StayPitch && roll < StayRoll;
            string why = facing ? "facing"
                : roll >= MaxRoll ? "head tilted sideways"
                : MathF.Abs(yaw) >= HeadYaw ? "head turned"
                : pitch > 0 ? "head down" : "head up";
            return new GazeVerdict(facing, roughly, why, false, yaw, pitch);
        }

        float gh = yaw + KH * (eyes.IrisH - IrisHRef);
        float gv = pitch + KV * (eyes.IrisV - IrisVRef);
        bool open = eyes.Openness >= MinOpenness;
        bool eFacing = open && MathF.Abs(gh) < GazeHLimit && MathF.Abs(gv) < GazeVLimit && roll < MaxRoll;
        bool eRoughly = open && MathF.Abs(gh) < StayGazeH && MathF.Abs(gv) < StayGazeV && roll < StayRoll;
        string reason = eFacing ? "facing (eyes)"
            : !open ? "eyes closed / down"
            : roll >= MaxRoll ? "head tilted sideways"
            : MathF.Abs(gh) >= GazeHLimit ? (MathF.Abs(yaw) >= HeadYaw && MathF.Sign(gh) == MathF.Sign(yaw) ? "head turned" : "eyes to the side")
            : gv > 0 ? (pitch >= HeadPitch ? "head down" : "eyes down")
            : (pitch <= -HeadPitch ? "head up" : "eyes up");
        return new GazeVerdict(eFacing, eRoughly, reason, true, gh, gv);
    }
}
