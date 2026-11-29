using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using DynamicIsland.Services;
using Forms = System.Windows.Forms;

namespace DynamicIsland;

/// <summary>Settings window. Every change is applied and saved right away.</summary>
public partial class SettingsWindow : Window
{
    private sealed record Option<T>(string Label, T Value);

    private bool _loading;

    public SettingsWindow()
    {
        InitializeComponent();
        _loading = true;
        var s = Settings.Current;

        // monitors
        var monitors = new List<Option<string?>> { new("Primary monitor", null) };
        var screens = Forms.Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
        {
            var sc = screens[i];
            string label = $"Monitor {i + 1} ({sc.Bounds.Width}×{sc.Bounds.Height})" + (sc.Primary ? " — primary" : "");
            monitors.Add(new(label, sc.DeviceName));
        }
        MonitorBox.ItemsSource = monitors;
        MonitorBox.SelectedItem = monitors.FirstOrDefault(m => m.Value == s.Monitor) ?? monitors[0];

        // sizes
        var sizes = new List<Option<double>>
        {
            new("Small", 0.85), new("Default", 1.0), new("Large", 1.15), new("Extra large", 1.3),
        };
        SizeBox.ItemsSource = sizes;
        SizeBox.SelectedItem = sizes.OrderBy(o => Math.Abs(o.Value - s.Scale)).First();

        // volume
        var volumes = new List<Option<VolumeTarget>>
        {
            new("Volume of the app that is playing", VolumeTarget.App),
            new("System volume", VolumeTarget.System),
        };
        VolumeBox.ItemsSource = volumes;
        VolumeBox.SelectedItem = volumes.First(v => v.Value == s.Volume);

        HoverSlider.Value = s.HoverDelayMs;
        PeekSlider.Value = s.PeekDurationMs;
        PeekBox.IsChecked = s.PeekOnTrackChange;
        PeekSlider.IsEnabled = s.PeekOnTrackChange;
        FullscreenBox.IsChecked = s.HideInFullscreen;
        UpdateLabels();
        _loading = false;

        MonitorBox.SelectionChanged += (_, _) => Save(x => x.Monitor = ((Option<string?>)MonitorBox.SelectedItem).Value);
        SizeBox.SelectionChanged += (_, _) => Save(x => x.Scale = ((Option<double>)SizeBox.SelectedItem).Value);
        VolumeBox.SelectionChanged += (_, _) => Save(x => x.Volume = ((Option<VolumeTarget>)VolumeBox.SelectedItem).Value);
        HoverSlider.ValueChanged += (_, _) => Save(x => x.HoverDelayMs = (int)HoverSlider.Value);
        PeekSlider.ValueChanged += (_, _) => Save(x => x.PeekDurationMs = (int)PeekSlider.Value);
        PeekBox.Click += (_, _) =>
        {
            PeekSlider.IsEnabled = PeekBox.IsChecked == true;
            Save(x => x.PeekOnTrackChange = PeekBox.IsChecked == true);
        };
        FullscreenBox.Click += (_, _) => Save(x => x.HideInFullscreen = FullscreenBox.IsChecked == true);
        CloseBtn.Click += (_, _) => Close();
    }

    private void Save(Action<Settings> change)
    {
        UpdateLabels();
        if (_loading) return;
        Settings.Update(change);
    }

    private void UpdateLabels()
    {
        HoverValue.Text = $"{HoverSlider.Value:0} ms";
        PeekValue.Text = $"{PeekSlider.Value / 1000:0.#} s";
    }
}
