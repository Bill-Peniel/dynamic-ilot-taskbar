using Ilot.Core;

namespace Ilot.Tests;

public class BatteryAlertsTests
{
    readonly BatteryAlerts _a = new();

    [Fact]
    public void First_reading_is_silent() => Assert.Equal(BatteryAlert.None, _a.Update(80, true));

    [Fact]
    public void Reports_each_power_change_once()
    {
        _a.Update(80, true);
        Assert.Equal(BatteryAlert.Unplugged, _a.Update(80, false));
        Assert.Equal(BatteryAlert.None, _a.Update(79, false));
        Assert.Equal(BatteryAlert.PluggedIn, _a.Update(79, true));
    }

    [Fact]
    public void Warns_once_per_discharge_when_low()
    {
        Assert.Equal(BatteryAlert.None, _a.Update(21, false));
        Assert.Equal(BatteryAlert.Low, _a.Update(20, false));
        Assert.Equal(BatteryAlert.None, _a.Update(19, false));
        _a.Update(19, true);
        Assert.Equal(BatteryAlert.Low, _a.Update(19, false)); // wins over "unplugged"
    }

    [Fact]
    public void Enabling_it_raises_no_stale_power_alert()
    {
        _a.Update(80, true);
        Assert.Equal(BatteryAlert.None, _a.Update(80, false, enabled: false));
        Assert.Equal(BatteryAlert.None, _a.Update(80, false));
    }
}
