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
}
