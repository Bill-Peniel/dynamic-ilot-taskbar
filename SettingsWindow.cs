using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Ilot;

// Every change is applied and saved immediately.
public class SettingsWindow : Window
{
    readonly Action _apply;
    readonly StackPanel _panel = new() { Margin = new Thickness(24, 8, 24, 24) };

    public SettingsWindow(Settings s, Action apply)
    {
        // Sliders fire dozens of changes per second: group them.
        var pending = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        void Flush() { if (!pending.IsEnabled) return; pending.Stop(); SettingsStore.Default.Save(s); apply(); }
        pending.Tick += (_, _) => Flush();
        Closed += (_, _) => Flush();
        _apply = () => { if (!pending.IsEnabled) pending.Start(); };
        Title = "Ilot – Réglages";
        Width = 480;
        Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        Header("Île dynamique");
        Check("Afficher l'île", s.IslandEnabled, v => s.IslandEnabled = v);
        Choice("Style", ["Pilule flottante", "Encoche de MacBook"], (int)s.IslandStyle, i => s.IslandStyle = (IslandStyle)i);
        Range("Opacité du fond", 0.2, 1, s.IslandOpacity, v => s.IslandOpacity = v);
        Check("Fond opaque quand l'île est ouverte", s.IslandSolidWhenOpen, v => s.IslandSolidWhenOpen = v);
        Check("Musique en cours", s.ShowMedia, v => s.ShowMedia = v);
        Check("Volume", s.ShowVolume, v => s.ShowVolume = v);
        Check("Batterie", s.ShowBattery, v => s.ShowBattery = v);
        Check("Notifications", s.ShowNotifications, v => s.ShowNotifications = v);
        Check("Jeu en cours", s.ShowGames, v => s.ShowGames = v);
        Check("Voyants caméra et micro", s.ShowPrivacy, v => s.ShowPrivacy = v);
        Check("Page calendrier", s.ShowCalendar, v => s.ShowCalendar = v);
        Check("Page performances (processeur, mémoire, GPU, disque, réseau)", s.ShowSystem, v => s.ShowSystem = v);
        Check("Page étagère (fichiers déposés sur l'île)", s.ShowShelf, v => s.ShowShelf = v);
        Check("Page météo (envoie le nom de la ville à open-meteo.com)", s.ShowWeather, v => s.ShowWeather = v);
        TextRow("Ville pour la météo", s.WeatherCity, v => s.WeatherCity = v);
        Check("Secouer la souris pour masquer ou réafficher l'île", s.ShakeToHide, v => s.ShakeToHide = v);
        Check("Masquer en plein écran", s.HideInFullscreen, v => s.HideInFullscreen = v);
        ColorRow("Couleur d'accent", () => s.Accent, v => s.Accent = v);

        Header("Barre des tâches");
        Check("Styliser la barre", s.BarEnabled, v => s.BarEnabled = v);
        StylePicker(s);
        Check("Bordure autour de la barre", s.BarBorder, v => s.BarBorder = v);
        ColorRow("Couleur 1", () => s.BarColor1, v => s.BarColor1 = v);
        ColorRow("Couleur 2", () => s.BarColor2, v => s.BarColor2 = v);
        Range("Opacité des icônes", 0.3, 1, s.BarOpacity, v => s.BarOpacity = v);
        Range("Marge autour des icônes", 0, 80, s.BarPadding, v => s.BarPadding = v);
        Range("Arrondi", 0, 24, s.BarRadius, v => s.BarRadius = v);
        Check("Icônes plus nettes au survol", s.BarHover, v => s.BarHover = v);
        Choice("Animation du fond", ["Aucune", "Dégradé mouvant", "Respiration"], (int)s.BarAnimation, i => s.BarAnimation = (BarAnimation)i);

        Header("Icônes collées à la barre");
        foreach (var (item, label) in new[]
        {
            (BarItem.Network, "Réseau"), (BarItem.Volume, "Volume"), (BarItem.Battery, "Batterie"),
            (BarItem.BatteryPercent, "Pourcentage de batterie"), (BarItem.Clock, "Heure"), (BarItem.Date, "Date"),
            (BarItem.HiddenIcons, "Flèche vers les icônes système"),
        })
            Check(label, s.BarItems.Contains(item), v => { if (v) s.BarItems.Add(item); else s.BarItems.Remove(item); });
        Choice("Position", ["À droite", "À gauche", "De chaque côté"], (int)s.BarSide, i => s.BarSide = (BarSide)i);
        Choice("Zone système d'origine", ["Au survol du coin", "Toujours visible", "Masquée"], (int)s.Tray, i => s.Tray = (TrayMode)i);

        Header("Général");
        var startup = new CheckBox { Content = "Lancer avec Windows", IsChecked = StartupEntry.Enabled };
        startup.Click += (_, _) => StartupEntry.Enabled = startup.IsChecked == true;
        _panel.Children.Add(startup);
    }

