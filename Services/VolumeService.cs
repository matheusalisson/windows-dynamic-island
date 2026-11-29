using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services;

/// <summary>
/// Volume via Core Audio: either the volume of the app that is playing (its audio sessions
/// in the Windows volume mixer) or the Windows master volume.
/// </summary>
public sealed class VolumeService
{
    private static readonly Guid IidAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private static readonly Guid IidAudioSessionManager2 = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromSeconds(2);

    private IMMDeviceEnumerator? _enumerator;
    private IMMDevice? _device;
    private IAudioEndpointVolume? _endpoint;
    private IAudioSessionManager2? _sessionManager;
    private DateTime _deviceTime;
    private Guid _context = Guid.Empty;

    private string? _sourceAppId;
    private List<ISimpleAudioVolume> _appVolumes = new();
    private DateTime _appTime;

    /// <summary>What the controls act on. App falls back to the master volume when the app has no audio session.</summary>
    public VolumeTarget Target { get; set; } = VolumeTarget.App;

    /// <summary>True when the level and mute currently refer to the playing app, not the master volume.</summary>
    public bool IsAppVolume => Target == VolumeTarget.App && AppVolumes.Count > 0;

    /// <summary>The media source (AppUserModelId) whose volume is controlled in App mode.</summary>
    public void SetSource(string? sourceAppId)
    {
        if (string.Equals(_sourceAppId, sourceAppId, StringComparison.OrdinalIgnoreCase)) return;
        _sourceAppId = sourceAppId;
        _appTime = DateTime.MinValue; // re-match on next use
    }

    public double? GetLevel()
    {
        try
        {
            if (IsAppVolume)
            {
                AppVolumes[0].GetMasterVolume(out float a);
                return a;
            }
            var ep = Endpoint;
            if (ep == null) return null;
            ep.GetMasterVolumeLevelScalar(out float v);
            return v;
        }
        catch
        {
            _appTime = DateTime.MinValue;
            return null;
        }
    }

    public void SetLevel(double level)
    {
        level = Math.Clamp(level, 0, 1);
        try
        {
            if (IsAppVolume)
            {
                foreach (var v in AppVolumes)
                {
                    v.SetMasterVolume((float)level, ref _context);
                    if (level > 0) v.SetMute(false, ref _context);
                }
                return;
            }
            var ep = Endpoint;
            if (ep == null) return;
            ep.SetMasterVolumeLevelScalar((float)level, ref _context);
            if (level > 0) ep.SetMute(false, ref _context);
        }
        catch { _appTime = DateTime.MinValue; }
    }

    public bool GetMute()
    {
        try
        {
            if (IsAppVolume)
            {
                AppVolumes[0].GetMute(out bool am);
                return am;
            }
            var ep = Endpoint;
            if (ep == null) return false;
            ep.GetMute(out bool m);
            return m;
        }
        catch { return false; }
    }

    public void ToggleMute()
    {
        try
        {
            if (IsAppVolume)
            {
                AppVolumes[0].GetMute(out bool am);
                foreach (var v in AppVolumes) v.SetMute(!am, ref _context);
                return;
            }
            var ep = Endpoint;
            if (ep == null) return;
            ep.GetMute(out bool m);
            ep.SetMute(!m, ref _context);
        }
        catch { _appTime = DateTime.MinValue; }
    }

    // ---------- default device ----------

