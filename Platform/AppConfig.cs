using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace FeistyDuck.Platform;

/// <summary>
/// User-editable configuration: <c>appsettings.json</c> next to FeistyDuck.exe.
/// Created with defaults on first run; changes are picked up live while the duck is running.
/// (Things the app remembers by itself, like where you dragged the duck, live in <see cref="AppSettings"/>.)
/// </summary>
public sealed class AppConfig
{
    /// <summary>"Duck" (built in) or the name of a character you added (right-click the duck -> Character).</summary>
    public string Character { get; set; } = "Duck";

    /// <summary>Small | Medium | Large</summary>
    public string Size { get; set; } = "Medium";

    /// <summary>Seconds without seeing you before the duck goes on guard duty.</summary>
    public int AwaySeconds { get; set; } = 30;

    /// <summary>Lock Windows when you walk away.</summary>
    public bool LockPc { get; set; } = false;

    /// <summary>Used when <see cref="LockPc"/> is true: seconds away before locking (min 10).</summary>
    public int LockAfterSeconds { get; set; } = 120;

    /// <summary>Save one photo per incident to the "gatcha" folder next to the exe.
    /// Off by default: photographing people may be restricted by law or workplace rules, so it's opt-in.</summary>
    public bool GatchaPhotos { get; set; } = false;

    /// <summary>Show a clickable polaroid above the duck when a photo is taken.</summary>
    public bool ShowGatchaPopup { get; set; } = true;

    /// <summary>false = only guard while you're away. true = also go after shoulder-surfers while you're here.</summary>
    public bool GuardWhileIAmHere { get; set; } = false;

    /// <summary>Greet people looking at your screen (registered friends by name, others as "stranger"), warn them
    /// more and more if they keep staring, get angry, then let it go.</summary>
    public bool HiStranger { get; set; } = true;

    /// <summary>Furthest distance (metres) at which someone looking at the screen counts.</summary>
    public double MaxDistanceMeters { get; set; } = 2;

    /// <summary>Webcam horizontal field of view; used to turn face size in pixels into metres.</summary>
    public double CameraFieldOfViewDegrees { get; set; } = 83;

    /// <summary>Average face width (m) - the ruler for distance estimates.</summary>
    public const double FaceWidthMeters = 0.16;

    /// <summary>Face width (px) a person at <paramref name="meters"/> has in an image <paramref name="imageWidth"/> px wide.</summary>
    public double FacePixelsAt(double meters, double imageWidth) =>
        imageWidth / (2 * Math.Tan(CameraFieldOfViewDegrees * Math.PI / 360)) * FaceWidthMeters / Math.Max(0.1, meters);

    [JsonIgnore]
    public double Scale => (Size ?? "").Trim().ToLowerInvariant() switch
    {
        "small" => 0.55,
        "large" => 1.1,
        _ => 0.8,
    };

    public static string ExeFolder { get; } =
        Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    public static string FilePath => Path.Combine(ExeFolder, "appsettings.json");

    static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                // The file may be mid-save by an editor: retry briefly.
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath), ReadOptions) ?? new AppConfig();
                        cfg.Normalize();
                        return cfg;
                    }
                    catch (IOException) when (attempt < 5)
                    {
                        Thread.Sleep(100);
                    }
                }
            }

            // First run: write the commented default file (shipped inside the exe).
            using (var s = typeof(AppConfig).Assembly.GetManifestResourceStream("FeistyDuck.appsettings.default.json"))
            using (var r = new StreamReader(s!))
                File.WriteAllText(FilePath, r.ReadToEnd());
            Log.Info("Created default " + FilePath);
            return new AppConfig();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Reading appsettings.json (using defaults)");
            return new AppConfig();
        }
    }

    void Normalize()
    {
        AwaySeconds = Math.Clamp(AwaySeconds, 3, 24 * 3600);
        LockAfterSeconds = Math.Clamp(LockAfterSeconds, 10, 24 * 3600); // never lock on a blink
        MaxDistanceMeters = Math.Clamp(MaxDistanceMeters, 1, 10);
        CameraFieldOfViewDegrees = Math.Clamp(CameraFieldOfViewDegrees, 40, 120);
    }

    /// <summary>
    /// Updates values in appsettings.json in place, keeping all comments and formatting.
    /// Values are raw JSON (e.g. "4.5", "true", "\"Large\""). Missing keys are added at the end.
    /// </summary>
    public static void WriteValues(params (string Key, string JsonValue)[] values)
    {
        string text = File.Exists(FilePath) ? File.ReadAllText(FilePath) : "{\n}\n";
        foreach (var (key, value) in values)
        {
            // Anchored to the start of a line, so a key mentioned inside a // comment is never touched.
            var pattern = new System.Text.RegularExpressions.Regex($"(?m)^(\\s*\"{key}\"\\s*:\\s*)([^,\\r\\n}}]+)");
            if (pattern.IsMatch(text))
            {
                text = pattern.Replace(text, m => m.Groups[1].Value + value, 1);
            }
            else
            {
                int end = text.LastIndexOf('}');
                string before = text[..end].TrimEnd();
                text = before + (before.EndsWith('{') ? "" : ",") + $"\n  \"{key}\": {value}\n" + text[end..];
            }
        }
        File.WriteAllText(FilePath, text);
        Log.Info("Updated appsettings.json: " + string.Join(", ", Array.ConvertAll(values, v => $"{v.Key}={v.JsonValue}")));
    }

    /// <summary>Calls <paramref name="onChange"/> (on a background thread) when appsettings.json is edited.</summary>
    public static FileSystemWatcher? Watch(Action onChange)
    {
        try
        {
            var w = new FileSystemWatcher(ExeFolder, "appsettings.json")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
            };
            Timer? debounce = null;
            void Fire(object? _, FileSystemEventArgs __)
            {
                debounce?.Dispose();
                debounce = new Timer(_ => onChange(), null, 300, Timeout.Infinite);
            }
            w.Changed += Fire;
            w.Created += Fire;
            w.Renamed += (s, e) => Fire(s, e);
            w.EnableRaisingEvents = true;
            return w;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Watching appsettings.json");
            return null;
        }
    }
}
