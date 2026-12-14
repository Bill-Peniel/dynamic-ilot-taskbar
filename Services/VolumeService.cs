using System.Runtime.InteropServices;

namespace Ilot.Services;

public class VolumeService
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    // Only the slots up to GetMute matter; order must match the native vtable.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr n);
        void UnregisterControlChangeNotify(IntPtr n);
        void GetChannelCount(out uint n);
        void SetMasterVolumeLevel(float v, IntPtr ctx);
        void SetMasterVolumeLevelScalar(float v, IntPtr ctx);
        void GetMasterVolumeLevel(out float v);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        void SetChannelVolumeLevel(uint ch, float v, IntPtr ctx);
        void SetChannelVolumeLevelScalar(uint ch, float v, IntPtr ctx);
        void GetChannelVolumeLevel(uint ch, out float v);
        void GetChannelVolumeLevelScalar(uint ch, out float v);
        void SetMute(bool m, IntPtr ctx);
        [PreserveSig] int GetMute(out bool m);
    }

    IAudioEndpointVolume? _endpoint;
    int _polls;
    (int Level, bool Muted)? _last;

    public int Level => _last?.Level ?? 0;
    public bool Muted => _last?.Muted ?? false;
    public event Action<int, bool>? Changed;

    public static string Glyph(int level, bool muted) =>
        muted || level == 0 ? "\uE74F" : level < 34 ? "\uE993" : level < 67 ? "\uE994" : "\uE995";

    public void Poll()
    {
        // Reopen regularly so a change of output device is picked up.
        if (_endpoint == null || ++_polls % 20 == 0)
        {
            var previous = _endpoint;
            _endpoint = Open();
            if (previous != null) Marshal.ReleaseComObject(previous);
        }
        if (_endpoint == null || _endpoint.GetMasterVolumeLevelScalar(out float v) != 0 || _endpoint.GetMute(out bool muted) != 0)
        {
            _endpoint = null;
            _last = null;
            return;
        }
        var now = ((int)Math.Round(v * 100), muted);
        if (_last != null && _last != now) Changed?.Invoke(now.Item1, muted);
        _last = now;
    }

    static IAudioEndpointVolume? Open()
    {
        var enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out var device) != 0) return null;
            var iid = typeof(IAudioEndpointVolume).GUID;
            int hr = device.Activate(ref iid, 23, IntPtr.Zero, out var o);
            Marshal.ReleaseComObject(device);
            return hr == 0 ? (IAudioEndpointVolume)o : null;
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }
}
