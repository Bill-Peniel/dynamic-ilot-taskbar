using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Ilot.Pages;
using Ilot.Services;

namespace Ilot;

// Swiping between pages (drag, wheel, touchpad, dots) and shaking the mouse to hide the island.
public partial class IslandWindow
{
    const double PageWidth = 416, SwipeDistance = 60;

    ShelfPage _shelf = null!;
    IIslandPage[] _allPages = []; // in display order
    List<IIslandPage> _pages = []; // the enabled ones
    int _page;

    Point? _dragStart;
    bool _dragging;
    double _wheel;
    long _lastWheel, _wheelIgnoredUntil;
    bool _waitForCalm;

    ShakeDetector _shake = null!;
    bool _shaken, _leaving;

    IIslandPage CurrentPage => _pages[_page];

    void InitPages()
    {
        var pill = (Style)FindResource("Pill");
        _shelf = new ShelfPage(_settings.ShelfFiles, () => SettingsStore.Default.Save(_settings), pill);
        _allPages = [new HomePage(Home), new CalendarPage(pill, (Style)FindResource("IconPill")), new WeatherPage(), _shelf, new SystemPage()];
        foreach (var p in _allPages.Select(p => p.View))
        {
            p.RenderTransform = new TranslateTransform();
            if (p == Home) continue;
            p.Margin = Home.Margin;
            p.VerticalAlignment = VerticalAlignment.Top;
            p.Visibility = Visibility.Collapsed;
            Pages.Children.Add(p);
        }
        _pages = [_allPages[0]];

        Island.PreviewMouseLeftButtonDown += (_, e) => { if (_view == View.Expanded && !RefusesSwipe(e.OriginalSource)) _dragStart = e.GetPosition(this); };
        Island.PreviewMouseMove += OnDrag;
        Island.PreviewMouseLeftButtonUp += (_, e) => { if (_dragging) e.Handled = true; EndDrag(e.GetPosition(this)); };
        Island.LostMouseCapture += (_, e) => { if (e.OriginalSource == Island) EndDrag(null); };
        Island.PreviewMouseWheel += (_, e) => { OnWheel(-e.Delta); e.Handled = true; };
        InitDrop();

        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _shake = new ShakeDetector(source.CompositionTarget.TransformToDevice.M11);
        source.AddHook(OnMessage);
    }

    void ApplyPageSettings()
    {
        foreach (var p in _allPages) p.ApplySettings(_settings);
        var current = CurrentPage;
        _pages = [.. _allPages.Where(p => p.IsWanted(_settings))];
        _page = Math.Max(0, _pages.IndexOf(current));
        foreach (var p in _allPages)
        {
            Offset(p).BeginAnimation(TranslateTransform.XProperty, null);
            Offset(p).X = 0;
            p.View.Visibility = If(p == CurrentPage);
        }
        BuildDots();
        UpdateActivity();

        Native.WatchMouse(new WindowInteropHelper(this).Handle, _settings.ShakeToHide);
        if (!_settings.ShakeToHide) _shaken = false;
    }

    static TranslateTransform Offset(IIslandPage page) => (TranslateTransform)page.View.RenderTransform;

    void BuildDots()
    {
        Dots.Children.Clear();
        Dots.Visibility = If(_pages.Count > 1);
        for (int i = 0; i < _pages.Count; i++)
        {
            int index = i;
            var hit = new Border // larger than the dot itself
            {
                Background = Brushes.Transparent, Padding = new Thickness(4, 6, 4, 6), Cursor = Cursors.Hand,
                Child = new Border { Height = 6, CornerRadius = new CornerRadius(3), Width = i == _page ? 18 : 6, Background = i == _page ? Brushes.White : Ui.FaintText },
            };
            hit.MouseLeftButtonUp += (_, _) => GoTo(index);
            Dots.Children.Add(hit);
        }
    }

    void GoTo(int index)
    {
        index = Math.Clamp(index, 0, _pages.Count - 1);
        var from = CurrentPage;
        if (index == _page) { Glide(from, 0, null); return; } // spring back
        int side = index > _page ? 1 : -1;
        _page = index;
        var to = CurrentPage;

        to.View.Visibility = Visibility.Visible;
        double start = Offset(from).X;
        Offset(to).BeginAnimation(TranslateTransform.XProperty, null);
        Offset(to).X = start + side * PageWidth;
        Glide(to, 0, null);
        Glide(from, -side * PageWidth, () => { if (CurrentPage != from) from.View.Visibility = Visibility.Collapsed; });
        BuildDots();
        UpdateActivity();
        Resize();
    }

    static void Glide(IIslandPage page, double to, Action? done)
    {
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(300)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        if (done != null) a.Completed += (_, _) => done();
        Offset(page).BeginAnimation(TranslateTransform.XProperty, a);
    }

