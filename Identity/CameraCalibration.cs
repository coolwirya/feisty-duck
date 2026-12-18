using System;
using System.Collections.Generic;
using System.Linq;
using FeistyDuck.Platform;

namespace FeistyDuck.Identity;

/// <summary>What the camera check found, and what it recommends for appsettings.json.</summary>
public sealed record CalibrationResult(
    string CameraName,
    int MaxWidth,
    int MaxHeight,
    double FieldOfViewDegrees,
    double ReliableMeters,
    double RecommendedMeters);

/// <summary>
/// Works out the camera's field of view and how far it can reliably see, using the owner's own face
/// as a ruler: an adult face is ~16 cm wide and people sit ~60 cm from a laptop screen.
/// A face needs ~40 px (measured) for the duck to judge it reliably, at the camera's best resolution.
/// </summary>
public static class CameraCalibration
{
    /// <summary>The recommended watch distance (metres) on any camera that can see at least this far.</summary>
    public const double StandardMeters = 2;

    public const double SittingDistanceMeters = 0.6;

    public static CalibrationResult Compute(string cameraName, int maxWidth, int maxHeight, int frameWidth, IReadOnlyList<float> faceWidths)
    {
        var sorted = faceWidths.OrderBy(w => w).ToList();
        double median = sorted[sorted.Count / 2];

        // Same scene at the camera's full resolution (we capture in its native aspect, so the view is the same).
        double faceAtNative = median * maxWidth / Math.Max(1, frameWidth);

        // pinhole camera: facePx = f * faceWidth / distance
        double focal = faceAtNative * SittingDistanceMeters / AppConfig.FaceWidthMeters;
        double fov = Math.Clamp(2 * Math.Atan(maxWidth / 2.0 / focal) * 180 / Math.PI, 40, 120);

        double reliable = Math.Min(10, focal * AppConfig.FaceWidthMeters / FaceEngine.ReliableFacePx);
        // Leave ~20% headroom for dim rooms, glasses, people at an angle - and never recommend more than
        // StandardMeters: beyond ~2 m the eyes are only a few pixels, so "is looking" can't be judged well.
        double recommended = Math.Clamp(Math.Floor(reliable * 0.8 * 2) / 2, 1, StandardMeters);

        return new CalibrationResult(cameraName, maxWidth, maxHeight, Math.Round(fov), Math.Round(reliable, 1), recommended);
    }
}
