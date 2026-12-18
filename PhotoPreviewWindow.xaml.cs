using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using FeistyDuck.Platform;

namespace FeistyDuck;

/// <summary>Big, centred preview of a gatcha photo (opened by clicking the polaroid above the duck).</summary>
public partial class PhotoPreviewWindow : Window
{
    readonly string _path;

    public PhotoPreviewWindow(string path)
    {
        InitializeComponent();
        _path = path;

        var img = new BitmapImage();
        img.BeginInit();
        img.UriSource = new Uri(path);
        img.CacheOption = BitmapCacheOption.OnLoad; // load fully so the file can be deleted
        img.EndInit();
        img.Freeze();
        Photo.Source = img;

        // Fit inside ~70% of the screen, keeping the photo's shape.
        var wa = SystemParameters.WorkArea;
        double maxW = wa.Width * 0.7, maxH = wa.Height * 0.7 - 120;
        double scale = Math.Min(1.5, Math.Min(maxW / img.PixelWidth, maxH / img.PixelHeight));
        Photo.Width = img.PixelWidth * scale;
        Photo.Height = img.PixelHeight * scale;

        WhenText.Text = File.GetCreationTime(path).ToString("dddd d MMMM yyyy, HH:mm:ss");
        FileText.Text = Path.GetFileName(path);

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Deactivated += (_, _) => { if (IsLoaded && !_closing) Close(); }; // click elsewhere = close
        Loaded += (_, _) =>
        {
            Activate();
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    bool _closing;

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    void OnClose(object sender, RoutedEventArgs e) => Close();

    void OnShowInFolder(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_path}\"") { UseShellExecute = true }); }
        catch (Exception ex) { Log.Error(ex, "Show in folder"); }
        Close();
    }

    void OnDelete(object sender, RoutedEventArgs e)
    {
        _closing = true; // the confirmation box would otherwise "deactivate" and close us
        var answer = MessageBox.Show(this, "Delete this gatcha photo?", "Gatcha!", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        _closing = false;
        if (answer != MessageBoxResult.Yes) return;
        try { File.Delete(_path); Log.Info("Deleted gatcha photo " + _path); }
        catch (Exception ex) { Log.Error(ex, "Delete gatcha photo"); }
        Close();
    }
}
