using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using static Ilot.Lang;

namespace Ilot.SettingsUi;

// Builds one page of settings: groups of rows, each row writing its value through a setter.
sealed class SettingsForm
{
    static readonly string[] Palette = ["#A78BFA", "#60A5FA", "#22D3EE", "#34D399", "#FBBF24", "#FB7185", "#F4F4F5"];

    readonly FrameworkElement _styles;
    readonly Action _changed;
    readonly StackPanel _root = new() { Margin = new Thickness(34, 26, 34, 34), MaxWidth = 780 };
    readonly List<Action> _refresh = [];
    StackPanel _group = new();

    public FrameworkElement View => _root;

    public SettingsForm(FrameworkElement styles, Action changed, string title, string subtitle)
    {
        _styles = styles;
        _changed = changed;
        _root.Children.Add(new TextBlock { Text = title, FontSize = 28, FontWeight = FontWeights.SemiBold, FontFamily = new("Segoe UI Variable Display, Segoe UI") });
        _root.Children.Add(new TextBlock { Text = subtitle, Foreground = Ui.DimText, Margin = new Thickness(0, 4, 0, 20), TextWrapping = TextWrapping.Wrap });
    }

    // Runs now and after every change: previews, rows that depend on another one.
    public void OnRefresh(Action action) { _refresh.Add(action); action(); }
    public void Refresh() { foreach (var r in _refresh) r(); }

    public void EnabledWhen(Func<bool> condition, params UIElement[] rows) =>
        OnRefresh(() => { foreach (var r in rows) r.IsEnabled = condition(); });

    public void VisibleWhen(Func<bool> condition, UIElement row) =>
        OnRefresh(() => row.Visibility = condition() ? Visibility.Visible : Visibility.Collapsed);

    public void Preview(FrameworkElement preview)
    {
        preview.Margin = new Thickness(0, 0, 0, 20);
        _root.Children.Add(preview);
    }

    public UIElement Note(string text)
    {
        var words = new DockPanel();
        var glyph = Icon("\uE946", 16);
        glyph.Margin = new Thickness(0, 0, 14, 0);
        words.Children.Add(glyph);
        words.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        var note = new Border { Child = words, Background = Brush("Control"), CornerRadius = new CornerRadius(12), Padding = new Thickness(19, 13, 19, 14), Margin = new Thickness(0, 0, 0, 20) };
        _root.Children.Add(note);
        return note;
    }

