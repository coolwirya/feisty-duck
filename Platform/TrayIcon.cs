using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using FeistyDuck.Duck;

namespace FeistyDuck.Platform;

/// <summary>Notification-area icon + menu (also shown when you right-click the duck).</summary>
sealed class TrayIcon : IDisposable
{
    readonly NotifyIcon _icon;
    readonly ContextMenuStrip _menu;

    public TrayIcon(App app, MainWindow window, AppSettings settings)
    {
        _menu = new ContextMenuStrip();

        var title = new ToolStripMenuItem("Feisty Duck") { Enabled = false };
        title.Font = new Font(title.Font, System.Drawing.FontStyle.Bold);

        var register = new ToolStripMenuItem("Face registration...", null, (_, _) => app.ShowRegistration());
        register.Font = new Font(register.Font, System.Drawing.FontStyle.Bold);

        var tester = new ToolStripMenuItem("Gaze tester...", null, (_, _) => app.ShowGazeTester());

        var perform = new ToolStripMenuItem("Make it do...");
        foreach (var g in Gestures.Showcase)
        {
            var gesture = g;
            perform.DropDownItems.Add(gesture.Name, null, (_, _) => window.Perform(gesture));
        }

        var mirror = new ToolStripMenuItem("Flip left/right pointing") { CheckOnClick = true, Checked = settings.MirrorCamera };
        mirror.CheckedChanged += (_, _) => window.SetMirror(mirror.Checked);

        var reset = new ToolStripMenuItem("Move back to corner", null, (_, _) => window.ResetPosition());

        var hide = new ToolStripMenuItem("Hide duck") { CheckOnClick = true };
        hide.CheckedChanged += (_, _) =>
        {
            if (hide.Checked) window.Hide();
            else window.Show();
        };

        var debug = new ToolStripMenuItem("Show tracking info") { CheckOnClick = true, Checked = settings.ShowDebug };
        debug.CheckedChanged += (_, _) => window.SetDebug(debug.Checked);

        var startup = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        try { startup.Checked = StartupRegistration.IsEnabled(); } catch { }
        startup.CheckedChanged += (_, _) =>
        {
            try { StartupRegistration.Set(startup.Checked); }
            catch (Exception ex) { Log.Error(ex, "Startup registration"); }
        };

        var gatcha = new ToolStripMenuItem("Open gatcha photos", null, (_, _) => Open(Gatcha.Folder));
        var editSettings = new ToolStripMenuItem("Edit settings (appsettings.json)", null, (_, _) =>
        {
            if (!System.IO.File.Exists(AppConfig.FilePath)) AppConfig.Load(); // recreates the commented default
            Open("notepad.exe", AppConfig.FilePath);
        });

        var features = BuildFeaturesMenu(app);
        var character = BuildCharacterMenu(app);

        var exit = new ToolStripMenuItem("Exit", null, (_, _) => app.ExitApp());

        _menu.Items.AddRange(new ToolStripItem[]
        {
            title, new ToolStripSeparator(),
            register, character, features, tester, perform, gatcha, editSettings, new ToolStripSeparator(),
            mirror, reset, hide, debug, startup, new ToolStripSeparator(),
            exit,
        });

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Feisty Duck",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => app.ShowRegistration();
    }

    /// <summary>
    /// Features: the same switches as appsettings.json, as ticks. Each click writes the value into appsettings.json
    /// (keeping its comments), and the running duck picks it up within a second. The ticks are refreshed from the
    /// current settings every time the menu opens, so hand edits in Notepad show up too.
    /// </summary>
    static ToolStripMenuItem BuildFeaturesMenu(App app)
    {
        var menu = new ToolStripMenuItem("Features");
        menu.Font = new Font(menu.Font, System.Drawing.FontStyle.Bold);

        // confirmOn: asked before the feature is switched ON (never when switching it off). False = leave it off.
        ToolStripMenuItem Toggle(string text, string key, Func<AppConfig, bool> get, Func<bool>? confirmOn = null)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += (_, _) =>
            {
                bool on = get(app.Config);
                if (!on && confirmOn != null && !confirmOn()) return;
                Write((key, on ? "false" : "true"));
            };
            menu.DropDownOpening += (_, _) => item.Checked = get(app.Config);
            return item;
        }

