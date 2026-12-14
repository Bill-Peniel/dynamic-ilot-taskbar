using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Ilot.Lang;

namespace Ilot.SettingsUi;

// Small drawings of the island and of the taskbar, with the current settings.
static class Previews
{
    const string Icons = "Segoe Fluent Icons, Segoe MDL2 Assets";

    static Color C(string hex) => Ui.Color(hex, Colors.Gray);
    static Color Fade(Color c, double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B);

    // A piece of desktop: colourful, so that transparency can be judged.
    static Border Desktop(double height, double radius) => new()
    {
        Height = height, CornerRadius = new CornerRadius(radius), Child = new Grid { ClipToBounds = true },
        Background = new LinearGradientBrush
        {
            StartPoint = new(0, 0), EndPoint = new(1, 1),
            GradientStops = [new(C("#3B2A78"), 0), new(C("#2F6DA8"), 0.5), new(C("#3FB8AF"), 0.85), new(C("#F2C48D"), 1.1)],
        },
    };

    public static FrameworkElement Island(Settings s, double height = 132, double radius = 14, bool detailed = true)
    {
        bool notch = s.IslandStyle == IslandStyle.Notch;
        var accent = Ui.Brush(Ui.ReadableOnBlack(C(s.Accent)));
        var content = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (detailed)
        {
            content.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 10, 0), Background = new LinearGradientBrush(C("#7C3AED"), C("#06B6D4"), 45) });
            content.Children.Add(new TextBlock { Text = DateTime.Now.ToString("HH:mm"), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
            foreach (var h in new[] { 7, 13, 9, 5 })
                content.Children.Add(new Border { Width = 3, Height = h, CornerRadius = new CornerRadius(1.5), Background = accent, Margin = new Thickness(0, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
        }
        var surface = new IslandSurface
        {
            Notch = notch, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, notch ? 0 : detailed ? 10 : 8, 0, 0), Child = content,
            Width = (detailed ? 150 : 74) + (notch ? 2 * IslandSurface.Ear : 0), Height = detailed ? 34 : 20,
            CornerRadius = new CornerRadius(notch ? detailed ? 12 : 8 : detailed ? 17 : 10),
            Background = Ui.Brush(Fade(Colors.Black, Math.Clamp(s.IslandOpacity, 0.2, 1))),
            BorderBrush = Ui.Brush(Color.FromArgb(0x26, 255, 255, 255)), BorderThickness = new Thickness(1),
        };
        var desktop = Desktop(height, radius);
        ((Grid)desktop.Child).Children.Add(surface);
        if (detailed && !s.IslandEnabled) surface.Opacity = 0.25;
        return desktop;
    }

    public static FrameworkElement Bar(Settings s)
    {
        var desktop = Desktop(132, 14);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Opacity = s.BarOpacity };
        double side = Math.Min(s.BarPadding, 60);
        var (left, right) = BarWidgets.Split(s);
        row.Margin = new Thickness(left.Count > 0 ? 8 : Math.Max(6, side), 0, right.Count > 0 ? 8 : Math.Max(6, side), 0);
        left.ForEach(Status);
        foreach (var color in new[] { "#60A5FA", "#FBBF24", "#34D399", "#FB7185", "#E4E4E7" })
            row.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Margin = new Thickness(5, 0, 5, 0), Background = Ui.Brush(C(color)) });
        right.ForEach(Status);

        void Status(BarItem item)
        {
            bool isText = item is BarItem.BatteryPercent or BarItem.Clock or BarItem.Date;
            var text = new TextBlock { Foreground = Brushes.White, FontSize = isText ? 12.5 : 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            if (!isText) text.FontFamily = new(Icons);
            text.Text = item switch
            {
                BarItem.HiddenIcons => "\uE70E", BarItem.Network => "\uE701", BarItem.Volume => "\uE995", BarItem.Battery => "\uEBAA",
                BarItem.BatteryPercent => T("{0} %", 80), BarItem.Clock => DateTime.Now.ToString("HH:mm"), _ => DateTime.Now.ToString(T("ddd d MMM"), Culture),
            };
            row.Children.Add(text);
        }

        var bar = Strip(s.BarStyle, s, 42, s.BarRadius * 0.9);
        bar.Child = row;
        bar.HorizontalAlignment = HorizontalAlignment.Center;
        bar.VerticalAlignment = VerticalAlignment.Bottom;
        bar.Margin = new Thickness(0, 0, 0, 10);
        if (!s.BarEnabled) // the plain Windows bar
        {
            bar = new Border { Height = 42, VerticalAlignment = VerticalAlignment.Bottom, Background = Ui.Brush(C("#E61C1C1C")), CornerRadius = new CornerRadius(0, 0, 14, 14) };
        }
        ((Grid)desktop.Child).Children.Add(bar);
        return desktop;
    }

    public static FrameworkElement Language(string code) => new Border
    {
        Height = 46, CornerRadius = new CornerRadius(9), Background = Ui.Brush(C("#2E2E36")),
        Child = new TextBlock
        {
            Text = code == "" ? "\uE774" : code.ToUpperInvariant(), FontFamily = new(code == "" ? Icons : "Segoe UI Variable Display, Segoe UI"),
            FontSize = code == "" ? 19 : 17, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        },
    };

    public static FrameworkElement BarStyleTile(BarStyle style, Settings s)
    {
        var desktop = Desktop(56, 9);
        var bar = Strip(style, s, 24, 9);
        bar.Margin = new Thickness(12, 0, 12, 0);
        bar.VerticalAlignment = VerticalAlignment.Center;
        ((Grid)desktop.Child).Children.Add(bar);
        return desktop;
    }

    // Approximates what BackdropWindow draws with the compositor.
    static Border Strip(BarStyle style, Settings s, double height, double radius)
    {
        Color a = C(s.BarColor1), b = C(s.BarColor2);
        Brush Mix(Color x, Color y, double angle) => new LinearGradientBrush(x, y, angle);
        var (fill, line) = style switch
        {
            BarStyle.Solid => (Ui.Brush(a), Ui.Brush(Fade(Colors.White, 0.2))),
            BarStyle.Gradient => (Mix(a, b, 0), Ui.Brush(Fade(Colors.White, 0.2))),
            BarStyle.LiquidGlass => (Mix(Fade(Colors.White, 0.42), Fade(Colors.White, 0.12), 75), Mix(Fade(Colors.White, 0.95), Fade(Colors.White, 0.25), 75)),
            BarStyle.Frosted => (Mix(Fade(a, 0.5), Fade(b, 0.5), 0), Ui.Brush(Fade(Colors.White, 0.25))),
            BarStyle.Neon => (Ui.Brush(Color.FromArgb(0xE6, 6, 6, 10)), Mix(a, b, 0)),
            BarStyle.Aurora => (new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1), GradientStops = [new(a, 0), new(C("#0A1030"), 0.5), new(b, 1)] }, Ui.Brush(Fade(Colors.White, 0.2))),
            _ => ((Brush)Brushes.Transparent, Ui.Brush(Fade(Colors.White, 0.35))),
        };
        return new Border
        {
            Height = height, CornerRadius = new CornerRadius(Math.Min(radius, height / 2)), Background = fill,
            BorderBrush = s.BarBorder ? line : Brushes.Transparent, BorderThickness = new Thickness(style == BarStyle.Neon ? 2 : 1),
        };
    }
}
