using System;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services;

/// <summary>Windows master volume via Core Audio.</summary>
public sealed class VolumeService
{
    private static readonly Guid IidAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private IMMDeviceEnumerator? _enumerator;
    private IAudioEndpointVolume? _endpoint;
    private DateTime _endpointTime;
    private Guid _context = Guid.Empty;

    private IAudioEndpointVolume? Endpoint
    {
        get
        {
            // Refresh periodically to follow default device changes (headphones, speakers...).
            if (_endpoint != null && DateTime.UtcNow - _endpointTime < TimeSpan.FromSeconds(3)) return _endpoint;
            try
            {
                _enumerator ??= (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                _enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device);
                var iid = IidAudioEndpointVolume;
                device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var obj);
                _endpoint = obj as IAudioEndpointVolume;
            }
            catch
            {
                _endpoint = null;
            }
            _endpointTime = DateTime.UtcNow;
            return _endpoint;
        }
    }

    public double? GetLevel()
    {
        try
        {
            var ep = Endpoint;
            if (ep == null) return null;
            ep.GetMasterVolumeLevelScalar(out float v);
            return v;
        }
        catch { return null; }
    }

    public void SetLevel(double level)
    {
        try
        {
            var ep = Endpoint;
            if (ep == null) return;
            level = Math.Clamp(level, 0, 1);
            ep.SetMasterVolumeLevelScalar((float)level, ref _context);
            if (level > 0) ep.SetMute(false, ref _context);
        }
        catch { }
    }

    public bool GetMute()
    {
        try
        {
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
            var ep = Endpoint;
            if (ep == null) return;
            ep.GetMute(out bool m);
            ep.SetMute(!m, ref _context);
        }
        catch { }
    }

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
}