        ToolStripMenuItem Choice<T>(string text, string key, (string Label, T Value, string Json)[] options, Func<AppConfig, T> get)
        {
            var sub = new ToolStripMenuItem(text);
            foreach (var o in options)
            {
                var item = new ToolStripMenuItem(o.Label);
                item.Click += (_, _) => Write((key, o.Json));
                sub.DropDownOpening += (_, _) => item.Checked = Equals(get(app.Config), o.Value);
                sub.DropDownItems.Add(item);
            }
            return sub;
        }

        menu.DropDownItems.AddRange(new ToolStripItem[]
        {
            Toggle("Hi stranger (greet, warn, then let it go)", "HiStranger", c => c.HiStranger),
            Toggle("Gatcha photos of snoopers", "GatchaPhotos", c => c.GatchaPhotos, ConfirmGatchaPhotos),
            Toggle("Show photo above the duck", "ShowGatchaPopup", c => c.ShowGatchaPopup),
            Toggle("Guard even while I'm here", "GuardWhileIAmHere", c => c.GuardWhileIAmHere),
            Toggle("Lock the PC when I'm away", "LockPc", c => c.LockPc),
            new ToolStripMenuItem("Preview the lock show (doesn't lock)", null, (_, _) => app.PreviewLockShow()),
            new ToolStripSeparator(),
            Choice("Duck size", "Size", new[]
            {
                ("Small", "small", "\"Small\""), ("Medium", "medium", "\"Medium\""), ("Large", "large", "\"Large\""),
            }, c => (c.Size ?? "medium").Trim().ToLowerInvariant()),
            Choice("Guard duty after I'm away for", "AwaySeconds", new[]
            {
                ("15 seconds", 15, "15"), ("30 seconds", 30, "30"), ("1 minute", 60, "60"), ("2 minutes", 120, "120"), ("5 minutes", 300, "300"),
            }, c => c.AwaySeconds),
            Choice("Lock the PC after I'm away for", "LockAfterSeconds", new[]
            {
                ("1 minute", 60, "60"), ("2 minutes", 120, "120"), ("5 minutes", 300, "300"), ("10 minutes", 600, "600"),
            }, c => c.LockAfterSeconds),
            Choice("Watch distance", "MaxDistanceMeters", new[]
            {
                ("1 m", 1.0, "1"), ("1.5 m", 1.5, "1.5"), ("2 m (recommended)", 2.0, "2"), ("3 m", 3.0, "3"), ("4.5 m", 4.5, "4.5"),
            }, c => c.MaxDistanceMeters),
        });
        return menu;
    }

    /// <summary>
    /// Asked every time gatcha photos are switched on from the menu: these are real photos of real people, so the
    /// user has to confirm they checked the law and their workplace rules. "No" is the default button.
    /// </summary>
    static bool ConfirmGatchaPhotos()
    {
        const string text =
            "Gatcha photos are real photos of real people, taken without asking them.\n\n" +
            "Before you turn this on, check:\n" +
            "  •  the privacy and data-protection laws of your country (for example GDPR)\n" +
            "  •  the rules of your company or workplace (photographing colleagues, visitors or the office is often not allowed)\n\n" +
            "If you are not sure it is allowed, choose No: the duck still glares, points and yells without taking photos.\n" +
            "Using this feature lawfully is your responsibility.\n\n" +
            "Have you checked, and do you want to turn gatcha photos on?";
        try
        {
            return MessageBox.Show(text, "Feisty Duck: check the rules first", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                                   MessageBoxDefaultButton.Button2, MessageBoxOptions.DefaultDesktopOnly) == DialogResult.Yes;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Gatcha photos confirmation");
            return false; // couldn't ask = don't switch it on
        }
    }

    static void Write(params (string Key, string JsonValue)[] values)
    {
        try { AppConfig.WriteValues(values); }
        catch (Exception ex) { Log.Error(ex, "Saving a feature switch"); }
    }

    public void Notify(string title, string text)
    {
        try { _icon.ShowBalloonTip(6000, title, text, ToolTipIcon.None); }
        catch (Exception ex) { Log.Error(ex, "Notification"); }
    }

    /// <summary>Character: pick one (ticked), make your own with ChatGPT / Claude, paste or add one, remove one.</summary>
    static ToolStripMenuItem BuildCharacterMenu(App app)
    {
        var menu = new ToolStripMenuItem("Character");
        menu.Font = new Font(menu.Font, System.Drawing.FontStyle.Bold);
        menu.DropDownItems.Add(new ToolStripMenuItem("(loading...)"));
        menu.DropDownOpening += (_, _) =>
        {
            menu.DropDownItems.Clear();
            string current = app.CurrentCharacter.Source == null ? Duck.CharacterLibrary.BuiltInName : app.CurrentCharacter.Name;
            var duck = new ToolStripMenuItem("Duck (the original)") { Checked = current == Duck.CharacterLibrary.BuiltInName };
            duck.Click += (_, _) => app.UseCharacter(Duck.CharacterLibrary.BuiltInName);
            menu.DropDownItems.Add(duck);
            var list = Duck.CharacterLibrary.List();
            foreach (var c in list)
            {
                var name = c.Name;
                var item = new ToolStripMenuItem(name) { Checked = string.Equals(current, name, StringComparison.OrdinalIgnoreCase) };
                item.Click += (_, _) => app.UseCharacter(name);
                menu.DropDownItems.Add(item);
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            var make = new ToolStripMenuItem("Make your own (ChatGPT / Claude)...", null, (_, _) => app.ShowCharacterWindow());
            make.Font = new Font(make.Font, System.Drawing.FontStyle.Bold);
            menu.DropDownItems.Add(make);
            menu.DropDownItems.Add(new ToolStripMenuItem("Paste character from clipboard", null, (_, _) => app.PasteCharacter()));
            menu.DropDownItems.Add(new ToolStripMenuItem("Add character file (.svg)...", null, (_, _) =>
            {
                using var dlg = new OpenFileDialog { Filter = "Character drawing (*.svg)|*.svg", Title = "Add a character" };
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try { app.AddCharacterFromText(System.IO.File.ReadAllText(dlg.FileName)); }
                    catch (Exception ex) { Log.Error(ex, "Reading character file"); }
                }
            }));
            // Share the character that's on screen now: as text (clipboard) or as a file.
            menu.DropDownItems.Add(new ToolStripSeparator());
            menu.DropDownItems.Add(new ToolStripMenuItem("Copy this character (to share)", null, (_, _) => app.CopyCharacter()));
            menu.DropDownItems.Add(new ToolStripMenuItem("Save this character as a file (.svg)...", null, (_, _) =>
            {
                using var dlg = new SaveFileDialog
                {
                    Filter = "Character drawing (*.svg)|*.svg", Title = "Save this character to share it",
                    FileName = Duck.CharacterLibrary.FileNameFor(app.CurrentCharacter), DefaultExt = "svg", AddExtension = true,
                };
                if (dlg.ShowDialog() == DialogResult.OK) app.SaveCharacterTo(dlg.FileName);
            }));
            if (list.Count > 0)
            {
                var remove = new ToolStripMenuItem("Remove a character");
                foreach (var c in list)
                {
                    var name = c.Name;
                    remove.DropDownItems.Add(name, null, (_, _) =>
                    {
                        if (string.Equals(current, name, StringComparison.OrdinalIgnoreCase)) app.UseCharacter(Duck.CharacterLibrary.BuiltInName);
                        Duck.CharacterLibrary.Remove(name);
                    });
                }
                menu.DropDownItems.Add(remove);
            }
        };
        return menu;
    }

    public void SetStatus(string status)
    {
        string text = "Feisty Duck - " + status;
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    /// <summary>Show the menu at the mouse (used for right-click on the duck).</summary>
    public void ShowMenu()
    {
        // NotifyIcon's own (private) ShowContextMenu handles focus so the menu closes properly on click-away.
        var method = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method != null) method.Invoke(_icon, null);
        else _menu.Show(Cursor.Position);
    }

    static void Open(string target, string? args = null)
    {
        try
        {
            var psi = args == null
                ? new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true }
                : new System.Diagnostics.ProcessStartInfo(target, $"\"{args}\"") { UseShellExecute = true };
            System.Diagnostics.Process.Start(psi);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Opening " + target);
        }
    }

    static Icon LoadIcon()
    {
        try
        {
            if (Environment.ProcessPath is string exe)
            {
                var icon = Icon.ExtractAssociatedIcon(exe);
                if (icon != null) return icon;
            }
        }
        catch
        {
            // fall through
        }
        return SystemIcons.Application;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
