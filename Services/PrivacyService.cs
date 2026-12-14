using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Ilot.Services;

// Which app uses the camera or the microphone, from the records behind Windows' own privacy settings.
public class PrivacyService
{
    const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    public string? Camera { get; private set; }
    public string? Microphone { get; private set; }

    public void Poll() => (Camera, Microphone) = (Find("webcam"), Find("microphone"));

    static string? Find(string device)
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root + device);
        if (root == null) return null;
        foreach (var name in root.GetSubKeyNames())
            if (name != "NonPackaged" && InUse(root, name)) return PackageName(name);

        using var desktop = root.OpenSubKey("NonPackaged");
        foreach (var name in desktop?.GetSubKeyNames() ?? [])
        {
            if (!InUse(desktop!, name)) continue;
            var app = Path.GetFileNameWithoutExtension(name.Replace('#', '\\'));
            if (IsRunning(app)) return app; // a crashed app leaves its record open
        }
        return null;
    }

    static bool InUse(RegistryKey parent, string name)
    {
        using var k = parent.OpenSubKey(name);
        return k?.GetValue("LastUsedTimeStart") is long and > 0 && k.GetValue("LastUsedTimeStop") is 0L;
    }

    static bool IsRunning(string app)
    {
        var found = Process.GetProcessesByName(app);
        foreach (var p in found) p.Dispose();
        return found.Length > 0;
    }

    // "Microsoft.WindowsCamera_8wekyb3d8bbwe" gives "WindowsCamera".
    public static string PackageName(string family)
    {
        var name = family.Split('_')[0];
        return name[(name.LastIndexOf('.') + 1)..];
    }
}
