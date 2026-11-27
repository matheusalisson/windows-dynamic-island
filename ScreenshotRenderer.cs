using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;
using MediaState = DynamicIsland.Services.MediaState;
using RepeatMode = Windows.Media.MediaPlaybackAutoRepeatMode;

namespace DynamicIsland;

/// <summary>
/// Developer tool that renders the README screenshots from the real UI using demo data,
/// so no personal screen content ends up in the images. Run: DynamicIsland.exe --screenshots docs/images
/// </summary>
internal static class ScreenshotRenderer
{
    private const double Scale = 2; // render at 2x for crisp images

    public static void Run(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var win = new MainWindow(demo: true)
            {
                Left = -20000,
                Top = -20000,
            };
            win.Show();

            var cover = CreateDemoCover();
            var accent = ImageHelpers.ComputeAccent(cover);
            var edge = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
            var sourceIcon = File.Exists(edge) ? SourceAppResolver.ExtractIcon(edge) : null;

            MediaState Demo(bool playing) => new()
            {
                SourceAppId = "demo",
                Title = "Midnight Drive",
                Artist = "Neon Coast",
                Album = "Afterglow",
                Cover = cover,
                Accent = accent,
                IsPlaying = playing,
                Position = TimeSpan.FromSeconds(83),
                Duration = TimeSpan.FromSeconds(214),
                PositionTimestamp = DateTimeOffset.Now,
                CanPlayPause = true,
                CanNext = true,
                CanPrevious = true,
                CanSeek = true,
                CanShuffle = true,
                CanRepeat = true,
                Shuffle = true,
                Repeat = RepeatMode.List,
                SessionIndex = 0,
                SessionCount = 2,
            };

            win.ShowDemo(Demo(true), false, "Microsoft Edge", sourceIcon, 0.62);
            Save(win, Path.Combine(dir, "compact.png"), 36, 56);

            win.ShowDemo(Demo(true), true, "Microsoft Edge", sourceIcon, 0.62);
            Save(win, Path.Combine(dir, "expanded.png"), 36, 56);
            SaveHero(win, Path.Combine(dir, "hero.png"));

            win.ShowDemo(Demo(false), true, "Microsoft Edge", sourceIcon, 0.62);
            Save(win, Path.Combine(dir, "paused.png"), 36, 56);

            win.ShowDemo(null, false, "", null, 0.62);
            Save(win, Path.Combine(dir, "idle.png"), 36, 56);

            win.ShowDemo(null, true, "", null, 0.62);
            Save(win, Path.Combine(dir, "idle-expanded.png"), 36, 56);

            win.Close();
        }
        catch (Exception ex)
        {
            Log.Write("Screenshots: " + ex);
        }
        Application.Current.Shutdown();
    }

    /// <summary>Island centered on a soft gradient card.</summary>
    private static void Save(MainWindow win, string path, double padX, double padY)
    {
        var islandRect = IslandRect(win);
        double w = islandRect.Width + padX * 2, h = islandRect.Height + padY * 2;
        var offset = new Vector(padX - islandRect.X, padY - islandRect.Y);
        Compose(win, path, w, h, offset, Backdrop(w, h));
    }

    /// <summary>Wide banner: island at the top of a "screen".</summary>
    private static void SaveHero(MainWindow win, string path)
    {
        const double w = 1200, h = 290;
        var islandRect = IslandRect(win);
        var offset = new Vector((w - islandRect.Width) / 2 - islandRect.X, 18 - islandRect.Y);
        Compose(win, path, w, h, offset, Backdrop(w, h));
    }

    private static Rect IslandRect(MainWindow win)
    {
        win.UpdateLayout();
        var p = win.Island.TranslatePoint(new Point(0, 0), win.Root);
        return new Rect(p, new Size(win.Island.ActualWidth, win.Island.ActualHeight));
    }

    private static void Compose(MainWindow win, string path, double w, double h, Vector offset, Brush backdrop)
    {
        var root = win.Root;
        var ui = new RenderTargetBitmap((int)(root.ActualWidth * Scale), (int)(root.ActualHeight * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        ui.Render(root);

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 18, 18));
            dc.DrawRectangle(backdrop, null, new Rect(0, 0, w, h));
            dc.DrawImage(ui, new Rect(offset.X, offset.Y, root.ActualWidth, root.ActualHeight));
            dc.Pop();
        }

        var final = new RenderTargetBitmap((int)(w * Scale), (int)(h * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        final.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(final));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static Brush Backdrop(double w, double h)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop(Color.FromRgb(0xC9, 0xD6, 0xFF), 0),
                new GradientStop(Color.FromRgb(0xE2, 0xD1, 0xF9), 0.5),
                new GradientStop(Color.FromRgb(0xFF, 0xDD, 0xE1), 1),
            },
        };
        brush.Freeze();
        return brush;
    }

    /// <summary>Original synthwave-style cover art drawn in code (no third-party artwork).</summary>
    private static BitmapSource CreateDemoCover()
    {
        const double size = 320;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var sky = new LinearGradientBrush(Color.FromRgb(0x2B, 0x0F, 0x54), Color.FromRgb(0xFF, 0x4F, 0x81), 90);
            dc.DrawRectangle(sky, null, new Rect(0, 0, size, size));

            var sun = new LinearGradientBrush(Color.FromRgb(0xFF, 0xD3, 0x19), Color.FromRgb(0xFF, 0x29, 0x75), 90);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, size, 210)));
            dc.DrawEllipse(sun, null, new Point(size / 2, 170), 92, 92);
            dc.Pop();

            var stripe = new SolidColorBrush(Color.FromRgb(0xFF, 0x4F, 0x81));
            for (int i = 0; i < 5; i++)
                dc.DrawRectangle(stripe, null, new Rect(0, 120 + i * 18, size, 3 + i * 1.5));

            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1A, 0x06, 0x33)), null, new Rect(0, 210, size, size - 210));
            var grid = new Pen(new SolidColorBrush(Color.FromArgb(0xC0, 0x00, 0xE5, 0xFF)), 2);
            for (int i = 0; i < 6; i++)
            {
                double y = 210 + Math.Pow(i / 5.0, 1.8) * 110;
                dc.DrawLine(grid, new Point(0, y), new Point(size, y));
            }
            for (int i = -6; i <= 6; i++)
                dc.DrawLine(grid, new Point(size / 2 + i * 14, 210), new Point(size / 2 + i * 70, size));
        }
        var bmp = new RenderTargetBitmap((int)size, (int)size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
