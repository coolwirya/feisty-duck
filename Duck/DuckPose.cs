namespace FeistyDuck.Duck;

public enum Hand { Wing, Point, Vee, Fist, Open }

/// <summary>
/// Everything the duck's body can do in one frame. "Local" left/right: +X is the side of the pointing (right) wing;
/// the whole duck is mirrored to face whoever it is yelling at.
/// Arm angles: 0 = straight out sideways, -90 = straight up, +90 = hanging down.
/// </summary>
public struct DuckPose
{
    public double LookX, LookY;          // -1..1, where the eyes look
    public double HeadTilt, HeadX, HeadY;
    public double ArmRAngle, ArmRReach;  // reach < 1 = foreshortened (pointing at the viewer)
    public double ArmLAngle, ArmLReach;
    public Hand HandR, HandL;
    public double Lid;                   // 0 = eyes wide open, 1 = closed
    public double Anger;                 // brows + eyelid slant + anger vein
    public double Surprise;
    public double Mouth;                 // 0..1 beak open
    public double Rage;                  // head turns red + steam
    public double Puff;                  // chest puffed out
    public double Lean, BobY;
    public double FootL, FootR;          // lift in px (negative = dangling)
    public double Tail;
    public double Cap;                   // 0..1 security cap (guard duty)

    // Fast wiggles added on top after smoothing (shakes, wags, flaps)
    public double ArmRJitter, ArmLJitter, HeadJitter;
    public double Blink;

    public static DuckPose Rest() => new()
    {
        ArmRAngle = 75, ArmRReach = 1, HandR = Hand.Wing,
        ArmLAngle = 75, ArmLReach = 1, HandL = Hand.Wing,
        Lid = 0.12,
        Anger = 0.25,
    };

    public void LeftOnHip()
    {
        ArmLAngle = 34; ArmLReach = 0.6; HandL = Hand.Fist;
    }

    public void HandsOnHips()
    {
        LeftOnHip();
        ArmRAngle = 34; ArmRReach = 0.6; HandR = Hand.Fist;
    }
}

/// <summary>Where the current target is, from the duck's (local, mirrored) point of view.</summary>
public readonly record struct GestureContext(double LookX, double LookY, double PointAngle, double PointReach);
