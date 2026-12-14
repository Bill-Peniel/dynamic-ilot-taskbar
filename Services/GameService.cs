using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Ilot.Services;

public record GameInfo(string Name, DateTime Since);

public class GameService
{
    static readonly string[] GameFolders = [@"\steamapps\common\", @"\Epic Games\", @"\Riot Games\", @"\XboxGames\", @"\GOG Games\"];
    static readonly string[] NotGames = ["launcher", "crash", "setup", "unins", "riotclient", "epicwebhelper"];

    readonly HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);
    uint _pid, _lastForeground;
    DateTime _knownAt;

    public GameInfo? Current { get; private set; }

    // Returns true when the current game changed.
    public bool Poll()
    {
        var before = Current;
        if (Current != null && !IsAlive(_pid)) Current = null;

        var window = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(window, out uint pid);
        if (pid != 0 && pid != _pid && pid != _lastForeground && Native.ProcessPath(pid) is { } path && IsGame(path, window))
        {
            Current = new(DisplayName(path), StartTime(pid));
            _pid = pid;
        }
        _lastForeground = pid;
        if (Current == null) _pid = 0;
        return before != Current;
    }

    bool IsGame(string path, IntPtr window)
    {
        var file = Path.GetFileNameWithoutExtension(path);
        if (NotGames.Any(n => file.Contains(n, StringComparison.OrdinalIgnoreCase))) return false;
        // Java is shared by Minecraft and every other Java app.
        if (file.Equals("javaw", StringComparison.OrdinalIgnoreCase))
            return Native.WindowTitle(window).StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase);
        if (GameFolders.Any(f => path.Contains(f, StringComparison.OrdinalIgnoreCase))) return true;
        LoadKnown();
        return _known.Contains(path);
    }

    // Windows' own game list, filled by the Game Bar.
    void LoadKnown()
    {
        if (DateTime.Now - _knownAt < TimeSpan.FromMinutes(5)) return;
        _knownAt = DateTime.Now;
        _known.Clear();
        using var root = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
        foreach (var name in root?.GetSubKeyNames() ?? [])
        {
            using var k = root!.OpenSubKey(name);
            if (k?.GetValue("MatchedExeFullPath") is string { Length: > 0 } exe) _known.Add(exe);
        }
    }

    static string DisplayName(string path)
    {
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            if (!string.IsNullOrWhiteSpace(v.ProductName) && v.ProductName.Length < 40) return v.ProductName.Trim();
        }
        catch (IOException) { }
        return Path.GetFileNameWithoutExtension(path);
    }

    static DateTime StartTime(uint pid)
    {
        try { using var p = Process.GetProcessById((int)pid); return p.StartTime; }
        catch (Exception) { return DateTime.Now; } // protected process
    }

    static bool IsAlive(uint pid)
    {
        try { using var p = Process.GetProcessById((int)pid); return true; }
        catch (ArgumentException) { return false; }
    }
}
