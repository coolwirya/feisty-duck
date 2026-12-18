using System;

namespace FeistyDuck.Duck;

/// <summary>A pose for previews (character window, README images): the same base pose + gesture as the live duck.</summary>
public static class PosePreview
{
    public static DuckPose Make(Gesture? g, double t, bool tracking, double lx, double ly, double time = 0.3)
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
            p.Anger = 0.15; p.Lid = 0.1; p.Tail = Math.Sin(time * 2) * 6;
        }
        g?.Apply(ref p, t, new GestureContext(lx, ly, pointAngle, pointReach));
        return p;
    }
}
