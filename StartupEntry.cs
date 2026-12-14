using System.IO;
using Microsoft.Win32;

namespace Ilot;

// The "launch with Windows" registry entry of the current user.
public static class StartupEntry
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Enabled
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Ilot") != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("Ilot", $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue("Ilot", false);
        }
    }

    // An installed copy takes over the entry left by another one (dev build, old folder).
    public static void Repair()
    {
        if (Enabled && File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"))) Enabled = true;
    }
}