    // Returns the card, to enable or disable it as a whole.
    public FrameworkElement Group(string? title = null)
    {
        if (title != null)
            _root.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 4, 0, 10) });
        _group = new StackPanel();
        var card = new Border { Background = Brush("Card"), CornerRadius = new CornerRadius(14), Padding = new Thickness(0, 4, 0, 4), Margin = new Thickness(0, 0, 0, 20), Child = _group };
        card.IsEnabledChanged += (_, _) => card.Opacity = card.IsEnabled ? 1 : 0.45;
        _root.Children.Add(card);
        return card;
    }

    public UIElement Switch(string icon, string title, string? detail, bool value, Action<bool> set)
    {
        var box = new CheckBox { Style = Style("SwitchRow"), Content = Label(icon, title, detail), IsChecked = value };
        AutomationProperties.SetName(box, title);
        box.Click += (_, _) => { set(box.IsChecked == true); _changed(); };
        return Add(box);
    }

    public UIElement Range(string icon, string title, string? detail, double min, double max, double value, Func<double, string> format, Action<double> set)
    {
        var text = new TextBlock { Text = format(value), Width = 52, TextAlignment = TextAlignment.Right, Foreground = Ui.DimText, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Style = Style("Range"), Width = 190, Minimum = min, Maximum = max, Value = value, SmallChange = (max - min) / 50, LargeChange = (max - min) / 10 };
        AutomationProperties.SetName(slider, title);
        slider.ValueChanged += (_, e) => { set(Math.Round(e.NewValue, 2)); text.Text = format(e.NewValue); _changed(); };
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(slider);
        panel.Children.Add(text);
        return Row(icon, title, detail, panel);
    }

    public UIElement Choice(string icon, string title, string? detail, string[] options, int index, Action<int> set)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < options.Length; i++)
        {
            int choice = i;
            var option = new RadioButton { Style = Style("Segment"), Content = options[i], IsChecked = i == index };
            AutomationProperties.SetName(option, T("{0} : {1}", title, options[i]));
            option.Click += (_, _) => { set(choice); _changed(); };
            panel.Children.Add(option);
        }
        return Row(icon, title, detail, new Border { Background = Brush("Control"), CornerRadius = new CornerRadius(9), Padding = new Thickness(2), Child = panel });
    }

    public UIElement Colors(string icon, string title, string? detail, Func<string> get, Action<string> set)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        bool IsCurrent(string color) => string.Equals(color, get(), StringComparison.OrdinalIgnoreCase);
        void Pick(string color) { set(color); _changed(); }
        foreach (var color in Palette)
        {
            var dot = new RadioButton { Style = Style("ColorDot"), Background = Ui.Brush(Ui.Color(color, System.Windows.Media.Colors.Gray)), ToolTip = color };
            AutomationProperties.SetName(dot, T("{0} : {1}", title, color));
            dot.Click += (_, _) => Pick(color);
            panel.Children.Add(dot);
            OnRefresh(() => dot.IsChecked = IsCurrent(color));
        }

        // The last one shows the colour when it is not in the palette, and opens the full picker.
        var glyph = Icon("\uE70F", 9);
        var custom = new RadioButton { Style = Style("ColorDot"), Content = glyph, ToolTip = T("Choisir une autre couleur…") };
        AutomationProperties.SetName(custom, T("{0} : autre couleur", title));
        custom.Click += (_, _) =>
        {
            var c = Ui.Color(get(), System.Windows.Media.Colors.Gray);
            using var dialog = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
            if (dialog.ShowDialog() == Forms.DialogResult.OK) Pick($"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}");
            else Refresh();
        };
        panel.Children.Add(custom);
        OnRefresh(() =>
        {
            bool other = !Palette.Any(IsCurrent);
            var c = other ? Ui.Color(get(), System.Windows.Media.Colors.Gray) : Color.FromRgb(0x3A, 0x3A, 0x43);
            custom.IsChecked = other;
            custom.Background = Ui.Brush(c);
            glyph.Foreground = Ui.Luminance(c) > 0.3 ? Brushes.Black : Brushes.White;
        });
        return Row(icon, title, detail, panel);
    }

    // Applied on Enter or when leaving the box, not at each letter.
    public UIElement Text(string icon, string title, string? detail, string value, Window owner, Action<string> set)
    {
        var box = new TextBox { Text = value, MaxLength = 80, Width = 220 };
        AutomationProperties.SetName(box, title);
        void Commit() { if (box.Text.Trim() == value) return; value = box.Text.Trim(); set(value); _changed(); }
        box.LostKeyboardFocus += (_, _) => Commit();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Commit(); };
        owner.Closing += (_, _) => Commit();
        return Row(icon, title, detail, box);
    }

    public UIElement Button(string icon, string title, string? detail, string text, Action click)
    {
        var button = new Button { Style = Style("Push"), Content = text };
        button.Click += (_, _) => click();
        return Row(icon, title, detail, button);
    }

    // Large visual choices; each picture is redrawn after every change.
    public UIElement Tiles<T>(int columns, (T Value, string Label, Func<FrameworkElement> Picture)[] choices, T current, Action<T> set)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = columns, Margin = new Thickness(10, 8, 10, 8) };
        foreach (var (value, label, picture) in choices)
        {
            var slot = new Border();
            var content = new StackPanel();
            content.Children.Add(slot);
            content.Children.Add(new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 1) });
            var tile = new RadioButton { Style = Style("Tile"), Content = content, IsChecked = Equals(value, current) };
            AutomationProperties.SetName(tile, label);
            tile.Click += (_, _) => { set(value); _changed(); };
            OnRefresh(() => slot.Child = picture());
            grid.Children.Add(tile);
        }
        return Add(grid);
    }

    UIElement Row(string icon, string title, string? detail, UIElement control)
    {
        var row = new DockPanel { Margin = new Thickness(19, 14, 19, 14) };
        var side = new Border { Child = control, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(side, Dock.Right);
        row.Children.Add(side);
        row.Children.Add(Label(icon, title, detail));
        return Add(row);
    }

    UIElement Add(UIElement row) { _group.Children.Add(row); return row; }

    static FrameworkElement Label(string icon, string title, string? detail)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        if (detail != null)
            words.Children.Add(new TextBlock { Text = detail, FontSize = 12, Foreground = Ui.DimText, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
        var glyph = Icon(icon, 17);
        glyph.Width = 34;
        glyph.TextAlignment = TextAlignment.Left;
        var label = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        label.Children.Add(glyph);
        label.Children.Add(words);
        return label;
    }

    static TextBlock Icon(string glyph, double size) => new()
    {
        Text = glyph, FontSize = size, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center,
    };

    Style Style(string key) => (Style)_styles.FindResource(key);
    Brush Brush(string key) => (Brush)_styles.FindResource(key);
}
