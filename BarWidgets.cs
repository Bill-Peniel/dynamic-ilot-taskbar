using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Ilot.Services;
using Microsoft.Win32;
using Windows.Networking.Connectivity;
using Forms = System.Windows.Forms;

namespace Ilot;

// Our own status icons, shown through holes cut in the sides of the taskbar.
// Windows refuses both child windows in the taskbar and windows above it, hence the holes.
public sealed class BarWidgets : IDisposable
{
    static readonly BarItem[] ClockItems = [BarItem.Clock, BarItem.Date];

    readonly Settings _settings;
    readonly VolumeService _volume = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Border _left = new() { HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border _right = new() { HorizontalAlignment = HorizontalAlignment.Left };
    readonly Dictionary<BarItem, TextBlock> _texts = [];
    string _network = "\uF384";
    int _ticks;
    bool _light;

    readonly HwndSource _source;
    readonly Canvas _canvas = new();
    double _alpha = -1;

    public IntPtr Handle => _source.Handle;
    public event Action? TrayRequested;

    // Logical widths, 0 when the side is empty.
    public double LeftWidth { get; private set; }
    public double RightWidth { get; private set; }

    public BarWidgets(Settings settings)
    {
        _settings = settings;
        _source = new HwndSource(new HwndSourceParameters("Ilot - icônes de barre", 1, 1)
        {
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP
            ExtendedWindowStyle = 8 /* topmost */ | (int)(Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE),
            UsesPerPixelTransparency = true,
        });
        System.Windows.Documents.TextElement.SetFontFamily(_canvas, new("Segoe UI Variable Text, Segoe UI"));
        _canvas.Children.Add(_left);
        _canvas.Children.Add(_right);
        _source.RootVisual = _canvas;
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public void ApplySettings()
    {
        _texts.Clear();
        _alpha = -1;
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            _light = k?.GetValue("SystemUsesLightTheme") is 1;

        var (left, right) = Split(_settings);
        _left.Child = Build(left);
        _right.Child = Build(right);
        _ticks = 0;
        Refresh();
    }

    // Icons on each side of the bar, in display order.
    public static (List<BarItem> Left, List<BarItem> Right) Split(Settings s)
    {
        var items = Enum.GetValues<BarItem>().Where(s.BarItems.Contains).ToList();
        List<BarItem> left = s.BarSide switch
        {
            BarSide.Left => items,
            // Balanced: the clock on one side, or half of the icons if there is no clock.
            BarSide.Both => items.Any(ClockItems.Contains) && !items.All(ClockItems.Contains)
                ? items.Where(ClockItems.Contains).ToList() : items.Take(items.Count / 2).ToList(),
            _ => [],
        };
        return (left, items.Except(left).ToList());
    }

    StackPanel? Build(List<BarItem> items)
    {
        if (items.Count == 0) return null;
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 0) };
        foreach (var item in items)
        {
            bool isText = item is BarItem.BatteryPercent or BarItem.Clock or BarItem.Date;
            var text = new TextBlock
            {
                FontSize = isText ? 12.5 : 16,
                Foreground = _light ? Brushes.Black : Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (!isText) text.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets");
            _texts[item] = text;

            var cell = new Border
            {
                Child = text, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 5, 0, 5),
                CornerRadius = new CornerRadius(6), Tag = item,
            };
            panel.Children.Add(cell);
        }
        return panel;
    }

    void Open(BarItem item)
    {
        switch (item)
        {
            case BarItem.HiddenIcons: TrayRequested?.Invoke(); break;
            case BarItem.Clock or BarItem.Date: Native.PressWin(Key.N); break; // calendar and notifications
            default: Native.PressWin(Key.A); break; // quick settings
        }
    }

