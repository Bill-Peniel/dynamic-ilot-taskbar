using Ilot.Core;

namespace Ilot.Tests;

public class CountdownTests
{
    static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0);
    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    readonly Countdown _c = new();

    [Fact]
    public void Idle_has_no_remaining_time_and_never_expires()
    {
        _c.TogglePause(T0);
        _c.Add(Min(1));
        Assert.Null(_c.Remaining(T0));
        Assert.False(_c.IsPaused);
        Assert.False(_c.Expire(T0));
    }

    [Fact]
    public void Expires_exactly_once()
    {
        _c.Start(Min(5), T0);
        Assert.False(_c.Expire(T0 + Min(4.99)));
        Assert.True(_c.Expire(T0 + Min(5)));
        Assert.False(_c.Expire(T0 + Min(6)));
        Assert.Null(_c.Remaining(T0 + Min(6)));
    }

    [Fact]
    public void Pause_freezes_the_time_left()
    {
        _c.Start(Min(5), T0);
        _c.TogglePause(T0 + Min(2));
        Assert.True(_c.IsPaused);
        Assert.Equal(Min(3), _c.Remaining(T0 + Min(60)));
        Assert.False(_c.Expire(T0 + Min(60)));

        _c.TogglePause(T0 + Min(60));
        Assert.Equal(Min(2), _c.Remaining(T0 + Min(61)));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Adds_time_running_or_paused(bool paused)
    {
        _c.Start(Min(5), T0);
        if (paused) _c.TogglePause(T0);
        _c.Add(Min(1));
        Assert.Equal(Min(6), _c.Remaining(T0));
    }

    [Fact]
    public void Starting_again_leaves_the_pause()
    {
        _c.Start(Min(5), T0);
        _c.TogglePause(T0);
        _c.Start(Min(10), T0);
        Assert.False(_c.IsPaused);
        Assert.Equal(Min(10), _c.Remaining(T0));
    }
}
