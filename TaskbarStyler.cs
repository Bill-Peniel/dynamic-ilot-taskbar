using System.Windows.Automation;
using System.Windows.Threading;

namespace Ilot;

// Clips the real Windows taskbar, makes it translucent and puts our backdrop behind it.
public class TaskbarStyler : IDisposable
{
    const int Inset = 3;

    readonly Settings _settings;
    readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    readonly CancellationTokenSource _cts = new();
    BackdropWindow? _backdrop;
    BarWidgets? _widgets;

    volatile int[]? _bounds; // icons left, icons right, tray left (screen pixels)
    IntPtr _bar;
    double _left, _right, _alpha = 1;
    DateTime _trayUntil;
    (int, int, int, int, int, int, (int, int, int, int)) _appliedRegion;
    byte _appliedAlpha = 255;
    (int, int, int, int) _appliedPos;
    bool _active;
    bool _ticking, _autoHide;
    DateTime _autoHideChecked, _movingUntil;
    int _lastTop;
    int _failures;

    public TaskbarStyler(Settings settings)
    {
        _settings = settings;
        _timer.Tick += (_, _) => SafeTick();
        Task.Run(() => TrackIconsAsync(_cts.Token));
        ApplySettings();
    }

    public void ApplySettings()
    {
        if (!_settings.BarEnabled) { Deactivate(); return; }
        _backdrop ??= new BackdropWindow();
        _backdrop.ApplyStyle(_settings);
        if (_widgets == null)
        {
            _widgets = new BarWidgets(_settings);
            _widgets.TrayRequested += () => _trayUntil = DateTime.Now.AddSeconds(5);
        }
        _widgets.ApplySettings();
        _appliedRegion = default;
        _failures = 0;
        _timer.Start();
    }

    void SafeTick()
    {
        if (_ticking || !_timer.IsEnabled) return;
        _ticking = true;
        try { Tick(); _failures = 0; }
        catch (Exception e)
        {
            Log.Write(e);
            // Persistent failure: give the normal taskbar back rather than leave it half styled.
            if (++_failures >= 20) { _timer.Stop(); Deactivate(); }
        }
        finally { _ticking = false; }
    }

    void Tick()
    {
        _timer.Interval = TimeSpan.FromMilliseconds(120);
        if (!_settings.BarEnabled || _bounds is not { } b) return;

        var bar = Native.FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero || !Native.GetWindowRect(bar, out var r) || r.Height <= 0) return;
        if (bar != _bar) // first run, or Explorer restarted
        {
            _bar = bar;
            _active = false;
        }
        // An auto-hidden bar slides in 200 ms: follow it closely so it is styled during the slide too.
        var now = DateTime.Now;
        if (now - _autoHideChecked > TimeSpan.FromSeconds(2)) { _autoHide = Native.IsTaskbarAutoHide(); _autoHideChecked = now; }
        if (r.Top != _lastTop) { _lastTop = r.Top; _movingUntil = now.AddMilliseconds(400); }
        if (_autoHide) _timer.Interval = TimeSpan.FromMilliseconds(now < _movingUntil ? 10 : 25);

        double scale = Native.GetDpiForWindow(bar) / 96.0;
        double pad = _settings.BarPadding * scale;
        double leftW = (_widgets?.LeftWidth ?? 0) * scale, rightW = (_widgets?.RightWidth ?? 0) * scale;
        double targetL = Math.Max(r.Left, b[0] - (leftW > 0 ? leftW : pad)) - r.Left;
        double targetR = Math.Min(r.Right, b[1] + (rightW > 0 ? rightW : pad)) - r.Left;
        if (!_active) { _left = 0; _right = r.Width; _appliedRegion = default; _appliedAlpha = 0; _appliedPos = default; _active = true; }

        Native.GetCursorPos(out var p);
        bool inBar = p.Y >= r.Top && p.Y < r.Bottom;
        bool hover = inBar && p.X >= r.Left + _left && p.X <= r.Left + _right;

        bool tray = _settings.Tray == TrayMode.Always;
        if (_settings.Tray == TrayMode.Hover)
        {
            var until = DateTime.Now.AddMilliseconds(900);
            if (inBar && p.X >= b[2] && until > _trayUntil) _trayUntil = until;
        }
        tray |= DateTime.Now < _trayUntil;

