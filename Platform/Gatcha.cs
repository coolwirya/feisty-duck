using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using FeistyDuck.Vision;

namespace FeistyDuck.Platform;

/// <summary>
/// "Gatcha!" photos: one JPEG per incident, saved in the "gatcha" folder next to FeistyDuck.exe
/// (falls back to %AppData%\FeistyDuck\gatcha if the exe folder isn't writable). Snoopers are boxed in red.
/// </summary>
public static class Gatcha
{
    static string? _folder;

    public static string Folder
    {
        get
        {
            if (_folder != null) return _folder;
            string preferred = Path.Combine(AppConfig.ExeFolder, "gatcha");
            try
            {
                Directory.CreateDirectory(preferred);
                string probe = Path.Combine(preferred, ".write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                _folder = preferred;
            }
            catch
            {
                _folder = Path.Combine(AppSettings.Folder, "gatcha");
                Directory.CreateDirectory(_folder);
                Log.Info("Exe folder not writable; gatcha photos go to " + _folder);
            }
            return _folder;
        }
    }

    /// <summary>
    /// Saves a photo zoomed in on the snooper(s) (head and shoulders, so you're usually not in it),
    /// with red boxes around their faces. Returns the file path (or null on failure).
    /// </summary>
    public static string? Save(byte[] bgra, int width, int height, int stride, IReadOnlyList<DetectedFace> snoopers,
                               IReadOnlyList<DetectedFace>? avoid = null)
    {
        try
        {
            using var full = new Bitmap(width, height, PixelFormat.Format32bppRgb);
            var data = full.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            for (int y = 0; y < height; y++)
                Marshal.Copy(bgra, y * stride, data.Scan0 + y * data.Stride, width * 4);
            full.UnlockBits(data);

            // Zoom: a 4:3 head-and-shoulders box around the snooper(s), ~2.6 face-heights tall.
            float x1 = snoopers.Min(f => f.X), y1 = snoopers.Min(f => f.Y);
            float x2 = snoopers.Max(f => f.X + f.W), y2 = snoopers.Max(f => f.Y + f.H);
            float faceH = snoopers.Max(f => f.H);
            float cropH = Math.Max(Math.Max(y2 - y1 + faceH * 1.6f, faceH * 2.6f), 240);
            float cropW = Math.Max(cropH * 4 / 3, x2 - x1 + faceH * 1.2f);
            cropW = Math.Min(cropW, width);
            cropH = Math.Min(cropH, height);
            float cx = (x1 + x2) / 2, cy = (y1 + y2) / 2 + faceH * 0.45f; // a bit lower: include shoulders
            float left = Math.Clamp(cx - cropW / 2, 0, width - cropW), right = left + cropW;
            float top = Math.Clamp(cy - cropH / 2, 0, height - cropH), bottom = top + cropH;

            // Keep other people (you!) out: pull the left/right edge in to just before their face,
            // as long as the snooper's face stays fully in the picture.
            float margin = faceH * 0.15f;
            foreach (var o in avoid ?? Array.Empty<DetectedFace>())
            {
                bool overlapsY = o.Y < bottom && o.Y + o.H > top;
                if (!overlapsY || o.X > right || o.X + o.W < left) continue;
                if (o.CenterX > (x1 + x2) / 2) right = Math.Max(x2 + margin, Math.Min(right, o.X - 2));
                else left = Math.Min(x1 - margin, Math.Max(left, o.X + o.W + 2));
            }
            left = Math.Max(0, left);
            right = Math.Min(width, Math.Max(right, left + 64));
            var crop = new RectangleF(left, top, right - left, bottom - top);
            cropW = crop.Width;

            // Output at least 1024 px wide (upscaled smoothly if the snooper was far away).
            int outW = (int)Math.Max(1024, cropW), outH = (int)(outW * cropH / cropW);
            float zoom = outW / cropW;
            using var bmp = new Bitmap(outW, outH, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(full, new RectangleF(0, 0, outW, outH), crop, GraphicsUnit.Pixel);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Color.FromArgb(230, 230, 40, 40), Math.Max(3, outW / 300f));
                foreach (var f in snoopers)
                {
                    float pad = f.W * 0.15f;
                    g.DrawRectangle(pen, (f.X - pad - crop.X) * zoom, (f.Y - pad - crop.Y) * zoom, (f.W + pad * 2) * zoom, (f.H + pad * 2) * zoom);
                }

                string stamp = $"GATCHA!  {DateTime.Now:yyyy-MM-dd  HH:mm:ss}";
                using var font = new Font("Segoe UI", Math.Max(14, outW / 40f), FontStyle.Bold, GraphicsUnit.Pixel);
                var size = g.MeasureString(stamp, font);
                using var bg = new SolidBrush(Color.FromArgb(170, 0, 0, 0));
                g.FillRectangle(bg, 0, outH - size.Height - 12, size.Width + 24, size.Height + 12);
                g.DrawString(stamp, font, Brushes.White, 12, outH - size.Height - 6);
            }

            string path = Path.Combine(Folder, $"gatcha_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.jpg");
            var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var quality = new EncoderParameters(1);
            quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
            bmp.Save(path, jpeg, quality);
            Log.Info("Gatcha photo saved: " + path);
            return path;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Saving gatcha photo");
            return null;
        }
    }
}