    void UpdateActivity()
    {
        foreach (var p in _allPages) p.SetActive(_view == View.Expanded && CurrentPage == p && IsVisible);
    }

    // ---- Files dropped on the island ----

    void InitDrop()
    {
        _shelf.DragEnded += _leaveTimer.Start;
        Island.DragEnter += OnFilesOver;
        Island.DragOver += OnFilesOver;
        Island.DragLeave += (_, _) => _leaveTimer.Start();
        Island.Drop += (_, e) =>
        {
            e.Handled = true;
            if (Accepts(e) && e.Data.GetData(DataFormats.FileDrop) is string[] files) _shelf.Add(files);
            _leaveTimer.Start();
        };
    }

    bool Accepts(DragEventArgs e) => _settings.ShowShelf && !_shelf.DraggingOut && e.Data.GetDataPresent(DataFormats.FileDrop);

    // Files above the island open the shelf. "Link" when offered: the source must not think its files were moved.
    void OnFilesOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (!Accepts(e)) return;
        e.Effects = e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : e.AllowedEffects & DragDropEffects.Copy;
        _leaveTimer.Stop();
        if (_view != View.Expanded) SetView(View.Expanded);
        if (CurrentPage != _shelf) GoTo(_pages.IndexOf(_shelf));
    }

    static bool RefusesSwipe(object source)
    {
        for (var d = source as DependencyObject; d is Visual; d = VisualTreeHelper.GetParent(d))
            if (d is INoSwipe) return true;
        return false;
    }

    // ---- Drag ----

    void OnDrag(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
        double dx = e.GetPosition(this).X - start.X;
        if (!_dragging)
        {
            if (Math.Abs(dx) < 10 || _pages.Count < 2) return; // still a click
            _dragging = true;
            Island.CaptureMouse(); // also cancels the pressed button, if any
        }
        bool wall = dx > 0 && _page == 0 || dx < 0 && _page == _pages.Count - 1;
        Offset(CurrentPage).BeginAnimation(TranslateTransform.XProperty, null);
        Offset(CurrentPage).X = wall ? dx * 0.2 : dx;
    }

    void EndDrag(Point? end)
    {
        bool dragged = _dragging;
        double dx = end is { } p && _dragStart is { } s ? p.X - s.X : 0;
        _dragging = false;
        _dragStart = null;
        if (!dragged) return;
        Island.ReleaseMouseCapture();
        GoTo(Math.Abs(dx) < SwipeDistance ? _page : _page - Math.Sign(dx));
        if (!Island.IsMouseOver) _leaveTimer.Start();
    }

    // ---- Wheel and touchpad ---- positive = next page

    void OnWheel(double delta)
    {
        long now = Environment.TickCount64;
        bool calm = now - _lastWheel > 130;
        _lastWheel = now;
        if (_view != View.Expanded || now < _wheelIgnoredUntil) return;
        if (calm) { _wheel = 0; _waitForCalm = false; }
        if (_waitForCalm) return; // touchpad inertia of the previous swipe
        _wheel += delta;
        if (Math.Abs(_wheel) < 100) return;
        int side = Math.Sign(_wheel);
        _wheel = 0;
        _waitForCalm = true;
        _wheelIgnoredUntil = now + 320;
        GoTo(_page + side);
    }

    IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_INPUT = 0xFF, WM_MOUSEHWHEEL = 0x20E;
        if (msg == WM_MOUSEHWHEEL)
        {
            OnWheel((short)((long)wParam >> 16));
            handled = true;
        }
        else if (msg == WM_INPUT && _settings.ShakeToHide && _settings.IslandEnabled)
        {
            // Dragging a window or selecting text is not a shake.
            if ((Native.GetAsyncKeyState(1) & 0x8000) != 0) _shake.Reset();
            else if (Native.GetCursorPos(out var p) && _shake.Feed(p.X, p.Y, Environment.TickCount64)) Dispatcher.BeginInvoke(ToggleByShake);
        }
        return IntPtr.Zero;
    }

    // ---- Shake ----

    void ToggleByShake()
    {
        if (_settings.HideInFullscreen && Native.IsPrimaryFullscreen()) return; // nothing to see in a game
        _shaken = !_shaken;
        if (!(Island.RenderTransform is TranslateTransform move && !move.IsFrozen)) Island.RenderTransform = move = new TranslateTransform();
        if (_shaken)
        {
            SetView(View.Compact);
            _leaving = true;
            var a = new DoubleAnimation(-60, TimeSpan.FromMilliseconds(240)) { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseIn } };
            a.Completed += (_, _) => { _leaving = false; UpdateVisibility(); };
            move.BeginAnimation(TranslateTransform.YProperty, a);
        }
        else
        {
            UpdateVisibility();
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(360)) { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } });
        }
    }
}
