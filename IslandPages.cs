using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Ilot.Services;

namespace Ilot;

// Extra pages of the expanded island. Same width as the home page.
public class CalendarPage : StackPanel
{
    static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    readonly TextBlock _title = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _week = new() { FontSize = 12, Foreground = Ui.DimText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 3, 0, 0) };
    readonly UniformGrid _days = new() { Columns = 7, Margin = new Thickness(0, 4, 0, 0) };
    readonly Button _today;
    DateTime _month;
    DateTime _drawn;

    public Brush Accent { get; set; } = Brushes.White;
    public Brush OnAccent { get; set; } = Brushes.Black;

    public CalendarPage(Style pill, Style iconPill)
    {
        Width = 380;
        var header = new DockPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, -6, 0) };
        DockPanel.SetDock(buttons, Dock.Right);
        _today = Button("Aujourd'hui", pill, () => Show(DateTime.Today));
        buttons.Children.Add(_today);
        buttons.Children.Add(Button("", iconPill, () => Show(_month.AddMonths(-1))));
        buttons.Children.Add(Button("", iconPill, () => Show(_month.AddMonths(1))));
        header.Children.Add(buttons);
        header.Children.Add(_title);
        header.Children.Add(_week);
        Children.Add(header);

        var names = new UniformGrid { Columns = 7, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var n in new[] { "lun.", "mar.", "mer.", "jeu.", "ven.", "sam.", "dim." })
            names.Children.Add(new TextBlock { Text = n, FontSize = 11, Foreground = Ui.DimText, HorizontalAlignment = HorizontalAlignment.Center });
        Children.Add(names);
        Children.Add(_days);
        Show(DateTime.Today);
    }

    static Button Button(string text, Style style, Action click)
    {
        var b = new Button { Content = text, Style = style };
        b.Click += (_, _) => click();
        return b;
    }

    public void ShowToday() => Show(DateTime.Today);

    // Midnight may pass while the page stays open.
    public void Refresh() { if (_drawn != DateTime.Today) Show(_month); }

    void Show(DateTime date)
    {
        var today = DateTime.Today;
        _drawn = today;
        _month = new DateTime(date.Year, date.Month, 1);
        bool current = _month.Year == today.Year && _month.Month == today.Month;
        var name = _month.ToString("MMMM yyyy", Fr);
        _title.Text = char.ToUpper(name[0], Fr) + name[1..];
        _week.Text = current ? $"Semaine {ISOWeek.GetWeekOfYear(today)}" : "";
        _today.Visibility = current ? Visibility.Collapsed : Visibility.Visible;

        _days.Children.Clear();
        var day = _month.AddDays(-(((int)_month.DayOfWeek + 6) % 7)); // back to Monday
        for (int i = 0; i < 42; i++, day = day.AddDays(1)) // always six rows: no jump between months
        {
            bool isToday = day == today, inMonth = day.Month == _month.Month;
            bool weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            _days.Children.Add(new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = isToday ? Accent : null,
                Child = new TextBlock
                {
                    Text = day.Day.ToString(), FontSize = 13,
                    FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = isToday ? OnAccent : !inMonth ? Ui.FaintText : weekend ? Ui.DimText : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
    }
}

public class SystemPage : StackPanel
{
    readonly Meter _cpu = new("Processeur", SystemMonitor.CpuName);
    readonly Meter _ram = new("Mémoire", "");
    readonly Meter _gpu = new("Carte graphique", SystemMonitor.GpuName);
    CancellationTokenSource? _running;

    public SystemPage()
    {
        Width = 380;
        Children.Add(new TextBlock { Text = "Performances", FontSize = 17, FontWeight = FontWeights.SemiBold });
        foreach (var m in new[] { _cpu, _ram, _gpu }) Children.Add(m);
    }

    // Measures only while the page is on screen.
    public void SetActive(bool active)
    {
        if (active == (_running != null)) return;
        if (!active) { _running!.Cancel(); _running = null; return; }
        _running = new();
        _ = SampleAsync(_running.Token);
    }

    async Task SampleAsync(CancellationToken ct)
    {
        try
        {
            using var monitor = await Task.Run(() => new SystemMonitor());
            await Task.Run(monitor.Read); // baseline for the rates
            await Task.Delay(350, ct);
            while (!ct.IsCancellationRequested)
            {
                var s = await Task.Run(monitor.Read);
                if (ct.IsCancellationRequested) return;
                _cpu.Set(s.Cpu);
                _ram.Set(100 * s.RamUsedGb / s.RamTotalGb, $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} Go".Replace('.', ','));
                _gpu.Set(s.Gpu);
                await Task.Delay(1000, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Log.Write(e); }
    }

    // Name, detail and figure on one line, bar below. The fill carries severity, always with a word.
    class Meter : StackPanel
    {
        static readonly (Brush Fill, Brush Track) Normal = (Hex("#338CED"), Hex("#10305C"));
        static readonly (Brush Fill, Brush Track) Warning = (Hex("#FBB315"), Hex("#4A3606"));
        static readonly (Brush Fill, Brush Track) Critical = (Hex("#DC3C3D"), Hex("#4A1415"));

        const double Full = 380;
        readonly TextBlock _detail, _state, _value;
        readonly Border _fill, _track;

        public Meter(string name, string detail)
        {
            Margin = new Thickness(0, 13, 0, 0);
            _value = new() { Text = "…", FontSize = 15, FontWeight = FontWeights.SemiBold };
            _state = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            _detail = new() { Text = detail, FontSize = 12, Foreground = Ui.DimText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            var line = new DockPanel();
            foreach (var right in new[] { _value, _state }) { DockPanel.SetDock(right, Dock.Right); line.Children.Add(right); }
            line.Children.Add(new TextBlock { Text = name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            line.Children.Add(_detail);
            Children.Add(line);

            _fill = new() { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            _track = new() { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 6, 0, 0), Child = _fill };
            Children.Add(_track);
            Paint(Normal);
        }

        public void Set(double? percent, string? detail = null)
        {
            if (detail != null) _detail.Text = detail;
            _value.Text = percent is { } p ? $"{p:0} %" : "n. d.";
            double v = percent ?? 0;
            _fill.BeginAnimation(WidthProperty, new System.Windows.Media.Animation.DoubleAnimation(v / 100 * Full, TimeSpan.FromMilliseconds(300)));
            var level = v >= 90 ? Critical : v >= 75 ? Warning : Normal;
            Paint(level);
            _state.Text = v >= 90 ? "⚠ Saturé" : v >= 75 ? "⚠ Élevé" : "";
            _state.Foreground = level.Fill;
        }

        void Paint((Brush Fill, Brush Track) c) { _fill.Background = c.Fill; _track.Background = c.Track; }
        static Brush Hex(string hex) => Ui.Brush(Ui.Color(hex, Colors.Gray));
    }
}