    void Refresh()
    {
        if (_texts.Count == 0) { LeftWidth = RightWidth = 0; return; }
        if (_ticks++ % 5 == 0 && _texts.ContainsKey(BarItem.Network)) _ = RefreshNetworkAsync();

        var power = Forms.SystemInformation.PowerStatus;
        int pct = Math.Clamp((int)Math.Round(power.BatteryLifePercent * 100), 0, 100);
        bool plugged = power.PowerLineStatus == Forms.PowerLineStatus.Online;
        var now = DateTime.Now;
        if (_texts.ContainsKey(BarItem.Volume)) _volume.Poll();

        foreach (var (item, block) in _texts)
        {
            block.Text = item switch
            {
                BarItem.HiddenIcons => "\uE70E",
                BarItem.Network => _network,
                BarItem.Volume => VolumeService.Glyph(_volume.Level, _volume.Muted),
                BarItem.Battery => ((char)((plugged ? 0xEBAB : 0xEBA0) + pct / 10)).ToString(),
                BarItem.BatteryPercent => $"{pct} %",
                BarItem.Clock => now.ToString("HH:mm"),
                _ => now.ToString("ddd d MMM", CultureInfo.GetCultureInfo("fr-FR")),
            };
        }
        LeftWidth = Measure(_left);
        RightWidth = Measure(_right);
    }

    static double Measure(Border side)
    {
        if (side.Child == null) return 0;
        side.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(side.Child.DesiredSize.Width);
    }

    async Task RefreshNetworkAsync()
    {
        _network = await Task.Run(() =>
        {
            try
            {
                var p = NetworkInformation.GetInternetConnectionProfile();
                if (p == null) return "\uF384"; // disconnected
                if (!p.IsWlanConnectionProfile) return "\uE839"; // ethernet
                return p.GetSignalBars() switch { 0 or 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" };
            }
            catch (Exception) { return "\uF384"; }
        });
        if (_texts.TryGetValue(BarItem.Network, out var t)) t.Text = _network;
    }

    // Same grey and opacity as the real taskbar, so the joint is invisible.
    public void SetAlpha(double alpha)
    {
        if (alpha == _alpha) return;
        _alpha = alpha;
        byte grey = _light ? (byte)0xEE : (byte)0x1C;
        _left.Background = _right.Background = Ui.Brush(Color.FromArgb((byte)Math.Round(alpha * 255), grey, grey, grey));
        foreach (var side in new[] { _left, _right })
            if (side.Child != null) side.Child.Opacity = alpha; // dimmed like the real icons
    }

    Border? _hovered, _pressed;

    // Cursor in physical pixels relative to the taskbar, or null when it is elsewhere.
    public void TrackMouse(Point? cursor, double scale)
    {
        Border? cell = null;
        if (cursor is { } p)
            cell = new[] { _left, _right }
                .Where(s => s.Visibility == Visibility.Visible && s.Child != null)
                .SelectMany(s => ((StackPanel)s.Child).Children.Cast<Border>())
                .FirstOrDefault(c => c.IsLoaded && c.TransformToAncestor(_canvas).TransformBounds(new Rect(c.RenderSize))
                    is var r && p.X / scale >= r.Left && p.X / scale < r.Right);

        if (cell != _hovered)
        {
            if (_hovered != null) _hovered.Background = null;
            if (cell != null) cell.Background = Ui.Brush(_light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(48, 255, 255, 255));
            _hovered = cell;
        }

        bool down = (Native.GetAsyncKeyState(1) & 0x8000) != 0;
        if (down && !_wasDown) _pressed = cell;
        if (!down && _wasDown)
        {
            if (cell != null && cell == _pressed) Open((BarItem)cell.Tag);
            _pressed = null;
        }
        _wasDown = down;
    }

    bool _wasDown;

    // Physical pixels, relative to the taskbar window. Widths follow the eased pill edges.
    public void Place(double scale, double radius, double pillL, double barL, double barR, double pillR, int height, int inset)
    {
        double r = radius / scale;
        Put(_left, pillL, barL, new CornerRadius(r, 0, 0, r));
        Put(_right, barR, pillR, new CornerRadius(0, r, r, 0));

        void Put(Border b, double l, double right, CornerRadius corners)
        {
            b.Visibility = b.Child != null && right - l >= 1 ? Visibility.Visible : Visibility.Collapsed;
            if (b.Visibility != Visibility.Visible) return;
            Canvas.SetLeft(b, l / scale);
            Canvas.SetTop(b, inset / scale);
            b.Width = (right - l) / scale;
            b.Height = Math.Max(0, (height - 2 * inset) / scale);
            b.CornerRadius = corners;
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _source.Dispose();
    }
}
