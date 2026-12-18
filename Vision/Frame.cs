namespace FeistyDuck.Vision;

/// <summary>A BGRA8 camera frame (B,G,R,A byte order).</summary>
public sealed record Frame(byte[] Data, int Width, int Height, int Stride);

public readonly record struct PointF2(float X, float Y);

/// <summary>A face in source-pixel coordinates. Landmarks: eye (image-left), eye (image-right), nose, mouth (image-left), mouth (image-right).</summary>
public sealed record DetectedFace(float X, float Y, float W, float H, float Score, PointF2[] Landmarks)
{
    public float CenterX => X + W / 2;
    public float CenterY => Y + H / 2;

    /// <summary>
    /// Head roll (radians): how far the head is tilted sideways (ear towards shoulder), from the line
    /// between the eyes. 0 = upright.
    /// </summary>
    public float Roll
    {
        get
        {
            var l = Landmarks;
            if (l.Length < 5) return 0;
            return System.MathF.Atan2(l[1].Y - l[0].Y, l[1].X - l[0].X);
        }
    }

    /// <summary>Rough head yaw from landmarks: 0 = looking straight at the camera, +/- = turned. Corrected for roll.</summary>
    public float Yaw => Upright(out float yaw, out _) ? yaw : 0;

    /// <summary>Rough head pitch: where the nose sits between the eyes and the mouth (~0.5 = level). Corrected for roll.</summary>
    public float Pitch => Upright(out _, out float pitch) ? pitch : 0.5f;

    /// <summary>
    /// Rotates the landmarks so the eye line is horizontal, then measures where the nose sits:
    /// left/right of the eye midpoint (yaw) and between the eyes and the mouth (pitch). Without this,
    /// a sideways-tilted head shifts the nose in image x/y and looks "turned" or "level" when it isn't.
    /// </summary>
    bool Upright(out float yaw, out float pitch)
    {
        yaw = 0; pitch = 0.5f;
        var l = Landmarks;
        if (l.Length < 5) return false;
        float mx = (l[0].X + l[1].X) / 2, my = (l[0].Y + l[1].Y) / 2;
        float dx = l[1].X - l[0].X, dy = l[1].Y - l[0].Y;
        float eyeDist = System.MathF.Sqrt(dx * dx + dy * dy);
        if (eyeDist < 1) return false;
        float c = dx / eyeDist, s = dy / eyeDist; // rotate by -roll: x' = x*c + y*s, y' = -x*s + y*c
        float U(PointF2 p) => (p.X - mx) * c + (p.Y - my) * s;
        float V(PointF2 p) => -(p.X - mx) * s + (p.Y - my) * c;
        yaw = U(l[2]) / eyeDist;
        float mouthV = (V(l[3]) + V(l[4])) / 2;
        pitch = V(l[2]) / System.MathF.Max(1, mouthV);
        return true;
    }
}