    void StylePicker(Settings s)
    {
        static LinearGradientBrush Mix(string a, string b, double angle) => new(Ui.Color(a, Colors.Gray), Ui.Color(b, Colors.Gray), angle);
        var styles = new (BarStyle Style, string Label, Brush Preview)[]
        {
            (BarStyle.LiquidGlass, "Verre liquide", Mix("#E6FFFFFF", "#30FFFFFF", 70)),
            (BarStyle.Frosted, "Givré", Mix("#80A78BFA", "#8067E8F9", 0)),
            (BarStyle.Gradient, "Dégradé", Mix("#7C3AED", "#06B6D4", 0)),
            (BarStyle.Aurora, "Aurore", new RadialGradientBrush(Ui.Color("#7C3AED", Colors.Gray), Ui.Color("#0A1030", Colors.Gray))),
            (BarStyle.Neon, "Néon", Ui.Brush(Ui.Color("#06060A", Colors.Black))),
            (BarStyle.Solid, "Uni", Ui.Brush(Ui.Color("#7C3AED", Colors.Gray))),
            (BarStyle.Transparent, "Transparent", Brushes.Transparent),
        };
        var tiles = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
        var selected = Ui.Brush(Ui.Color("#60CDFF", Colors.SkyBlue));
        foreach (var (style, label, preview) in styles)
        {
            var swatch = new Border { Height = 34, CornerRadius = new CornerRadius(17), Background = preview, BorderThickness = new Thickness(1.5) };
            swatch.BorderBrush = style == BarStyle.Neon ? Mix("#E879F9", "#22D3EE", 0) : Ui.Brush(Color.FromArgb(60, 255, 255, 255));
            var content = new StackPanel();
            content.Children.Add(swatch);
            content.Children.Add(new TextBlock { Text = label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) });
            var tile = new Border
            {
                Width = 98, Padding = new Thickness(6), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(10), Tag = style,
                BorderThickness = new Thickness(2), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Child = content,
            };
            tile.MouseLeftButtonUp += (_, _) => { s.BarStyle = style; Mark(); _apply(); };
            tiles.Children.Add(tile);
        }
        void Mark() { foreach (Border t in tiles.Children) t.BorderBrush = (BarStyle)t.Tag == s.BarStyle ? selected : Brushes.Transparent; }
        Mark();
        _panel.Children.Add(tiles);
    }

    void Header(string text) => _panel.Children.Add(new TextBlock
    {
        Text = text, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 8),
    });

    void Check(string label, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = label, IsChecked = value };
        box.Click += (_, _) => { set(box.IsChecked == true); _apply(); };
        _panel.Children.Add(box);
    }

    void Row(string label, FrameworkElement control)
    {
        control.Width = 190;
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6), LastChildFill = false };
        DockPanel.SetDock(control, Dock.Right);
        row.Children.Add(control);
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        _panel.Children.Add(row);
    }

    void Range(string label, double min, double max, double value, Action<double> set)
    {
        var slider = new Slider { Minimum = min, Maximum = max, Value = value };
        slider.ValueChanged += (_, e) => { set(Math.Round(e.NewValue, 2)); _apply(); };
        Row(label, slider);
    }

    void Choice(string label, string[] options, int index, Action<int> set)
    {
        var combo = new ComboBox { ItemsSource = options, SelectedIndex = index };
        combo.SelectionChanged += (_, _) => { set(combo.SelectedIndex); _apply(); };
        Row(label, combo);
    }

    // Applied on Enter or when leaving the box, not at each letter.
    void TextRow(string label, string value, Action<string> set)
    {
        var box = new TextBox { Text = value, MaxLength = 80 };
        void Commit() { if (box.Text.Trim() == value) return; value = box.Text.Trim(); set(value); _apply(); }
        box.LostKeyboardFocus += (_, _) => Commit();
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Commit(); };
        Closing += (_, _) => Commit();
        Row(label, box);
    }

    void ColorRow(string label, Func<string> get, Action<string> set)
    {
        // A plain swatch: themed buttons repaint their background on hover.
        var swatch = new Border { Height = 28, CornerRadius = new CornerRadius(6), Cursor = System.Windows.Input.Cursors.Hand };
        void Paint() => swatch.Background = Ui.Brush(Ui.Color(get(), Colors.Gray));
        Paint();
        swatch.MouseLeftButtonUp += (_, _) =>
        {
            var c = Ui.Color(get(), Colors.Gray);
            using var dialog = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
            if (dialog.ShowDialog() != Forms.DialogResult.OK) return;
            set($"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}");
            Paint();
            _apply();
        };
        Row(label, swatch);
    }
}
