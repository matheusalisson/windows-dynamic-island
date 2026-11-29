using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using DynamicIsland.Services;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace DynamicIsland;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _ownsMutex;
    private Forms.NotifyIcon? _tray;
    private Forms.ToolStripMenuItem? _toggleItem;
    private Forms.ToolStripMenuItem? _startupItem;
    private MainWindow? _window;
    private SettingsWindow? _settings;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Developer tool: renders README screenshots with demo data and exits.
        // DynamicIsland.exe --screenshots <output folder>
        int shotIndex = Array.IndexOf(e.Args, "--screenshots");
        if (shotIndex >= 0)
        {
            string dir = shotIndex + 1 < e.Args.Length ? e.Args[shotIndex + 1] : "screenshots";
            ScreenshotRenderer.Run(dir);
            return;
        }

        _mutex = new Mutex(true, @"Local\DynamicIsland.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            Log.Write(ex.Exception.ToString());
            ex.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write(ex.ExceptionObject?.ToString() ?? "unknown error");
        TaskScheduler.UnobservedTaskException += (_, ex) =>
        {
            Log.Write(ex.Exception.ToString());
            ex.SetObserved();
        };

        Forms.Application.EnableVisualStyles();
        Settings.Load();

        _window = new MainWindow();
        _window.Show();
        CreateTray();
    }

    private void CreateTray()
    {
        var menu = new Forms.ContextMenuStrip();

        var title = new Forms.ToolStripMenuItem("Dynamic Island") { Enabled = false };

        _toggleItem = new Forms.ToolStripMenuItem("Hide island");
        _toggleItem.Click += (_, _) => ToggleIsland();

        _startupItem = new Forms.ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = StartupManager.IsEnabled,
        };
        _startupItem.CheckedChanged += (_, _) => StartupManager.Set(_startupItem.Checked);

        var settings = new Forms.ToolStripMenuItem("Settings...");
        settings.Click += (_, _) => OpenSettings();

        var exit = new Forms.ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitApp();

        menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            title, new Forms.ToolStripSeparator(), _toggleItem, _startupItem, settings, new Forms.ToolStripSeparator(), exit,
        });
        menu.Opening += (_, _) =>
        {
            _startupItem.Checked = StartupManager.IsEnabled;
            _toggleItem.Text = _window?.UserHidden == true ? "Show island" : "Hide island";
        };

        _tray = new Forms.NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "Dynamic Island",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) _window?.PeekFromTray();
        };
    }

    public void ToggleIsland()
    {
        if (_window == null) return;
        _window.UserHidden = !_window.UserHidden;
        if (_toggleItem != null) _toggleItem.Text = _window.UserHidden ? "Show island" : "Hide island";
    }

    public void OpenSettings()
    {
        if (_settings != null)
        {
            _settings.Activate();
            return;
        }
        _settings = new SettingsWindow();
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    public void ExitApp()
    {
        if (_tray != null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private static Drawing.Icon CreateTrayIcon()
    {
        try
        {
            var res = GetResourceStream(new Uri("pack://application:,,,/assets/icon.ico"));
            if (res != null)
            {
                using var stream = res.Stream;
                return new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
            }
        }
        catch (Exception ex)
        {
            Log.Write("Tray icon: " + ex.Message);
        }

        // fallback: draw a small pill
        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);

            using var path = new Drawing2D.GraphicsPath();
            const float d = 14f;
            var r = new Drawing.RectangleF(1, 9, 30, 14);
            path.AddArc(r.X, r.Y, d, d, 90, 180);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            path.CloseFigure();

            using var fill = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 14, 14, 16));
            g.FillPath(fill, path);
            using var pen = new Drawing.Pen(Drawing.Color.FromArgb(230, 255, 255, 255), 1.6f);
            g.DrawPath(pen, path);
            using var dot = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 52, 199, 89));
            g.FillEllipse(dot, 20, 13, 6, 6);
        }
        return Drawing.Icon.FromHandle(bmp.GetHicon());
    }
}
