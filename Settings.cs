using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Ilot;

public enum TrayMode { Hover, Always, Hidden }
public enum BarAnimation { None, Flow, Breathe }
public enum BarStyle { Gradient, Solid, LiquidGlass, Frosted, Neon, Aurora, Transparent }
public enum BarSide { Right, Left, Both }
public enum BarItem { HiddenIcons, Network, Volume, Battery, BatteryPercent, Clock, Date } // display order

public class Settings
{
    public bool IslandEnabled { get; set; } = true;
    public bool ShowMedia { get; set; } = true;
    public bool ShowVolume { get; set; } = true;
    public bool ShowBattery { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool ShowGames { get; set; } = true;
    public bool HideInFullscreen { get; set; } = true;
    public bool ShowCalendar { get; set; } = true;
    public bool ShowSystem { get; set; } = true;
    public bool ShakeToHide { get; set; } = true;
    public string Accent { get; set; } = "#A78BFA";

    public bool BarEnabled { get; set; } = true;
    public BarStyle BarStyle { get; set; } = BarStyle.LiquidGlass;
    public HashSet<BarItem> BarItems { get; set; } = [BarItem.Network, BarItem.Battery];
    public BarSide BarSide { get; set; } = BarSide.Right;
    public bool BarBorder { get; set; } = true;
    public string BarColor1 { get; set; } = "#7C3AED";
    public string BarColor2 { get; set; } = "#06B6D4";
    public double BarOpacity { get; set; } = 0.6;
    public double BarPadding { get; set; } = 12;
    public double BarRadius { get; set; } = 14;
    public bool BarHover { get; set; } = true;
    public BarAnimation BarAnimation { get; set; } = BarAnimation.Flow;
    public TrayMode Tray { get; set; } = TrayMode.Hover;

    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ilot", "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // An installed copy takes over the startup entry left by another one (dev build, old folder).
    public static void RepairStartupPath()
    {
        if (RunAtStartup && File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"))) RunAtStartup = true;
    }

    [JsonIgnore]
    public static bool RunAtStartup
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Ilot") != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("Ilot", $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue("Ilot", false);
        }
    }
}