        // Ease towards the target; run at ~60 fps only while something moves.
        double targetAlpha = Math.Min(1, _settings.BarOpacity + (hover && _settings.BarHover ? 0.22 : 0));
        _left = Ease(_left, targetL, 0.5);
        _right = Ease(_right, targetR, 0.5);
        _alpha = Ease(_alpha, targetAlpha, 0.01);
        if (_left != targetL || _right != targetR || _alpha != targetAlpha) Faster(16);

        int trayL = tray ? Math.Max((int)_right + 4, b[2] - (int)pad - r.Left) : -1;
        // Our own icons sit between the pill edges and the real icons.
        double barL = Math.Min(_left + leftW, _right), barR = Math.Max(_right - rightW, barL);
        int screenH = Native.GetSystemMetrics(1);
        bool slidOut = r.Top >= screenH - 4; // auto-hidden, 2 px left on screen
        bool sliding = !slidOut && r.Top > screenH - r.Height;
        bool armed = slidOut && inBar; // mouse on the bottom edge: the bar is about to slide in
        bool overIcons = hover && !slidOut && (p.X < r.Left + barL || p.X >= r.Left + barR);

        // Bits of the real taskbar kept outside the pill to catch the mouse:
        int x = p.X - r.Left, y = p.Y - r.Top;
        (int, int, int, int) keep =
            armed ? (x - 5, 1, x + 6, 2)             // a speck under the cursor
            : slidOut ? (0, 1, r.Width, 2)           // the whole bottom line of the screen
            : overIcons ? (x - 1, y - 1, x + 2, y + 2) // else Windows thinks the mouse left and hides the bar
            : default;
        // Explorer answers nobody while it slides the bar in, so a call would freeze us until the end.
        // Everything is prepared beforehand, in the armed state.
        if (!sliding) ApplyRegion(bar, r, scale, (int)barL, (int)barR, trayL, keep);
        if (!sliding || _appliedAlpha <= 1) ApplyAlpha(bar, slidOut && !armed);
        ApplyBackdrop(bar, r, scale, (int)barL, (int)barR, trayL, slidOut);

