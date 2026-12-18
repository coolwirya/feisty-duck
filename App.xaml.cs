using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FeistyDuck.Duck;
using FeistyDuck.Identity;
using FeistyDuck.Platform;
using FeistyDuck.Tracking;

namespace FeistyDuck;

public partial class App : Application
{
    Mutex? _singleInstance;
    AppSettings _settings = new();
    AppConfig _config = new();
    FileSystemWatcher? _configWatcher;
    FaceStore? _store;
    FaceEngine? _engine;
    FaceWatcher? _watcher;
    TrayIcon? _tray;
    MainWindow? _window;
    RegistrationWindow? _registration;
    DispatcherTimer? _retryTimer;
    bool _exiting;

    public AppConfig Config => _config;

    /// <summary>The character the duck currently is.</summary>
    public CharacterArt CurrentCharacter => _window?.Rig.Art ?? CharacterArt.Duck;

    CharacterWindow? _characterWindow;

    /// <summary>"Make your own character" window.</summary>
    public void ShowCharacterWindow()
    {
        if (_characterWindow != null) { _characterWindow.Activate(); return; }
        _characterWindow = new CharacterWindow(this);
        _characterWindow.Closed += (_, _) => _characterWindow = null;
        _characterWindow.Show();
    }

    /// <summary>Switch character ("Duck" or an added character's name): saved in appsettings.json, applied now.</summary>
    public void UseCharacter(string name)
    {
        try { AppConfig.WriteValues(("Character", System.Text.Json.JsonSerializer.Serialize(name))); }
        catch (Exception ex) { Log.Error(ex, "Saving character choice"); }
        _config.Character = name;
        ApplyCharacter(name, announce: true);
    }

    void ApplyCharacter(string name, bool announce)
    {
        if (_window == null) return;
        if (string.Equals(_window.Rig.Art.Name, name, StringComparison.OrdinalIgnoreCase) && _window.Rig.Art.Source != null == (name != CharacterLibrary.BuiltInName))
            return;
        var art = CharacterLibrary.Load(name);
        _window.SetCharacter(art);
        if (announce)
            _window.SayNow(art == CharacterArt.Duck ? "I'm back, baby!" : $"Ta-da! I'm {art.Name} now.", 3);
    }

    /// <summary>A character pasted or dropped onto the duck: check it, keep it, switch to it.</summary>
    public void AddCharacterFromText(string? text)
    {
        if (_window == null) return;
        try
        {
            var art = CharacterLibrary.Add(text ?? "");
            UseCharacter(art.Name);
            if (art.Warnings.Count > 0) Log.Info($"Character '{art.Name}' loaded with fixes: " + string.Join(" ", art.Warnings));
        }
        catch (Exception ex) when (ex is System.IO.InvalidDataException or System.Xml.XmlException)
        {
            _window.SayNow(ex is System.Xml.XmlException ? "That drawing is broken. Ask the AI for the whole SVG again." : "That's not a character. That's a crime.", 4);
            Log.Info("Character rejected: " + ex.Message);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Adding character");
        }
    }

    /// <summary>Paste a character (the AI's whole reply is fine) from the clipboard.</summary>
    public void PasteCharacter()
    {
        string? text = null;
        try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch (Exception) { }
        if (text == null || SvgCharacter.ExtractSvg(text) == null)
        {
            _window?.SayNow("Nothing to paste. Copy the AI's answer first!", 3.5);
            return;
        }
        AddCharacterFromText(text);
    }

    /// <summary>Copy the current character (its whole SVG) to the clipboard, to send to someone.</summary>
    public void CopyCharacter()
    {
        try
        {
            var art = CurrentCharacter;
            Clipboard.SetText(CharacterLibrary.ExportForSharing(art));
            _window?.SayNow("Copied! Send me to a friend.", 3.5);
            Notify("Character copied", "Paste it into a chat or e-mail. Your friend copies it, then right-clicks their duck → Character → Paste character from clipboard.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Copying character");
            _window?.SayNow("Couldn't reach the clipboard. Try again?", 3.5);
        }
    }

