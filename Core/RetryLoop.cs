namespace Ilot.Core;

public static class RetryLoop
{
    // Runs the step until cancelled. A failure is reported and followed by a longer pause, never by a stop.
    public static async Task RunAsync(Func<Task> step, TimeSpan period, TimeSpan afterFailure, Action<Exception> failed, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var pause = period;
            try { await step(); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception e) { failed(e); pause = afterFailure; }
            try { await Task.Delay(pause, ct); }
            catch (OperationCanceledException) { return; }
        }
    }
}
