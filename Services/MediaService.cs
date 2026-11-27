using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using PlaybackStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using RepeatMode = Windows.Media.MediaPlaybackAutoRepeatMode;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace DynamicIsland.Services;

/// <summary>Snapshot of what is playing in the selected session.</summary>
public sealed class MediaState
{
    public string SourceAppId = "";
    public string Title = "";
    public string Artist = "";
    public string Album = "";
    public BitmapSource? Cover;
    public Color? Accent;

    public bool IsPlaying;
    public TimeSpan Position;
    public TimeSpan Duration;
    public DateTimeOffset PositionTimestamp;
    public double Rate = 1;

    public bool CanPlayPause, CanNext, CanPrevious, CanSeek, CanShuffle, CanRepeat;
    public bool Shuffle;
    public RepeatMode Repeat;

    public int SessionIndex;
    public int SessionCount;

    /// <summary>Estimated current position (Windows only reports the position on events).</summary>
    public TimeSpan CurrentPosition
    {
        get
        {
            var pos = Position;
            if (IsPlaying)
            {
                var elapsed = DateTimeOffset.Now - PositionTimestamp;
                if (elapsed > TimeSpan.Zero) pos += TimeSpan.FromTicks((long)(elapsed.Ticks * Rate));
            }
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            if (Duration > TimeSpan.Zero && pos > Duration) pos = Duration;
            return pos;
        }
    }
}

/// <summary>
/// Reads the Windows media sessions (the same ones shown in the volume flyout media control)
/// and controls the selected session. Every method runs on the UI thread.
/// </summary>
public sealed class MediaService
{
    private readonly Dispatcher _ui;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private readonly List<Session> _sessions = new();
    private readonly Dictionary<Session, Action> _unhooks = new();
    private Session? _selected;
    private bool _pinned;

    private int _propsVersion;
    private string _title = "", _artist = "", _album = "";
    private string? _trackKey;
    private BitmapSource? _cover;
    private Color? _accent;
    private TimeSpan _startTime;

    public MediaState? Current { get; private set; }

    /// <summary>(state, track changed)</summary>
    public event Action<MediaState?, bool>? Changed;

    public MediaService(Dispatcher ui) => _ui = ui;