        _widgets?.TrackMouse(overIcons ? new(p.X - r.Left, p.Y - r.Top) : null, scale);
        if (overIcons) Faster(16); // do not miss a quick click
    }

    void Faster(int ms)
    {
        if (_timer.Interval.TotalMilliseconds > ms) _timer.Interval = TimeSpan.FromMilliseconds(ms);
    }

    static double Ease(double current, double target, double epsilon)
    {
        double next = current + (target - current) * 0.2;
        return Math.Abs(next - target) < epsilon ? target : next;
    }

    void ApplyRegion(IntPtr bar, Native.RECT r, double scale, int barL, int barR, int trayL, (int L, int T, int R, int B) keep)
    {
        var wanted = ((int)_left, (int)_right, barL, barR, trayL, r.Height, keep);
        bool lost = Native.GetWindowRgnBox(bar, out _) == 0;
        if (wanted == _appliedRegion && !lost) return;
        _appliedRegion = wanted;

        int d = (int)(_settings.BarRadius * scale * 2);
        var rgn = Native.CreateRoundRectRgn((int)_left, Inset, (int)_right + 1, r.Height - Inset + 1, d, d);
        Combine(Native.CreateRectRgn(barL, 0, barR + (barR == (int)_right ? 1 : 0), r.Height), 1); // RGN_AND
        if (keep.R > keep.L) Combine(Native.CreateRectRgn(keep.L, keep.T, keep.R, keep.B), 2); // RGN_OR
        if (trayL >= 0) Combine(Native.CreateRoundRectRgn(trayL, Inset, r.Width + 1, r.Height - Inset + 1, d, d), 2);
        // On success the system owns the region.
        if (Native.SetWindowRgn(bar, rgn, true) == 0) Native.DeleteObject(rgn);

        void Combine(IntPtr other, int mode)
        {
            Native.CombineRgn(rgn, rgn, other, mode);
            Native.DeleteObject(other);
        }
    }

    void ApplyAlpha(IntPtr bar, bool hidden)
    {
        byte a = hidden ? (byte)1 : (byte)Math.Round(_alpha * 255);
        bool lost = (Native.GetWindowLongPtr(bar, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_LAYERED) == 0;
        if (a == _appliedAlpha && !lost) return;
        Native.AddExStyle(bar, Native.WS_EX_LAYERED);
        Native.SetLayeredWindowAttributes(bar, 0, a, 2);
        _appliedAlpha = a;
    }

    void ApplyBackdrop(IntPtr bar, Native.RECT r, double scale, int barL, int barR, int trayL, bool slidOut)
    {
        if (_backdrop == null || _widgets == null) return;
        if (slidOut || Native.IsPrimaryFullscreen())
        {
            if (_backdrop.IsVisible) { _backdrop.Hide(); Native.ShowWindow(_widgets.Handle, 0); }
            return;
        }
        if (!_backdrop.IsVisible) { _backdrop.Show(); Native.ShowWindow(_widgets.Handle, 8); _appliedPos = default; }

        var pos = (r.Left, r.Top, r.Width, r.Height);
        if (pos != _appliedPos || Native.GetWindow(_widgets.Handle, Native.GW_HWNDNEXT) != _backdrop.Handle)
        {
            // Z-order: taskbar, then our icons, then the background.
            Native.SetWindowPos(_widgets.Handle, bar, r.Left, r.Top, r.Width, r.Height, Native.SWP_NOACTIVATE);
            Native.SetWindowPos(_backdrop.Handle, _widgets.Handle, r.Left, r.Top, r.Width, r.Height, Native.SWP_NOACTIVATE);
            _appliedPos = pos;
        }
        _widgets.SetAlpha(_alpha);
        _widgets.Place(scale, _settings.BarRadius * scale, (int)_left, barL, barR, (int)_right, r.Height, Inset);
        _backdrop.Place(_settings.BarRadius * scale, ((int)_left, (int)_right), trayL >= 0 ? (trayL, r.Width) : null, r.Height, Inset);
    }

    // UI Automation is the only reliable source for the Windows 11 icon positions.
    async Task TrackIconsAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (_settings.BarEnabled)
            {
                try { if (ReadBounds() is { } b) _bounds = b; }
                catch (Exception) { /* Explorer busy or restarting */ }
            }
            try { await Task.Delay(700, ct); } catch (OperationCanceledException) { }
        }
    }

    static int[]? ReadBounds()
    {
        var bar = Native.FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero) return null;
        // The XAML island is not always reachable from the taskbar root, so ask its input window first.
        var isFrame = new PropertyCondition(AutomationElement.AutomationIdProperty, "TaskbarFrame");
        var frame = Native.Children(bar, "Windows.UI.Input.InputSite.WindowClass").Append(bar)
            .Select(h => AutomationElement.FromHandle(h).FindFirst(TreeScope.Element | TreeScope.Descendants, isFrame))
            .FirstOrDefault(e => e != null);
        if (frame == null) return null;

        var cache = new CacheRequest();
        cache.Add(AutomationElement.AutomationIdProperty);
        cache.Add(AutomationElement.ClassNameProperty);
        cache.Add(AutomationElement.BoundingRectangleProperty);
        double left = double.MaxValue, right = double.MinValue, tray = double.MaxValue;
        using (cache.Activate())
        {
            foreach (AutomationElement e in frame.FindAll(TreeScope.Children, Condition.TrueCondition))
            {
                var r = e.Cached.BoundingRectangle;
                if (r.IsEmpty || r.Width <= 0 || e.Cached.AutomationId == "WidgetsButton") continue;
                if (e.Cached.ClassName.StartsWith("SystemTray.")) { tray = Math.Min(tray, r.Left); continue; }
                left = Math.Min(left, r.Left);
                right = Math.Max(right, r.Right);
            }
        }
        if (tray == double.MaxValue)
        {
            var h = Native.FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null);
            tray = Native.GetWindowRect(h, out var t) ? t.Left : right;
        }
        return right > left ? [(int)left, (int)right, (int)tray] : null;
    }

    void Deactivate()
    {
        _backdrop?.Hide();
        if (_widgets != null) Native.ShowWindow(_widgets.Handle, 0);
        if (_active) Restore();
        _active = false;
    }

    // Static so it also works from the crash handler and from "--restore".
    public static void Restore()
    {
        var bar = Native.FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero) return;
        long ex = Native.GetWindowLongPtr(bar, Native.GWL_EXSTYLE).ToInt64();
        if ((ex & Native.WS_EX_LAYERED) != 0)
        {
            Native.SetLayeredWindowAttributes(bar, 0, 255, 2);
            Native.SetWindowLongPtr(bar, Native.GWL_EXSTYLE, new IntPtr(ex & ~Native.WS_EX_LAYERED));
        }
        Native.SetWindowRgn(bar, IntPtr.Zero, true);
    }

    public void Dispose()
    {
        _timer.Stop();
        _cts.Cancel();
        Deactivate();
        _backdrop?.Dispose();
        _widgets?.Dispose();
    }
}