    /// <summary>Save the current character's SVG where the user chose (a file is the safest thing to send).</summary>
    public void SaveCharacterTo(string path)
    {
        try
        {
            System.IO.File.WriteAllText(path, CharacterLibrary.ExportForSharing(CurrentCharacter), System.Text.Encoding.UTF8);
            _window?.SayNow("Saved! Send that file to a friend.", 3.5);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Saving character file");
            _window?.SayNow("Couldn't save it there.", 3.5);
        }
    }

    public void PreviewLockShow() => _window?.PreviewLockShow();

    /// <summary>A Windows notification from the tray icon.</summary>
    public void Notify(string title, string text) => _tray?.Notify(title, text);

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // After "Apply & restart" the old instance may still be closing: wait for it briefly.
        bool isFirst = false;
        for (int attempt = 0; attempt < 20 && !isFirst; attempt++)
        {
            _singleInstance?.Dispose();
            _singleInstance = new Mutex(true, @"Local\FeistyDuck.SingleInstance", out isFirst);
            if (!isFirst && Array.IndexOf(e.Args, "--restarted") >= 0) await Task.Delay(250);
            else break;
        }
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "UI");
            args.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Task");
            args.SetObserved();
        };

        var settings = _settings = AppSettings.Load();
        _config = AppConfig.Load();
        Log.Info($"Starting Feisty Duck {Assembly.GetExecutingAssembly().GetName().Version}, size {_config.Size}");

        _window = new MainWindow(settings, _config.Scale);
        _window.Show();

        _tray = new TrayIcon(this, _window, settings);
        _window.MenuRequested += () => _tray.ShowMenu();

        var brain = _window.Brain;
        brain.LockRequested += () =>
        {
            Log.Info("Owner away - lock countdown");
            _window.StartLockCountdown(
                cancelIf: () => NativeMethods.SecondsSinceInput() < 1.5 || brain.OwnerVisibleNow,
                onLock: () =>
                {
                    Log.Info("Locking Windows");
                    NativeMethods.LockWorkStation();
                },
                onCancel: () =>
                {
                    Log.Info("Lock cancelled - you're here");
                    brain.LockCancelled(_window.Now);
                });
        };
        long lastPhotoMs = long.MinValue / 2;
        brain.Acquired += () =>
        {
            // Not before someone is registered (otherwise the owner is the "snooper"),
            // and at most one photo per 30 s so a glancing-on-and-off person doesn't flood the folder.
            // Only real incidents: a stranger while on guard duty (never friends, never a friendly "Hi stranger").
            if (!_config.GatchaPhotos || !brain.OwnerRegistered || !brain.TargetSerious) return;
            if (Environment.TickCount64 - lastPhotoMs < 30_000) return;
            lastPhotoMs = Environment.TickCount64;
            _watcher?.RequestIncidentPhoto();
        };

        try
        {
            _store = new FaceStore();
            // Loading the face models takes a moment - do it off the UI thread while the duck is already up.
            _engine = await Task.Run(() => new FaceEngine(_store));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Face engine startup");
            _window.SetCameraStatus(false, "Face recognition failed to start");
            _window.SayNow("My brain hurts. (see log)", 4);
            return;
        }

        if (_settings.ScreenPitch is float pitch) _engine.ScreenPitch = pitch;
        if (_settings.ScreenIrisV is float irisV) GazeRule.IrisVRef = irisV;
        if (_settings.ScreenIrisH is float irisH) GazeRule.IrisHRef = irisH;
        if (_settings.ScreenEyeOpenness is float open) GazeRule.OpennessRef = open;
        brain.OwnerRegistered = _store.HasOwners;
        _store.Changed += () => Dispatcher.BeginInvoke(() => brain.OwnerRegistered = _store.HasOwners);

        _watcher = new FaceWatcher(_engine)
        {
            // Scanning far away costs CPU: only while the duck is actually guarding.
            FarScanWanted = () => brain.Guarding || brain.GuardWhileIAmHere,
        };
        _watcher.FacesDetected += snapshot => brain.Push(snapshot);
        _watcher.StatusChanged += (ok, message) => Dispatcher.BeginInvoke(() =>
        {
            _window.SetCameraStatus(ok, message);
            _tray.SetStatus(message);
        });
        _watcher.Lost += () => Dispatcher.BeginInvoke(async () =>
        {
            if (_watcher == null || _exiting) return;
            await _watcher.StopAsync();
            ScheduleCameraRetry(TimeSpan.FromSeconds(5));
        });
        _watcher.PhotoSaved += path => Dispatcher.BeginInvoke(() =>
        {
            _tray.SetStatus("Gatcha! " + Path.GetFileName(path));
            if (_config.ShowGatchaPopup) _window.ShowGatcha(path);
        });

        ApplyConfig(_config, restartCameraIfNeeded: false);
        _configWatcher = AppConfig.Watch(() => Dispatcher.BeginInvoke(() =>
        {
            var fresh = AppConfig.Load();
            Log.Info("appsettings.json changed - applying");
            ApplyConfig(fresh, restartCameraIfNeeded: true);
        }));

        StartCamera();

        // First run: nobody registered yet -> ask the owner to register so the duck leaves them alone.
        if (!_store.HasOwners)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                _window.SayNow("Who are YOU? Register first!", 3.5);
                ShowRegistration();
            };
            timer.Start();
        }
    }

    void ApplyConfig(AppConfig cfg, bool restartCameraIfNeeded)
    {
        var old = _config;
        _config = cfg;
        if (_window == null) return;

        _window.SetScale(cfg.Scale);
        var brain = _window.Brain;
        brain.AwaySeconds = cfg.AwaySeconds;
        brain.LockPc = cfg.LockPc;
        brain.LockAfterSeconds = cfg.LockAfterSeconds;
        brain.GuardWhileIAmHere = cfg.GuardWhileIAmHere;
        brain.HiStranger = cfg.HiStranger;
        brain.SecondsSinceInput = NativeMethods.SecondsSinceInput;
        ApplyCharacter(string.IsNullOrWhiteSpace(cfg.Character) ? CharacterLibrary.BuiltInName : cfg.Character, announce: old.Character != cfg.Character && _window.IsLoaded);

        if (_watcher != null)
        {
            bool distanceChanged = Math.Abs(_watcher.MaxDistanceMeters - cfg.MaxDistanceMeters) > 0.01
                                   || Math.Abs(_watcher.FieldOfViewDegrees - cfg.CameraFieldOfViewDegrees) > 0.01;
            _watcher.MaxDistanceMeters = cfg.MaxDistanceMeters;
            _watcher.FieldOfViewDegrees = cfg.CameraFieldOfViewDegrees;
            if (distanceChanged && restartCameraIfNeeded) _ = RestartCameraAsync(); // may need another resolution
        }
    }

    async Task RestartCameraAsync()
    {
        if (_watcher == null || _exiting) return;
        await _watcher.StopAsync();
        StartCamera();
    }

    GazeTesterWindow? _gazeTester;

    /// <summary>Live tester: label "looking" / "not looking" and record the face measurements (numbers only).</summary>
    public void ShowGazeTester()
    {
        if (_watcher == null)
        {
            MessageBox.Show("The camera isn't ready yet. Try again in a few seconds.", "Feisty Duck");
            return;
        }
        if (_gazeTester != null)
        {
            _gazeTester.Activate();
            return;
        }
        _gazeTester = new GazeTesterWindow(_watcher);
        _gazeTester.Closed += (_, _) => _gazeTester = null;
        _gazeTester.Show();
    }

    public void ShowRegistration()
    {
        if (_watcher == null || _store == null || _window == null)
        {
            MessageBox.Show("Face recognition isn't ready yet. Try again in a few seconds.", "Feisty Duck");
            return;
        }
        if (_registration != null)
        {
            _registration.Activate();
            return;
        }
        _registration = new RegistrationWindow(_watcher, _store, _window.Brain, _config.MaxDistanceMeters, ApplyCalibrationAndRestart);
        _registration.Closed += (_, _) =>
        {
            _registration = null;
            // The live preview churned through big frame buffers; hand that memory back to Windows.
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        };
        _registration.Show();
        _registration.Activate();
    }

    /// <summary>Registration measured how the owner's head is tilted while reading this screen.</summary>
    public void SetScreenPitch(float pitch)
    {
        pitch = Math.Clamp(pitch, 0.4f, 0.75f);
        if (_engine != null) _engine.ScreenPitch = pitch;
        _settings.ScreenPitch = pitch;
        _settings.Save();
        Log.Info($"Screen-looking head tilt measured: {pitch:F3}");
    }

    /// <summary>Registration measured where the owner's irises sit (up/down) while reading this screen.</summary>
    public void SetScreenEyes(float irisH, float irisV, float openness)
    {
        irisH = Math.Clamp(irisH, -0.3f, 0.3f);
        irisV = Math.Clamp(irisV, -0.3f, 0.3f);
        openness = Math.Clamp(openness, 0.08f, 0.5f);
        GazeRule.IrisHRef = irisH;
        GazeRule.IrisVRef = irisV;
        GazeRule.OpennessRef = openness;
        _settings.ScreenIrisH = irisH;
        _settings.ScreenIrisV = irisV;
        _settings.ScreenEyeOpenness = openness;
        _settings.Save();
        Log.Info($"Screen-looking eyes measured: iris left/right {irisH:F3}, up/down {irisV:F3}, openness {openness:F3}");
    }

    /// <summary>Camera check -> write the measured values into appsettings.json and restart the duck.</summary>
    void ApplyCalibrationAndRestart(CalibrationResult r)
    {
        try
        {
            _configWatcher?.Dispose(); // we're restarting anyway; don't react to our own write
            AppConfig.WriteValues(
                ("MaxDistanceMeters", r.RecommendedMeters.ToString(CultureInfo.InvariantCulture)),
                ("CameraFieldOfViewDegrees", r.FieldOfViewDegrees.ToString("F0", CultureInfo.InvariantCulture)));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Writing appsettings.json");
            MessageBox.Show("Couldn't update appsettings.json:\n" + ex.Message +
                            "\n\nYou can add the values by hand.", "Feisty Duck", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        RestartApp();
    }

    public async void RestartApp()
    {
        if (_exiting) return;
        await ShutdownServicesAsync();
        try
        {
            if (Environment.ProcessPath is string exe)
                Process.Start(new ProcessStartInfo(exe, "--restarted") { UseShellExecute = false });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Restart");
        }
        Shutdown();
    }

    async void StartCamera()
    {
        if (_watcher == null || _exiting) return;
        if (Environment.GetEnvironmentVariable("FEISTYDUCK_DIAG") == "nocamera") return; // troubleshooting switch
        bool ok = await _watcher.StartAsync();
        if (!ok) ScheduleCameraRetry(TimeSpan.FromSeconds(15));
    }

    void ScheduleCameraRetry(TimeSpan delay)
    {
        _retryTimer?.Stop();
        _retryTimer = new DispatcherTimer { Interval = delay };
        _retryTimer.Tick += (_, _) =>
        {
            _retryTimer?.Stop();
            StartCamera();
        };
        _retryTimer.Start();
    }

    async Task ShutdownServicesAsync()
    {
        _exiting = true;
        _retryTimer?.Stop();
        _configWatcher?.Dispose();
        _registration?.Close();
        _tray?.Dispose();
        if (_watcher != null) await Task.WhenAny(_watcher.StopAsync(), Task.Delay(2000));
        _engine?.Dispose();
        try { _singleInstance?.ReleaseMutex(); } catch { }
        _singleInstance?.Dispose();
        _singleInstance = null;
    }

    public async void ExitApp()
    {
        if (_exiting) return;
        await ShutdownServicesAsync();
        Shutdown();
    }
}
