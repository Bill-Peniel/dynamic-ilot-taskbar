using Ilot.Core;

namespace Ilot.Tests;

public class BarLayoutTests
{
    // 1920x1080 screen, 48 px bar, pill from 600 to 1300 with 100 px of our icons on the right.
    static readonly BarInput Shown = new(1032, 1920, 48, 1080, 600, 1300, 0, 100, 900, -500, false);

    [Fact]
    public void Target_uses_our_icons_width_or_the_padding() =>
        Assert.Equal((688, 1300), BarLayout.Target(0, 1920, 700, 1200, 0, 100, 12));

    [Fact]
    public void Target_stays_inside_the_bar_and_is_relative_to_it() =>
        Assert.Equal((0, 1920), BarLayout.Target(100, 2020, 110, 2010, 50, 50, 12));

    [Fact]
    public void Ease_reaches_the_target()
    {
        double v = 0;
        int steps = 0;
        while (v != 100 && steps < 100) { v = BarLayout.Ease(v, 100, 0.5); steps++; }
        Assert.InRange(steps, 2, 40);
    }

    [Fact]
    public void Shown_bar_keeps_nothing_outside_the_pill()
    {
        var s = BarLayout.Compute(Shown);
        Assert.Equal((600, 1200), (s.IconsLeft, s.IconsRight));
        Assert.False(s.SlidOut || s.Sliding || s.Armed || s.OverOwnIcons);
        Assert.True(s.Keep.IsEmpty);
    }

    [Fact]
    public void Hidden_bar_keeps_its_trigger_line()
    {
        var s = BarLayout.Compute(Shown with { Top = 1078 });
        Assert.True(s.SlidOut);
        Assert.False(s.Armed);
        Assert.Equal(new Box(0, 1, 1920, 2), s.Keep);
    }

    [Fact]
    public void Touching_the_bottom_edge_arms_the_hidden_bar()
    {
        var s = BarLayout.Compute(Shown with { Top = 1078, CursorX = 900, CursorY = 1 });
        Assert.True(s.Armed);
        Assert.Equal(new Box(895, 1, 906, 2), s.Keep);
    }

    [Fact]
    public void Half_way_bar_is_sliding() => Assert.True(BarLayout.Compute(Shown with { Top = 1050 }).Sliding);

    [Theory, InlineData(1199, false), InlineData(1200, true)]
    public void Keeps_a_speck_of_bar_under_the_cursor_over_our_icons(int x, bool over)
    {
        var s = BarLayout.Compute(Shown with { CursorX = x, CursorY = 20, Hover = true });
        Assert.Equal(over, s.OverOwnIcons);
        Assert.Equal(over ? new Box(x - 1, 19, x + 2, 22) : default, s.Keep);
    }

    [Fact]
    public void Our_icons_wider_than_the_pill_do_not_invert_it()
    {
        var s = BarLayout.Compute(Shown with { LeftIcons = 900 });
        Assert.True(s.IconsLeft <= s.IconsRight);
    }
}