    private void RefreshDevice()
    {
        // Refresh periodically to follow default device changes (headphones, speakers...).
        if (_device != null && DateTime.UtcNow - _deviceTime < RefreshEvery) return;
        _deviceTime = DateTime.UtcNow;
        try
        {
            _enumerator ??= (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            _enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device);
            _device = device;

            var iid = IidAudioEndpointVolume;
            device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var ep);
            _endpoint = ep as IAudioEndpointVolume;

            iid = IidAudioSessionManager2;
            device.Activate(ref iid, 23, IntPtr.Zero, out var sm);
            _sessionManager = sm as IAudioSessionManager2;
        }
        catch
        {
            _device = null;
            _endpoint = null;
            _sessionManager = null;
        }
    }

    private IAudioEndpointVolume? Endpoint
    {
        get
        {
            RefreshDevice();
            return _endpoint;
        }
    }

    // ---------- per-app sessions ----------

    /// <summary>The volume-mixer sessions that belong to the current media source.</summary>
    private List<ISimpleAudioVolume> AppVolumes
    {
        get
        {
            if (Target != VolumeTarget.App || string.IsNullOrEmpty(_sourceAppId))
                return _appVolumes.Count == 0 ? _appVolumes : _appVolumes = new();
            if (DateTime.UtcNow - _appTime < RefreshEvery) return _appVolumes;
            _appTime = DateTime.UtcNow;
            _appVolumes = FindAppSessions(_sourceAppId);
            return _appVolumes;
        }
    }

    private List<ISimpleAudioVolume> FindAppSessions(string sourceAppId)
    {
        var found = new List<ISimpleAudioVolume>();
        RefreshDevice();
        var manager = _sessionManager;
        if (manager == null) return found;

        // Desktop apps: match by process name (chrome, Spotify...).
        // Store apps: match by package name, which appears in the session identifier / exe path.
        string process = SourceAppResolver.ProcessName(sourceAppId);
        string? package = sourceAppId.Contains('!') ? sourceAppId.Split('!')[0].Split('_')[0] : null;

        try
        {
            manager.GetSessionEnumerator(out var sessions);
            sessions.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                sessions.GetSession(i, out var obj);
                if (obj is not IAudioSessionControl2 control || obj is not ISimpleAudioVolume volume) continue;
                if (control.IsSystemSoundsSession() == 0) continue; // S_OK = system sounds
                if (Matches(control, process, package)) found.Add(volume);
            }
        }
        catch (Exception ex) { Log.Write("Audio sessions: " + ex.Message); }
        return found;
    }

    private static bool Matches(IAudioSessionControl2 control, string process, string? package)
    {
        string id = "";
        try { control.GetSessionIdentifier(out id); } catch { }
        id ??= "";

        if (package != null && id.Contains(package, StringComparison.OrdinalIgnoreCase)) return true;
        if (process.Length > 0 && id.Contains("\\" + process + ".exe", StringComparison.OrdinalIgnoreCase)) return true;

        try
        {
            control.GetProcessId(out uint pid);
            if (pid == 0) return false;
            using var p = Process.GetProcessById((int)pid);
            if (process.Length > 0 && string.Equals(p.ProcessName, process, StringComparison.OrdinalIgnoreCase)) return true;
            if (package != null)
            {
                string? path = null;
                try { path = p.MainModule?.FileName; } catch { /* access denied */ }
                if (path != null && path.Contains(package, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        catch { /* process exited */ }
        return false;
    }

    // ---------- COM interop ----------

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float levelDb, ref Guid context);
        void SetMasterVolumeLevelScalar(float level, ref Guid context);
        void GetMasterVolumeLevel(out float levelDb);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
        void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        void GetChannelVolumeLevel(uint channel, out float levelDb);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        // IAudioSessionManager
        void GetAudioSessionControl(IntPtr sessionGuid, uint flags, out IntPtr control);
        void GetSimpleAudioVolume(IntPtr sessionGuid, uint flags, out IntPtr volume);
        // IAudioSessionManager2
        void GetSessionEnumerator(out IAudioSessionEnumerator sessions);
        void RegisterSessionNotification(IntPtr notification);
        void UnregisterSessionNotification(IntPtr notification);
        void RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr notification);
        void UnregisterDuckNotification(IntPtr notification);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        void GetCount(out int count);
        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // IAudioSessionControl
        void GetState(out int state);
        void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        void GetGroupingParam(out Guid grouping);
        void SetGroupingParam(ref Guid grouping, ref Guid context);
        void RegisterAudioSessionNotification(IntPtr notification);
        void UnregisterAudioSessionNotification(IntPtr notification);
        // IAudioSessionControl2
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
        void SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid context);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
