using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DynamicIsland.Controls;
using DynamicIsland.Services;
using MediaState = DynamicIsland.Services.MediaState;
using RepeatMode = Windows.Media.MediaPlaybackAutoRepeatMode;

namespace DynamicIsland;

public partial class MainWindow : Window
{
    // Island size for each state.
    private static readonly Size IdleSize = new(130, 32);
    private static readonly Size CompactSize = new(250, 36);
    private static readonly Size ExpandedSize = new(422, 224);
    private static readonly Size IdleExpandedSize = new(300, 62);

    private const string GlyphPlay = "", GlyphPause = "";
    private const string GlyphRepeatAll = "", GlyphRepeatOne = "";
    private const string GlyphMute = "", GlyphVol0 = "", GlyphVol1 = "", GlyphVol2 = "", GlyphVol3 = "";

    private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA0)));

    private readonly MediaService _media;
    private readonly VolumeService _volume = new();
    private readonly SolidColorBrush _accent = new(Colors.White);
    private readonly DispatcherTimer _progressTimer, _hoverTimer, _collapseTimer, _peekTimer, _watchTimer;
    private readonly Dictionary<UIElement, bool> _visibleTarget = new();
    private readonly List<ScaleTransform> _bars = new();

    private MediaState? _state;
    private string? _sourceId;
    private Size _targetSize = IdleSize;
    private bool _expanded, _hovering, _hidden, _userHidden;
    private bool? _eqPlaying;
    private IntPtr _hwnd;
    private readonly bool _demo;

    // Window size at scale 1 (the island animates inside it).
    private const double BaseWindowWidth = 480, BaseWindowHeight = 270;

    public MainWindow() : this(false) { }

    /// <param name="demo">Demo mode (screenshots): no media session, no timers, no animations.</param>
    public MainWindow(bool demo)
    {
        _demo = demo;
        InitializeComponent();

        _media = new MediaService(Dispatcher);
        _media.Changed += OnMediaChanged;

        _progressTimer = Timer(250, (_, _) => { UpdateProgress(); RefreshVolume(); });
        _hoverTimer = Timer(Settings.Current.HoverDelayMs, (t, _) => { ((DispatcherTimer)t!).Stop(); if (_hovering) SetExpanded(true); });
        _collapseTimer = Timer(450, (t, _) => { ((DispatcherTimer)t!).Stop(); if (!_hovering && !AnyDragging) SetExpanded(false); });
        _peekTimer = Timer(Settings.Current.PeekDurationMs, (t, _) => { ((DispatcherTimer)t!).Stop(); if (!_hovering && !AnyDragging) SetExpanded(false); });
        _watchTimer = Timer(1000, (_, _) => WatchForeground());

        SeekBar.FillBrush = _accent;
        VolumeBar.FillBrush = Brushes.White;
        foreach (var child in Equalizer.Children)
        {
            if (child is not Rectangle rect) continue;
            var st = new ScaleTransform(1, 0.25);
            rect.Fill = _accent;
            rect.RenderTransform = st;
            _bars.Add(st);
        }

        Island.SizeChanged += (_, _) => Island.CornerRadius = new CornerRadius(Math.Min(Island.ActualHeight / 2, 40));
        WireInput();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(Reposition);
        if (!demo) Settings.Changed += ApplySettings;
        ApplySettings();
    }

    /// <summary>Applies the user settings (size, monitor, timings, volume target).</summary>
    private void ApplySettings()
    {
        var s = Settings.Current;
        _hoverTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, s.HoverDelayMs));
        _peekTimer.Interval = TimeSpan.FromMilliseconds(s.PeekDurationMs);
        _volume.Target = s.Volume;

        double scale = _demo ? 1 : s.Scale;
        Root.LayoutTransform = Math.Abs(scale - 1) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
        Width = BaseWindowWidth * scale;
        Height = BaseWindowHeight * scale;

        Reposition();
        WatchForeground();
        if (_expanded) RefreshVolume();
    }

    // ---------- window ----------

    public bool UserHidden
    {
        get => _userHidden;
        set
        {
            _userHidden = value;
            WatchForeground();
        }
    }

    public void PeekFromTray()
    {
        if (_userHidden) UserHidden = false;
        if (_hidden) return;
        SetExpanded(true);
        _peekTimer.Stop();
        _peekTimer.Start();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.MakeOverlayWindow(_hwnd);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_demo) return;
        Reposition();
        ApplyLayout(animate: false);
        SetEqualizer(false);
        _watchTimer.Start();
        try
        {
            await _media.InitializeAsync();
        }
        catch (Exception ex)
        {
            Log.Write("Failed to start media control: " + ex);
            IdleText.Text = "Media control unavailable";
        }
    }

    /// <summary>Top center of the monitor chosen in the settings (primary by default).</summary>
    private void Reposition()
    {
        if (_demo) return;
        var screens = System.Windows.Forms.Screen.AllScreens;
        var primary = System.Windows.Forms.Screen.PrimaryScreen;
        var screen = Array.Find(screens, x => x.DeviceName == Settings.Current.Monitor) ?? primary;
        if (screen == null || primary == null)
        {
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            Top = 0;
            return;
        }

        // Screen bounds are in device pixels; WPF positions windows in device-independent units.
        double dpi = primary.Bounds.Width / SystemParameters.PrimaryScreenWidth;
        if (double.IsNaN(dpi) || dpi <= 0) dpi = 1;
        var b = screen.Bounds;
        Left = b.Left / dpi + (b.Width / dpi - Width) / 2;
        Top = b.Top / dpi;
    }

    private void WatchForeground()
    {
        if (_hwnd == IntPtr.Zero) return;
        bool hide = _userHidden || (Settings.Current.HideInFullscreen && NativeMethods.IsForegroundFullscreen(_hwnd));
        SetHidden(hide);
        if (!_hidden) NativeMethods.KeepTopmost(_hwnd);
    }

    private void SetHidden(bool hidden)
    {
        if (_hidden == hidden) return;
        _hidden = hidden;
        Root.IsHitTestVisible = !hidden;
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(hidden ? 0 : 1, TimeSpan.FromMilliseconds(220)));
        if (hidden) SetExpanded(false);
    }

    // ---------- input ----------

    private bool AnyDragging => SeekBar.IsDragging || VolumeBar.IsDragging;

    private void WireInput()
    {
        Island.MouseEnter += (_, _) =>
        {
            _hovering = true;
            _collapseTimer.Stop();
            if (!_expanded) _hoverTimer.Start();
        };
        Island.MouseLeave += (_, _) =>
        {
            _hovering = false;
            _hoverTimer.Stop();
            if (_expanded) _collapseTimer.Start();
        };
        Island.MouseLeftButtonUp += (_, _) =>
        {
            if (_expanded) return;
            _hoverTimer.Stop();
            SetExpanded(true);
        };
        Island.MouseWheel += (_, e) =>
        {
            var level = _volume.GetLevel();
            if (level == null) return;
            _volume.SetLevel(level.Value + e.Delta / 120.0 * 0.04);
            RefreshVolume();
            e.Handled = true;
        };
        Island.ContextMenu = BuildContextMenu();

        PlayBtn.Click += (_, _) =>
        {
            _media.TogglePlayPause();
            if (_state == null) return;
            // instant feedback; Windows confirms shortly after
            _state.Position = _state.CurrentPosition;
            _state.PositionTimestamp = DateTimeOffset.Now;
            _state.IsPlaying = !_state.IsPlaying;
            PlayBtn.Content = _state.IsPlaying ? GlyphPause : GlyphPlay;
            SetEqualizer(_state.IsPlaying);
        };
        NextBtn.Click += (_, _) => _media.Next();
        PrevBtn.Click += (_, _) => _media.Previous();
        ShuffleBtn.Click += (_, _) => _media.ToggleShuffle();
        RepeatBtn.Click += (_, _) => _media.CycleRepeat();

        MouseButtonEventHandler openSource = (_, e) =>
        {
            if (_state != null) SourceAppResolver.Activate(_state.SourceAppId);
            e.Handled = true;
        };
        SourcePanel.MouseLeftButtonUp += openSource;
        CoverHost.MouseLeftButtonUp += openSource;

        SeekBar.Dragging += _ => UpdateProgress();
        SeekBar.Committed += fraction =>
        {
            var s = _state;
            if (s == null || s.Duration <= TimeSpan.Zero) return;
            var target = TimeSpan.FromTicks((long)(fraction * s.Duration.Ticks));
            s.Position = target;
            s.PositionTimestamp = DateTimeOffset.Now;
            _media.Seek(target);
            UpdateProgress();
            if (!_hovering) _collapseTimer.Start();
        };

        VolumeBar.Dragging += f => { _volume.SetLevel(f); RefreshVolume(); };
        VolumeBar.Committed += f =>
        {
            _volume.SetLevel(f);
            RefreshVolume();
            if (!_hovering) _collapseTimer.Start();
        };
        MuteBtn.Click += (_, _) => { _volume.ToggleMute(); RefreshVolume(); };
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();
        var startup = new MenuItem { Header = "Start with Windows", IsCheckable = true };
        startup.Click += (_, _) => StartupManager.Set(startup.IsChecked);
        var hide = new MenuItem { Header = "Hide island" };
        hide.Click += (_, _) => ((App)Application.Current).ToggleIsland();
        var settings = new MenuItem { Header = "Settings..." };
        settings.Click += (_, _) => ((App)Application.Current).OpenSettings();
        var exit = new MenuItem { Header = "Exit" };
        exit.Click += (_, _) => ((App)Application.Current).ExitApp();
        menu.Items.Add(startup);
        menu.Items.Add(hide);
        menu.Items.Add(settings);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);
        menu.Opened += (_, _) =>
        {
            startup.IsChecked = StartupManager.IsEnabled;
            hide.Header = _userHidden ? "Show island" : "Hide island";
        };
        return menu;
    }

    // ---------- media ----------

    private void OnMediaChanged(MediaState? s, bool trackChanged)
    {
        _state = s;
        if (!_demo) _volume.SetSource(s?.SourceAppId);
        if (s != null)
        {
            TitleText.Text = string.IsNullOrWhiteSpace(s.Title) ? "Untitled" : s.Title;
            ArtistText.Text = !string.IsNullOrWhiteSpace(s.Artist) ? s.Artist : s.Album;
            SetCover(s.Cover);
            if (_demo) _accent.Color = s.Accent ?? Colors.White;
            else _accent.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(s.Accent ?? Colors.White, TimeSpan.FromMilliseconds(450)));

            PlayBtn.Content = s.IsPlaying ? GlyphPause : GlyphPlay;
            PlayBtn.IsEnabled = s.CanPlayPause;
            PrevBtn.IsEnabled = s.CanPrevious;
            NextBtn.IsEnabled = s.CanNext;
            ShuffleBtn.IsEnabled = s.CanShuffle;
            ShuffleBtn.Foreground = s.Shuffle ? _accent : DimBrush;
            RepeatBtn.IsEnabled = s.CanRepeat;
            RepeatBtn.Content = s.Repeat == RepeatMode.Track ? GlyphRepeatOne : GlyphRepeatAll;
            RepeatBtn.Foreground = s.Repeat != RepeatMode.None ? _accent : DimBrush;
            SetEqualizer(s.IsPlaying);

            if (_sourceId != s.SourceAppId) ResolveSource(s.SourceAppId);
            UpdateProgress();
        }
        else
        {
            _sourceId = null;
            SetEqualizer(false);
        }

        ApplyLayout();
        if (trackChanged && s != null && Settings.Current.PeekOnTrackChange) Peek();
    }

    private async void ResolveSource(string id)
    {
        _sourceId = id;
        SourceText.Text = SourceAppResolver.QuickName(id);
        SourceIcon.Source = null;
        SourceIcon.Visibility = Visibility.Collapsed;
        var app = await SourceAppResolver.ResolveAsync(id);
        if (_sourceId != id) return;
        SourceText.Text = app.Name;
        SourceIcon.Source = app.Icon;
        SourceIcon.Visibility = app.Icon != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetCover(BitmapSource? cover)
    {
        if (ReferenceEquals(CompactCover.ImageSource, cover)) return;
        CompactCover.ImageSource = cover;
        ExpandedCover.ImageSource = cover;
        var v = cover == null ? Visibility.Visible : Visibility.Collapsed;
        CompactPlaceholder.Visibility = v;
        ExpandedPlaceholder.Visibility = v;
    }

    private void UpdateProgress()
    {
        var s = _state;
        if (s == null) return;

        bool hasTimeline = s.Duration > TimeSpan.FromSeconds(1);
        ProgressRow.Opacity = hasTimeline ? 1 : 0.35;
        SeekBar.IsEnabled = hasTimeline && s.CanSeek;
        if (!hasTimeline)
        {
            ElapsedText.Text = "--:--";
            RemainingText.Text = "--:--";
            SeekBar.SetFraction(0);
            return;
        }

        var pos = SeekBar.IsDragging ? TimeSpan.FromTicks((long)(SeekBar.Value * s.Duration.Ticks)) : s.CurrentPosition;
        SeekBar.SetFraction(pos.Ticks / (double)s.Duration.Ticks);
        ElapsedText.Text = FormatTime(pos);
        RemainingText.Text = "-" + FormatTime(s.Duration - pos);
    }

    private void RefreshVolume()
    {
        var level = _volume.GetLevel();
        if (level == null)
        {
            VolumeBar.IsEnabled = false;
            MuteBtn.IsEnabled = false;
            VolumeText.Text = "";
            return;
        }
        VolumeBar.IsEnabled = true;
        MuteBtn.IsEnabled = true;

        bool muted = _volume.GetMute();
        double v = VolumeBar.IsDragging ? VolumeBar.Value : level.Value;
        VolumeBar.SetFraction(level.Value);
        VolumeBar.Opacity = muted ? 0.45 : 1;
        VolumeText.Text = muted ? "muted" : $"{Math.Round(v * 100)}%";
        VolumeBar.ToolTip = _volume.IsAppVolume ? $"{SourceText.Text} volume" : "System volume";
        MuteBtn.ToolTip = muted ? "Unmute" : "Mute";
        MuteBtn.Content = muted ? GlyphMute : v < 0.01 ? GlyphVol0 : v < 0.34 ? GlyphVol1 : v < 0.67 ? GlyphVol2 : GlyphVol3;
    }

    private static string FormatTime(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    }

    // ---------- animations ----------

    private void Peek()
    {
        if (_hidden || _hovering) return;
        SetExpanded(true);
        _peekTimer.Stop();
        _peekTimer.Start();
    }

    private void SetExpanded(bool expanded)
    {
        if (expanded && _hidden) return;
        if (_expanded == expanded) return;
        _expanded = expanded;
        if (expanded)
        {
            UpdateProgress();
            RefreshVolume();
            _progressTimer.Start();
        }
        else
        {
            _progressTimer.Stop();
            _peekTimer.Stop();
        }
        ApplyLayout();
    }

    private void ApplyLayout(bool animate = true)
    {
        bool hasMedia = _state != null;
        var target = _expanded ? (hasMedia ? ExpandedSize : IdleExpandedSize) : (hasMedia ? CompactSize : IdleSize);
        AnimateSize(target, animate && !_demo);
        Fade(CompactContent, !_expanded && hasMedia);
        Fade(ExpandedContent, _expanded && hasMedia);
        Fade(IdleExpanded, _expanded && !hasMedia);
    }

    private void AnimateSize(Size size, bool animate)
    {
        if (!animate)
        {
            Island.BeginAnimation(WidthProperty, null);
            Island.BeginAnimation(HeightProperty, null);
            Island.Width = size.Width;
            Island.Height = size.Height;
            _targetSize = size;
            return;
        }
        if (size == _targetSize) return;
        _targetSize = size;

        var duration = new Duration(TimeSpan.FromMilliseconds(560));
        var ease = new SpringEase();
        Island.BeginAnimation(WidthProperty, new DoubleAnimation(size.Width, duration) { EasingFunction = ease });
        Island.BeginAnimation(HeightProperty, new DoubleAnimation(size.Height, duration) { EasingFunction = ease });
    }

    private void Fade(FrameworkElement el, bool show)
    {
        if (_visibleTarget.TryGetValue(el, out var current) && current == show) return;
        _visibleTarget[el] = show;
        if (_demo)
        {
            el.BeginAnimation(OpacityProperty, null);
            el.Opacity = show ? 1 : 0;
            el.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        if (show)
        {
            el.Visibility = Visibility.Visible;
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(260))
            {
                BeginTime = TimeSpan.FromMilliseconds(110),
            });
        }
        else
        {
            var anim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110));
            anim.Completed += (_, _) =>
            {
                if (!_visibleTarget[el]) el.Visibility = Visibility.Collapsed;
            };
            el.BeginAnimation(OpacityProperty, anim);
        }
    }

    private static readonly double[] BarLow = { 0.25, 0.35, 0.2, 0.3 };
    private static readonly double[] BarHigh = { 0.9, 1.0, 0.75, 0.95 };
    private static readonly int[] BarMs = { 420, 560, 360, 490 };

    private void SetEqualizer(bool playing)
    {
        if (_eqPlaying == playing) return;
        _eqPlaying = playing;
        if (_demo)
        {
            double[] still = { 0.55, 1.0, 0.4, 0.8 };
            for (int i = 0; i < _bars.Count; i++)
            {
                _bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _bars[i].ScaleY = playing ? still[i % 4] : 0.22;
            }
            return;
        }
        for (int i = 0; i < _bars.Count; i++)
        {
            AnimationTimeline anim = playing
                ? new DoubleAnimation(BarLow[i % 4], BarHigh[i % 4], TimeSpan.FromMilliseconds(BarMs[i % 4]))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                }
                : new DoubleAnimation(0.22, TimeSpan.FromMilliseconds(250));
            _bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }
    }

    /// <summary>Shows a fixed state for screenshots (demo mode only).</summary>
    internal void ShowDemo(MediaState? state, bool expanded, string sourceName, ImageSource? sourceIcon, double volume)
    {
        _expanded = expanded;
        _sourceId = state?.SourceAppId;
        OnMediaChanged(state, false);
        SourceText.Text = sourceName;
        SourceIcon.Source = sourceIcon;
        SourceIcon.Visibility = sourceIcon != null ? Visibility.Visible : Visibility.Collapsed;
        VolumeBar.IsEnabled = true;
        MuteBtn.IsEnabled = true;
        VolumeBar.SetFraction(volume);
        VolumeBar.Opacity = 1;
        VolumeText.Text = $"{Math.Round(volume * 100)}%";
        MuteBtn.Content = volume < 0.34 ? GlyphVol1 : volume < 0.67 ? GlyphVol2 : GlyphVol3;
        UpdateLayout();
    }

    // ---------- util ----------

    private DispatcherTimer Timer(int ms, EventHandler tick)
    {
        var t = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += tick;
        return t;
    }

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }
}
