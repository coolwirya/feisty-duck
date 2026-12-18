using System;
using System.IO;
using System.Text.Json;

namespace FeistyDuck.Platform;

/// <summary>
/// Things the app remembers by itself (where you dragged the duck, menu toggles): %AppData%\FeistyDuck\state.json.
/// Hand-editable options live in appsettings.json next to the exe (<see cref="AppConfig"/>).
/// </summary>
public sealed class AppSettings
{
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FeistyDuck");

    static string FilePath => Path.Combine(Folder, "state.json");

    /// <summary>Where the duck was dragged to (null = default bottom-right corner).</summary>
    public double? Left { get; set; }
    public double? Top { get; set; }

    /// <summary>Flip left/right if the duck points the wrong way with your webcam.</summary>
    public bool MirrorCamera { get; set; }

    public bool ShowDebug { get; set; }

    /// <summary>Head tilt of someone reading this screen, measured during face registration (null = default).</summary>
    public float? ScreenPitch { get; set; }

    /// <summary>Iris up/down position (iris model) while reading this screen, measured during face registration (null = default).</summary>
    public float? ScreenIrisV { get; set; }

    /// <summary>Iris left/right position (iris model) while reading this screen (null = default).</summary>
    public float? ScreenIrisH { get; set; }

    /// <summary>Eye openness while reading this screen, measured during face registration (null = default).</summary>
    public float? ScreenEyeOpenness { get; set; }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Loading settings");
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Saving settings");
        }
    }
}
