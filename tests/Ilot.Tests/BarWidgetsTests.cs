namespace Ilot.Tests;

public class BarWidgetsTests
{
    static (List<BarItem> Left, List<BarItem> Right) Split(BarSide side, params BarItem[] items) =>
        BarWidgets.Split(new Settings { BarSide = side, BarItems = [.. items] });

    [Fact]
    public void Icons_keep_the_display_order()
    {
        var (left, right) = Split(BarSide.Right, BarItem.Clock, BarItem.Network);
        Assert.Empty(left);
        Assert.Equal([BarItem.Network, BarItem.Clock], right);
    }

    [Fact]
    public void Both_sides_put_the_clock_alone()
    {
        var (left, right) = Split(BarSide.Both, BarItem.Network, BarItem.Battery, BarItem.Clock, BarItem.Date);
        Assert.Equal([BarItem.Clock, BarItem.Date], left);
        Assert.Equal([BarItem.Network, BarItem.Battery], right);
    }

    [Fact]
    public void Both_sides_share_the_icons_without_a_clock()
    {
        var (left, right) = Split(BarSide.Both, BarItem.Network, BarItem.Volume, BarItem.Battery);
        Assert.Equal((1, 2), (left.Count, right.Count));
    }
}
