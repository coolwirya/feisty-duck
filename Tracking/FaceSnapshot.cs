using System;
using System.Collections.Generic;
using FeistyDuck.Identity;

namespace FeistyDuck.Tracking;

/// <summary>A face normalized to the camera frame: X/Y = center (0..1), W = width (0..1, bigger = closer).</summary>
/// <param name="Watching">Head turned towards the screen.</param>
/// <param name="TrackId">Same person (while continuously in view) = same id.</param>
public readonly record struct FaceBox(double X, double Y, double W, FaceIdentity Identity, string? Name, bool Watching, int TrackId = 0);

public sealed record FaceSnapshot(IReadOnlyList<FaceBox> Faces, DateTime TimeUtc)
{
    public static FaceSnapshot From(FrameAnalysis a)
    {
        var list = new List<FaceBox>(a.Faces.Count);
        foreach (var t in a.Faces)
        {
            var f = t.Face;
            list.Add(new FaceBox(f.CenterX / a.FrameWidth, f.CenterY / a.FrameHeight, f.W / a.FrameWidth, t.Identity, t.Name, t.Watching, t.TrackId));
        }
        return new FaceSnapshot(list, DateTime.UtcNow);
    }
}