    public async System.Threading.Tasks.Task InitializeAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.SessionsChanged += (_, _) => Post(ReloadSessions);
        _manager.CurrentSessionChanged += (_, _) => Post(Reselect);
        ReloadSessions();
    }

    private void Post(Action a) => _ui.BeginInvoke(a);

    // ---------- sessions ----------

    private void ReloadSessions()
    {
        if (_manager == null) return;
        foreach (var unhook in _unhooks.Values) unhook();
        _unhooks.Clear();
        _sessions.Clear();
        try { _sessions.AddRange(_manager.GetSessions()); }
        catch (Exception ex) { Log.Write("GetSessions: " + ex.Message); }
        foreach (var s in _sessions) Hook(s);
        Reselect();
    }

    private void Hook(Session s)
    {
        TypedEventHandler<Session, MediaPropertiesChangedEventArgs> props = (_, _) => Post(() => OnPropertiesEvent(s));
        TypedEventHandler<Session, PlaybackInfoChangedEventArgs> playback = (_, _) => Post(() => OnPlaybackEvent(s));
        TypedEventHandler<Session, TimelinePropertiesChangedEventArgs> timeline = (_, _) => Post(() => OnTimelineEvent(s));
        try
        {
            s.MediaPropertiesChanged += props;
            s.PlaybackInfoChanged += playback;
            s.TimelinePropertiesChanged += timeline;
        }
        catch (Exception ex) { Log.Write("Hook: " + ex.Message); }

        _unhooks[s] = () =>
        {
            try
            {
                s.MediaPropertiesChanged -= props;
                s.PlaybackInfoChanged -= playback;
                s.TimelinePropertiesChanged -= timeline;
            }
            catch { /* session already closed */ }
        };
    }

    private Session? Match(Session? s)
    {
        if (s == null) return null;
        var byRef = _sessions.FirstOrDefault(x => ReferenceEquals(x, s));
        if (byRef != null) return byRef;
        var id = SafeId(s);
        return _sessions.FirstOrDefault(x => SafeId(x) == id);
    }

    private bool IsSelected(Session s) => _selected != null && (ReferenceEquals(s, _selected) || SafeId(s) == SafeId(_selected));

    private static string SafeId(Session s)
    {
        try { return s.SourceAppUserModelId ?? ""; } catch { return ""; }
    }

    private static bool IsPlaying(Session s)
    {
        try { return s.GetPlaybackInfo().PlaybackStatus == PlaybackStatus.Playing; } catch { return false; }
    }

    /// <summary>Picks the displayed session: the one pinned by the user, otherwise the one playing.</summary>
    private void Reselect()
    {
        var selected = Match(_selected);
        Session? system = null;
        try { system = Match(_manager?.GetCurrentSession()); } catch { }

        Session? pick;
        if (selected != null && (_pinned || IsPlaying(selected)))
            pick = selected;
        else
            pick = (system != null && IsPlaying(system) ? system : null)
                   ?? _sessions.FirstOrDefault(IsPlaying)
                   ?? selected
                   ?? system
                   ?? _sessions.FirstOrDefault();

        if (pick == null) _pinned = false;
        SetSelected(pick);
    }

    private void SetSelected(Session? s)
    {
        bool same = s != null && _selected != null && (ReferenceEquals(s, _selected) || SafeId(s) == SafeId(_selected));
        _selected = s;
        if (s == null)
        {
            _trackKey = null;
            _cover = null;
            _accent = null;
            Current = null;
            Changed?.Invoke(null, false);
            return;
        }
        if (same && _trackKey != null) Publish(false);
        else LoadProperties(s);
    }

    private void OnPropertiesEvent(Session s)
    {
        if (IsSelected(s)) LoadProperties(_selected!);
    }

    private void OnPlaybackEvent(Session s)
    {
        if (!IsSelected(s) && IsPlaying(s)) _pinned = false; // newly playing media takes over the island
        Reselect();
    }

    private void OnTimelineEvent(Session s)
    {
        if (IsSelected(s)) Publish(false);
    }

    // ---------- reading ----------

    private async void LoadProperties(Session s)
    {
        int version = ++_propsVersion;
        GlobalSystemMediaTransportControlsSessionMediaProperties? mp = null;
        try { mp = await s.TryGetMediaPropertiesAsync(); }
        catch (Exception ex) { Log.Write("TryGetMediaProperties: " + ex.Message); }
        if (version != _propsVersion || !IsSelected(s)) return;

        _title = mp?.Title ?? "";
        _artist = mp?.Artist ?? "";
        if (string.IsNullOrWhiteSpace(_artist)) _artist = mp?.AlbumArtist ?? "";
        _album = mp?.AlbumTitle ?? "";

        string key = $"{SafeId(s)}|{_title}|{_artist}|{_album}";
        bool trackChanged = key != _trackKey;
        _trackKey = key;
        if (trackChanged)
        {
            _cover = null;
            _accent = null;
        }

        Publish(trackChanged && !string.IsNullOrWhiteSpace(_title));

        var thumb = mp?.Thumbnail;
        if (thumb != null && (_cover == null || trackChanged))
        {
            var img = await ImageHelpers.LoadAsync(thumb, 320);
            if (version != _propsVersion || !IsSelected(s)) return;
            if (img != null)
            {
                _cover = img;
                _accent = ImageHelpers.ComputeAccent(img);
                Publish(false);
            }
        }
    }

    private void Publish(bool trackChanged)
    {
        var s = _selected;
        if (s == null) return;

        var st = new MediaState
        {
            SourceAppId = SafeId(s),
            Title = _title,
            Artist = _artist,
            Album = _album,
            Cover = _cover,
            Accent = _accent,
            SessionCount = _sessions.Count,
            SessionIndex = Math.Max(0, _sessions.FindIndex(x => IsSelected(x))),
            PositionTimestamp = DateTimeOffset.Now,
        };

        try
        {
            var pb = s.GetPlaybackInfo();
            var c = pb.Controls;
            st.IsPlaying = pb.PlaybackStatus == PlaybackStatus.Playing;
            st.Rate = pb.PlaybackRate is double r && r > 0 ? r : 1;
            st.CanPlayPause = c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled;
            st.CanNext = c.IsNextEnabled;
            st.CanPrevious = c.IsPreviousEnabled;
            st.CanSeek = c.IsPlaybackPositionEnabled;
            st.CanShuffle = c.IsShuffleEnabled;
            st.CanRepeat = c.IsRepeatEnabled;
            st.Shuffle = pb.IsShuffleActive ?? false;
            st.Repeat = pb.AutoRepeatMode ?? RepeatMode.None;
        }
        catch (Exception ex) { Log.Write("GetPlaybackInfo: " + ex.Message); }

        try
        {
            var tl = s.GetTimelineProperties();
            _startTime = tl.StartTime;
            st.Duration = tl.EndTime - tl.StartTime;
            st.Position = tl.Position - tl.StartTime;
            var updated = tl.LastUpdatedTime;
            if (updated.Year > 2000 && updated <= DateTimeOffset.Now) st.PositionTimestamp = updated;
        }
        catch (Exception ex) { Log.Write("GetTimelineProperties: " + ex.Message); }

        Current = st;
        Changed?.Invoke(st, trackChanged);
    }

    // ---------- controls ----------

    private async void Run(Func<Session, IAsyncOperation<bool>> action)
    {
        var s = _selected;
        if (s == null) return;
        try { await action(s); }
        catch (Exception ex) { Log.Write("Media command: " + ex.Message); }
    }

    public void TogglePlayPause()
    {
        var s = _selected;
        if (s == null) return;
        Run(x =>
        {
            var pb = x.GetPlaybackInfo();
            if (pb.Controls.IsPlayPauseToggleEnabled) return x.TryTogglePlayPauseAsync();
            return pb.PlaybackStatus == PlaybackStatus.Playing ? x.TryPauseAsync() : x.TryPlayAsync();
        });
    }

    public void Next() => Run(x => x.TrySkipNextAsync());

    public void Previous() => Run(x => x.TrySkipPreviousAsync());

    public void Seek(TimeSpan position) => Run(x => x.TryChangePlaybackPositionAsync((_startTime + position).Ticks));

    public void ToggleShuffle()
    {
        bool next = !(Current?.Shuffle ?? false);
        Run(x => x.TryChangeShuffleActiveAsync(next));
    }

    public void CycleRepeat()
    {
        var next = (Current?.Repeat ?? RepeatMode.None) switch
        {
            RepeatMode.None => RepeatMode.List,
            RepeatMode.List => RepeatMode.Track,
            _ => RepeatMode.None,
        };
        Run(x => x.TryChangeAutoRepeatModeAsync(next));
    }

    /// <summary>Cycles through the open media sources (Spotify, browser...).</summary>
    public void SwitchSession(int delta)
    {
        if (_sessions.Count < 2) return;
        int idx = Math.Max(0, _sessions.FindIndex(x => IsSelected(x)));
        int next = ((idx + delta) % _sessions.Count + _sessions.Count) % _sessions.Count;
        _pinned = true;
        _trackKey = null;
        SetSelected(_sessions[next]);
    }
}
