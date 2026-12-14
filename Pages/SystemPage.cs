using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ilot.Services;

namespace Ilot.Pages;

public class SystemPage : StackPanel, IIslandPage
{
    readonly Meter _cpu = new("Processeur", SystemMonitor.CpuName);
    readonly Meter _ram = new("Mémoire", "");
    readonly Meter _gpu = new("Carte graphique", SystemMonitor.GpuName);
    readonly Meter _disk = new("Disque", "", 85, 95);
    readonly TextBlock _network = new() { Text = "…", FontSize = 13, FontWeight = FontWeights.SemiBold };
    CancellationTokenSource? _running;

    public FrameworkElement View => this;
    public bool IsWanted(Settings s) => s.ShowSystem;

    public SystemPage()
    {
        Width = 380;
        Children.Add(new TextBlock { Text = "Performances", FontSize = 17, FontWeight = FontWeights.SemiBold });
        foreach (var m in new[] { _cpu, _ram, _gpu, _disk }) Children.Add(m);
        var line = new DockPanel { Margin = new Thickness(0, 13, 0, 0) };
        DockPanel.SetDock(_network, Dock.Right);
        line.Children.Add(_network);
        line.Children.Add(new TextBlock { Text = "Réseau", FontSize = 13 });
        Children.Add(line);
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
                _disk.Set(s.DiskTotalGb > 0 ? 100 * s.DiskUsedGb / s.DiskTotalGb : null, $"{s.DiskUsedGb:0} / {s.DiskTotalGb:0} Go");
                _network.Text = $"↓ {Rate(s.DownBytes)}   ↑ {Rate(s.UpBytes)}";
                await Task.Delay(1000, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Log.Write(e); }
    }

    static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    static string Rate(double bytes) => bytes >= 1e6
        ? (bytes / 1e6).ToString("0.0", Fr) + " Mo/s" : (bytes / 1e3).ToString("0", Fr) + " ko/s";

    // Name, detail and figure on one line, bar below. The fill carries severity, always with a word.
    class Meter : StackPanel
    {
        static readonly (Brush Fill, Brush Track) Normal = (Hex("#338CED"), Hex("#10305C"));
        static readonly (Brush Fill, Brush Track) Warning = (Hex("#FBB315"), Hex("#4A3606"));
        static readonly (Brush Fill, Brush Track) Critical = (Hex("#DC3C3D"), Hex("#4A1415"));

        const double Full = 380;
        readonly TextBlock _detail, _state, _value;
        readonly Border _fill, _track;

        readonly double _warnAt, _criticalAt;

        public Meter(string name, string detail, double warnAt = 75, double criticalAt = 90)
        {
            (_warnAt, _criticalAt) = (warnAt, criticalAt);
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
            var level = v >= _criticalAt ? Critical : v >= _warnAt ? Warning : Normal;
            Paint(level);
            _state.Text = v >= _criticalAt ? "⚠ Saturé" : v >= _warnAt ? "⚠ Élevé" : "";
            _state.Foreground = level.Fill;
        }

        void Paint((Brush Fill, Brush Track) c) { _fill.Background = c.Fill; _track.Background = c.Track; }
        static Brush Hex(string hex) => Ui.Brush(Ui.Color(hex, Colors.Gray));
    }
}
