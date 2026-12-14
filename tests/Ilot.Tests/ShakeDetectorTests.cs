using Ilot.Services;

namespace Ilot.Tests;

public class ShakeDetectorTests
{
    // Swings left and right; returns how many shakes were seen.
    static int Swing(ShakeDetector d, int width, int legMs, int legs, long start = 0)
    {
        int seen = 0;
        for (int leg = 0; leg < legs; leg++)
            for (int i = 1; i <= 10; i++)
            {
                int x = leg % 2 == 0 ? width * i / 10 : width - width * i / 10;
                if (d.Feed(x, 0, start + leg * legMs + i * legMs / 10)) seen++;
            }
        return seen;
    }

    [Fact]
    public void Quick_swings_are_one_shake() => Assert.Equal(1, Swing(new(1), 200, 80, 10));

    [Fact]
    public void Slow_swings_are_not() => Assert.Equal(0, Swing(new(1), 200, 400, 12));

    [Fact]
    public void Tiny_swings_are_not() => Assert.Equal(0, Swing(new(1), 30, 50, 20));

    [Fact]
    public void A_straight_move_is_not() => Assert.Equal(0, Swing(new(1), 1500, 300, 1));

    [Fact]
    public void Stroke_follows_the_screen_scale() => Assert.Equal(0, Swing(new(2), 80, 80, 10));

    [Fact]
    public void Can_shake_again_after_a_pause()
    {
        var d = new ShakeDetector(1);
        Assert.Equal(1, Swing(d, 200, 80, 10));
        Assert.Equal(1, Swing(d, 200, 80, 10, start: 5000));
    }
}
