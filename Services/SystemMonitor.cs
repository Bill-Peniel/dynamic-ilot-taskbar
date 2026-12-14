using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Ilot.Services;

// Percentages in [0,100]; null when the value is not available.
public record SystemSample(
    double? Cpu, double RamUsedGb, double RamTotalGb, double? Gpu,
    double DiskUsedGb, double DiskTotalGb, double DownBytes, double UpBytes);

public sealed class SystemMonitor : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct CounterItem
    {
        [FieldOffset(0)] public IntPtr Name;
        [FieldOffset(8)] public uint Status;
        [FieldOffset(16)] public double Value;
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice d, uint flags);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string? source, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);

    readonly IntPtr _query, _gpu;
    long _idle, _total;
    Dictionary<string, (long Down, long Up)> _traffic = [];
    long _trafficAt;

    public static string CpuName { get; } = ReadCpuName();
    public static string GpuName { get; } = ReadGpuName();

    public SystemMonitor()
    {
        if (PdhOpenQuery(null, 0, out _query) != 0) return;
        if (PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _gpu) != 0) _gpu = 0;
    }

    // Rates need two samples: the first call returns null for CPU and GPU.
    public SystemSample Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out long idle, out long kernel, out long user)) // kernel time includes idle
        {
            long total = kernel + user;
            if (_total != 0 && total > _total) cpu = Math.Clamp(100.0 * (1 - (double)(idle - _idle) / (total - _total)), 0, 100);
            (_idle, _total) = (idle, total);
        }
        var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref m);
        const double gb = 1024.0 * 1024 * 1024;
        var (diskUsed, diskTotal) = ReadDisk();
        var (down, up) = ReadNetwork();
        return new(cpu, (m.TotalPhys - m.AvailPhys) / gb, m.TotalPhys / gb, ReadGpu(), diskUsed / gb, diskTotal / gb, down, up);
    }

    // The Windows drive.
    static (double Used, double Total) ReadDisk()
    {
        try
        {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            return (d.TotalSize - d.TotalFreeSpace, d.TotalSize);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (0, 0); }
    }

    // Bytes per second of the busiest connected adapter: a sum would count virtual adapters twice.
    (double Down, double Up) ReadNetwork()
    {
        long now = Environment.TickCount64;
        var traffic = new Dictionary<string, (long Down, long Up)>();
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback
                    || n.GetIPProperties().GatewayAddresses.Count == 0) continue;
                var s = n.GetIPStatistics();
                traffic[n.Id] = (s.BytesReceived, s.BytesSent);
            }
        }
        catch (NetworkInformationException) { } // adapter removed meanwhile

        double seconds = (now - _trafficAt) / 1000.0;
        (double Down, double Up) best = (0, 0);
        foreach (var (id, t) in traffic)
        {
            if (seconds <= 0 || !_traffic.TryGetValue(id, out var old)) continue;
            var rate = (Down: Math.Max(0, (t.Down - old.Down) / seconds), Up: Math.Max(0, (t.Up - old.Up) / seconds));
            if (rate.Down + rate.Up > best.Down + best.Up) best = rate;
        }
        (_traffic, _trafficAt) = (traffic, now);
        return best;
    }

    // Like Task Manager: sum the processes on each engine, then keep the busiest engine.
    double? ReadGpu()
    {
        if (_gpu == 0 || PdhCollectQueryData(_query) != 0) return null;
        uint size = 0;
        PdhGetFormattedCounterArray(_gpu, 0x200, ref size, out _, 0); // PDH_FMT_DOUBLE
        if (size == 0) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(_gpu, 0x200, ref size, out uint count, buffer) != 0) return null;
            var engines = new Dictionary<string, double>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + i * 24);
                if (item.Status > 1) continue; // neither valid nor new data
                // "pid_123_luid_..._eng_0_engtype_3D": drop the process part.
                var name = Marshal.PtrToStringUni(item.Name) ?? "";
                int at = name.IndexOf("luid", StringComparison.Ordinal);
                var key = at < 0 ? name : name[at..];
                engines[key] = engines.GetValueOrDefault(key) + item.Value;
            }
            return engines.Count == 0 ? null : Math.Clamp(engines.Values.Max(), 0, 100);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    static string ReadCpuName()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        return Clean(k?.GetValue("ProcessorNameString") as string ?? "");
    }

    static string ReadGpuName()
    {
        var d = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
            if ((d.Flags & 4) != 0) return Clean(d.Description); // primary device
        return "";
    }

    static string Clean(string name)
    {
        name = name.Replace("(R)", "").Replace("(TM)", "").Replace(" CPU", "");
        int at = name.IndexOf('@');
        if (at > 0) name = name[..at];
        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public void Dispose() { if (_query != 0) PdhCloseQuery(_query); }
}
