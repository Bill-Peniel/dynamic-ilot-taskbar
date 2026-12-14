namespace Ilot.Core;

// The island's timer, without any clock of its own: callers pass the current time.
public class Countdown
{
    DateTime? _end;
    TimeSpan? _paused;

    public bool IsPaused => _paused != null;

    public TimeSpan? Remaining(DateTime now) => _paused ?? (_end is { } end ? end - now : null);

    public void Start(TimeSpan duration, DateTime now) => (_end, _paused) = (now + duration, null);

    public void Stop() => (_end, _paused) = (null, null);

    public void TogglePause(DateTime now)
    {
        if (_paused is { } left) (_end, _paused) = (now + left, null);
        else if (_end is { } end) (_end, _paused) = (null, end - now);
    }

    public void Add(TimeSpan extra)
    {
        if (_paused != null) _paused += extra;
        else _end += extra;
    }

    // True once, when the time is up.
    public bool Expire(DateTime now)
    {
        if (_end is not { } end || end > now) return false;
        Stop();
        return true;
    }
}
