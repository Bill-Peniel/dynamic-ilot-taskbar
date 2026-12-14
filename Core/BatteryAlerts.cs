namespace Ilot.Core;

public enum BatteryAlert { None, PluggedIn, Unplugged, Low }

// Decides when the battery deserves a message: power source changes, and once per discharge when low.
public class BatteryAlerts
{
    public const int LowPercent = 20;

    bool? _plugged;
    bool _lowWarned;

    // While disabled, the power source is still tracked so that enabling it raises no stale alert.
    public BatteryAlert Update(int percent, bool plugged, bool enabled = true)
    {
        bool changed = _plugged != null && _plugged != plugged;
        _plugged = plugged;
        if (plugged) _lowWarned = false;
        if (!enabled) return BatteryAlert.None;

        if (!plugged && percent <= LowPercent && !_lowWarned)
        {
            _lowWarned = true;
            return BatteryAlert.Low;
        }
        if (!changed) return BatteryAlert.None;
        return plugged ? BatteryAlert.PluggedIn : BatteryAlert.Unplugged;
    }
}
