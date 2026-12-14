namespace Ilot.Services;

// Recognises a quick back-and-forth of the mouse from successive cursor positions.
public class ShakeDetector(double scale)
{
    const int Reversals = 5, WindowMs = 900, CooldownMs = 1000;

    readonly double _stroke = 50 * scale; // shortest swing that counts
    readonly Axis _x = new(), _y = new();
    long _ignoreUntil;

    public bool Feed(int x, int y, long now)
    {
        if (now < _ignoreUntil) return false;
        if (!_x.Feed(x, now, _stroke) && !_y.Feed(y, now, _stroke)) return false;
        Reset();
        _ignoreUntil = now + CooldownMs;
        return true;
    }

    public void Reset() { _x.Reset(); _y.Reset(); }

    class Axis
    {
        readonly Queue<long> _turns = new();
        int? _start;
        int _far, _direction;

        public void Reset() { _turns.Clear(); _start = null; _direction = 0; }

        public bool Feed(int v, long now, double stroke)
        {
            if (_start == null) { _start = _far = v; return false; }
            if (_direction == 0) _direction = Math.Sign(v - _start.Value);
            if (_direction == 0) return false;

            if ((v - _far) * _direction >= 0) { _far = v; return false; }
            if (Math.Abs(v - _far) < stroke / 4) return false; // hand jitter, not a turn

            bool wide = Math.Abs(_far - _start.Value) >= stroke;
            (_start, _far, _direction) = (_far, v, -_direction);
            if (!wide) { _turns.Clear(); return false; }
            _turns.Enqueue(now);
            while (_turns.Count > 0 && now - _turns.Peek() > WindowMs) _turns.Dequeue();
            return _turns.Count >= Reversals;
        }
    }
}
