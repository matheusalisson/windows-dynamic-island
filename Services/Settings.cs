using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DynamicIsland.Services;

/// <summary>Which volume the island's slider, mute button and mouse wheel control.</summary>
public enum VolumeTarget
{
    /// <summary>The volume of the app that is playing (falls back to the system volume).</summary>
    App,
    /// <summary>The Windows master volume.</summary>
    System,
}

/// <summary>User settings, stored in %LOCALAPPDATA%\DynamicIsland\settings.json.</summary>
public sealed class Settings
{
    /// <summary>Device name of the monitor the island sits on (e.g. \\.\DISPLAY2). Null = primary monitor.</summary>
    public string? Monitor { get; set; }

    /// <summary>How long the mouse must rest on the island before it expands.</summary>
    public int HoverDelayMs { get; set; } = 220;

    /// <summary>Open the island by itself for a few seconds when the track changes.</summary>
    public bool PeekOnTrackChange { get; set; } = true;

    /// <summary>How long the island stays open after a track change.</summary>
    public int PeekDurationMs { get; set; } = 3500;

    /// <summary>Island size multiplier (1 = default).</summary>
    public double Scale { get; set; } = 1.0;

    /// <summary>Hide the island while a fullscreen app is in the foreground.</summary>
    public bool HideInFullscreen { get; set; } = true;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public VolumeTarget Volume { get; set; } = VolumeTarget.App;

    // ---------- storage ----------

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicIsland", "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Current { get; private set; } = new();

    /// <summary>Raised on the UI thread after the settings are changed and saved.</summary>
    public static event Action? Changed;

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new Settings();
        }
        catch (Exception ex)
        {
            Log.Write("Settings load: " + ex.Message);
            Current = new Settings();
        }
        Current.Normalize();
    }

    /// <summary>Applies a change, saves it and notifies the app.</summary>
    public static void Update(Action<Settings> change)
    {
        change(Current);
        Current.Normalize();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, Json));
        }
        catch (Exception ex) { Log.Write("Settings save: " + ex.Message); }
        Changed?.Invoke();
    }

    private void Normalize()
    {
        HoverDelayMs = Math.Clamp(HoverDelayMs, 0, 2000);
        PeekDurationMs = Math.Clamp(PeekDurationMs, 1000, 15000);
        if (double.IsNaN(Scale)) Scale = 1;
        Scale = Math.Clamp(Scale, 0.75, 1.5);
        if (string.IsNullOrWhiteSpace(Monitor)) Monitor = null;
    }
}
