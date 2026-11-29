using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services;

public sealed record SourceApp(string Name, ImageSource? Icon);

/// <summary>Finds the name and icon of the app that owns a media session.</summary>
public static class SourceAppResolver
{
    private static readonly Dictionary<string, SourceApp> Cache = new(StringComparer.OrdinalIgnoreCase);

    // IDs that do not match the process name or deserve a nicer name.
    private static readonly Dictionary<string, (string Name, string Process)> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["308046B0AF4A39CB"] = ("Firefox", "firefox"),
        ["6F193CCC56814779"] = ("Firefox Nightly", "firefox"),
        ["E7CF176E110C211B"] = ("Firefox", "firefox"),
        ["chrome"] = ("Google Chrome", "chrome"),
        ["msedge"] = ("Microsoft Edge", "msedge"),
        ["brave"] = ("Brave", "brave"),
        ["opera"] = ("Opera", "opera"),
        ["vivaldi"] = ("Vivaldi", "vivaldi"),
        ["spotify"] = ("Spotify", "Spotify"),
        ["discord"] = ("Discord", "Discord"),
        ["foobar2000"] = ("foobar2000", "foobar2000"),
        ["musicbee"] = ("MusicBee", "MusicBee"),
        ["aimp"] = ("AIMP", "AIMP"),
    };

    public static string QuickName(string aumid)
    {
        if (Cache.TryGetValue(aumid, out var cached)) return cached.Name;
        if (Known.TryGetValue(ProcessName(aumid), out var k)) return k.Name;
        if (aumid.Contains('!'))
        {
            var pkg = aumid.Split('!')[0].Split('_')[0];
            var dot = pkg.LastIndexOf('.');
            return dot >= 0 ? pkg[(dot + 1)..] : pkg;
        }
        var p = ProcessName(aumid);
        return p.Length > 0 ? char.ToUpperInvariant(p[0]) + p[1..] : "Media";
    }

    public static async Task<SourceApp> ResolveAsync(string aumid)
    {
        if (Cache.TryGetValue(aumid, out var cached)) return cached;

        string? name = null;
        ImageSource? icon = null;

        // Microsoft Store apps (ID contains '!').
        if (aumid.Contains('!'))
        {
            try
            {
                var info = global::Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(aumid);
                name = info.DisplayInfo.DisplayName;
                var logo = info.DisplayInfo.GetLogo(new global::Windows.Foundation.Size(64, 64));
                icon = await ImageHelpers.LoadAsync(logo, 64);
            }
            catch (Exception ex) { Log.Write("AppInfo: " + ex.Message); }
        }

        // Classic desktop apps (.exe): look up the process for its description and icon.
        if (name == null || icon == null)
        {
            var path = FindExecutable(aumid);
            if (path != null)
            {
                try
                {
                    var desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
                    if (name == null && !string.IsNullOrWhiteSpace(desc)) name = desc.Trim();
                }
                catch { }
                icon ??= ExtractIcon(path);
            }
        }

        if (Known.TryGetValue(ProcessName(aumid), out var known)) name = known.Name;
        var app = new SourceApp(name ?? QuickName(aumid), icon);
        Cache[aumid] = app;
        return app;
    }

    /// <summary>Brings the source app to the foreground.</summary>
    public static void Activate(string aumid)
    {
        try
        {
            if (aumid.Contains('!'))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{aumid}") { UseShellExecute = true });
                return;
            }
            foreach (var p in Process.GetProcessesByName(ProcessName(aumid)))
            {
                using (p)
                {
                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        NativeMethods.FocusWindow(p.MainWindowHandle);
                        return;
                    }
                }
            }
        }
        catch (Exception ex) { Log.Write("Activate: " + ex.Message); }
    }

    internal static string ProcessName(string aumid)
    {
        if (Known.TryGetValue(aumid, out var k)) return k.Process;
        var name = aumid;
        if (name.Contains('\\')) name = Path.GetFileName(name);
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return name;
    }

    private static string? FindExecutable(string aumid)
    {
        if (aumid.Contains('\\') && File.Exists(aumid)) return aumid;
        Process[] procs;
        try { procs = Process.GetProcessesByName(ProcessName(aumid)); }
        catch { return null; }

        string? path = null;
        foreach (var p in procs)
        {
            if (path == null)
            {
                try { path = p.MainModule?.FileName; } catch { /* access denied */ }
            }
            p.Dispose();
        }
        return path;
    }

    internal static ImageSource? ExtractIcon(string path)
    {
        try
        {
            using var ico = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (ico == null) return null;
            var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        catch
        {
            return null;
        }
    }
}
