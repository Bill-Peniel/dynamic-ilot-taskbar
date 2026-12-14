using Ilot.Core;

namespace Ilot.Tests;

public class RetryLoopTests
{
    static readonly TimeSpan Short = TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task Keeps_running_after_a_failure()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        int runs = 0, failures = 0;
        await RetryLoop.RunAsync(() =>
        {
            if (++runs == 1) throw new InvalidOperationException();
            if (runs == 3) cts.Cancel();
            return Task.CompletedTask;
        }, Short, Short, _ => failures++, cts.Token);
        Assert.Equal((3, 1), (runs, failures));
    }

    [Fact]
    public async Task Cancellation_interrupts_a_long_pause()
    {
        using var cts = new CancellationTokenSource(50);
        var loop = RetryLoop.RunAsync(() => Task.CompletedTask, TimeSpan.FromHours(1), Short, _ => { }, cts.Token);
        await loop.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
