using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static Ilot.Lang;

namespace Ilot.SettingsUi;

// Every change is applied at once; the caller saves and applies.
public partial class SettingsWindow : Window
{
    const string Repository = "https://github.com/Bill-Peniel/dynamic-ilot-taskbar";

    readonly Settings _settings;
    readonly Action _quit;
    readonly DispatcherTimer _pending = new() { Interval = TimeSpan.FromMilliseconds(60) };
    readonly List<SettingsForm> _forms = [];

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    public SettingsWindow(Settings settings, Action apply, Action quit)
    {
        InitializeComponent();
        _settings = settings;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 40);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 40);

        // Sliders fire dozens of changes per second: group them.
        void Flush() { if (!_pending.IsEnabled) return; _pending.Stop(); apply(); }
        _pending.Tick += (_, _) => Flush();
        Closed += (_, _) => Flush();

        _quit = quit;
        RefreshAccent();
        Build(0);
    }

    void Build(int page)
    {
        VersionText.Text = T("Version {0}", typeof(SettingsWindow).Assembly.GetName().Version!.ToString(3));
        _forms.Clear();
        Navigation.Children.Clear();
        AddPage("\uE7F4", T("Île"), IslandPage());
        AddPage("\uE71D", T("Widgets"), WidgetsPage());
        AddPage("\uE90E", T("Barre des tâches"), BarPage());
        AddPage("\uE8FD", T("Icônes de la barre"), BarIconsPage());
        AddPage("\uE713", T("Général"), GeneralPage(_quit));
        ((RadioButton)Navigation.Children[page]).IsChecked = true;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        int dark = 1, caption = 0x141111; // title bar in the window colour (BGR)
        DwmSetWindowAttribute(handle, 20, ref dark, 4);
        DwmSetWindowAttribute(handle, 35, ref caption, 4);
    }

    // ---- Pages ----

    SettingsForm IslandPage()
    {
        var s = _settings;
        var f = Form(T("Île"), T("L'île en haut de l'écran : sa forme, ses couleurs, et quand elle s'efface."));
        Preview(f, () => Previews.Island(s));
        f.Group();
        f.Switch("\uE7B3", T("Afficher l'île"), null, s.IslandEnabled, v => s.IslandEnabled = v);

        var look = f.Group(T("Apparence"));
        FrameworkElement Shape(IslandStyle style) => Previews.Island(new Settings { IslandStyle = style, IslandOpacity = s.IslandOpacity }, 64, 9, false);
        f.Tiles(2, [(IslandStyle.Pill, T("Pilule flottante"), () => Shape(IslandStyle.Pill)), (IslandStyle.Notch, T("Encoche de MacBook"), () => Shape(IslandStyle.Notch))],
            s.IslandStyle, v => s.IslandStyle = v);
        f.Range("\uE81E", T("Opacité du fond"), T("Le texte et les icônes restent nets"), 0.2, 1, s.IslandOpacity, Percent, v => s.IslandOpacity = v);
        f.Switch("\uE740", T("Fond opaque quand l'île est ouverte"), T("Plus lisible sur un fond d'écran clair"), s.IslandSolidWhenOpen, v => s.IslandSolidWhenOpen = v);
        f.Colors("\uE790", T("Couleur d'accent"), T("Utilisée dans l'île et dans cette fenêtre"), () => s.Accent, v => s.Accent = v);

        var hide = f.Group(T("Masquage"));
        f.Switch("\uE962", T("Secouer la souris"), T("Masque l'île, ou la réaffiche"), s.ShakeToHide, v => s.ShakeToHide = v);
        f.Switch("\uE7FC", T("Masquer en plein écran"), T("Pendant les jeux et les vidéos"), s.HideInFullscreen, v => s.HideInFullscreen = v);
        f.EnabledWhen(() => s.IslandEnabled, look, hide);
        return f;
    }

    SettingsForm WidgetsPage()
    {
        var s = _settings;
        var f = Form(T("Widgets"), T("Ce que l'île affiche d'elle-même, et les pages à faire glisser quand elle est ouverte."));
        f.Group(T("Dans l'île"));
        f.Switch("\uE8D6", T("Musique en cours"), T("Titre, pochette et commandes"), s.ShowMedia, v => s.ShowMedia = v);
        f.Switch("\uE767", T("Volume"), T("S'affiche quand il change"), s.ShowVolume, v => s.ShowVolume = v);
        f.Switch("\uEBAA", T("Batterie"), T("Niveau, branchement et alerte à 20 %"), s.ShowBattery, v => s.ShowBattery = v);
        f.Switch("\uEA8F", T("Notifications"), T("Celles de Windows, dès leur arrivée"), s.ShowNotifications, v => s.ShowNotifications = v);
        f.Switch("\uE7FC", T("Jeu en cours"), T("Nom du jeu et temps de partie"), s.ShowGames, v => s.ShowGames = v);
        f.Switch("\uE722", T("Caméra et micro"), T("Un voyant quand une application les utilise"), s.ShowPrivacy, v => s.ShowPrivacy = v);

        f.Group(T("Pages"));
        f.Switch("\uE787", T("Calendrier"), null, s.ShowCalendar, v => s.ShowCalendar = v);
        f.Switch("\uE753", T("Météo"), T("Envoie le nom de la ville à open-meteo.com"), s.ShowWeather, v => s.ShowWeather = v);
        var city = f.Text("\uE909", T("Ville"), T("Validez avec Entrée"), s.WeatherCity, this, v => (s.WeatherCity, s.WeatherCityLanguage) = (v, Lang.Code));
        f.VisibleWhen(() => s.ShowWeather, city);
        f.Switch("\uE7B8", T("Étagère"), T("Gardez des fichiers sous la main en les déposant sur l'île"), s.ShowShelf, v => s.ShowShelf = v);
        f.Switch("\uE9D9", T("Performances"), T("Processeur, mémoire, carte graphique, disque et réseau"), s.ShowSystem, v => s.ShowSystem = v);
        return f;
    }

    SettingsForm BarPage()
    {
        var s = _settings;
        var f = Form(T("Barre des tâches"), T("Une barre centrée, réduite à ses icônes, avec le fond de votre choix."));
        Preview(f, () => Previews.Bar(s));
        f.Group();
        f.Switch("\uE90E", T("Styliser la barre"), T("Désactivé, la barre de Windows reste telle quelle"), s.BarEnabled, v => s.BarEnabled = v);

        var background = f.Group(T("Fond"));
        var styles = new[]
        {
            (BarStyle.LiquidGlass, T("Verre liquide")), (BarStyle.Frosted, T("Givré")), (BarStyle.Gradient, T("Dégradé")), (BarStyle.Aurora, T("Aurore")),
            (BarStyle.Neon, T("Néon")), (BarStyle.Solid, T("Uni")), (BarStyle.Transparent, T("Transparent")),
        };
        f.Tiles(4, [.. styles.Select(t => (t.Item1, t.Item2, (Func<FrameworkElement>)(() => Previews.BarStyleTile(t.Item1, s))))], s.BarStyle, v => s.BarStyle = v);
        f.Colors("\uE790", T("Couleur 1"), null, () => s.BarColor1, v => s.BarColor1 = v);
        f.Colors("\uE790", T("Couleur 2"), null, () => s.BarColor2, v => s.BarColor2 = v);
        f.Choice("\uE768", T("Animation"), null, [T("Aucune"), T("Dégradé mouvant"), T("Respiration")], (int)s.BarAnimation, i => s.BarAnimation = (BarAnimation)i);

        var shape = f.Group(T("Forme"));
        f.Switch("\uE7FB", T("Bordure"), null, s.BarBorder, v => s.BarBorder = v);
        f.Range("\uE71A", T("Arrondi"), null, 0, 24, s.BarRadius, Pixels, v => s.BarRadius = v);
        f.Range("\uE76F", T("Marge autour des icônes"), null, 0, 80, s.BarPadding, Pixels, v => s.BarPadding = v);
        f.Range("\uE81E", T("Opacité des icônes"), null, 0.3, 1, s.BarOpacity, Percent, v => s.BarOpacity = v);
        f.Switch("\uE8B0", T("Icônes plus nettes au survol"), null, s.BarHover, v => s.BarHover = v);
        f.EnabledWhen(() => s.BarEnabled, background, shape);
        return f;
    }

    SettingsForm BarIconsPage()
    {
        var s = _settings;
        var f = Form(T("Icônes de la barre"), T("Les indicateurs qu'Ilot ajoute à côté de vos applications."));
        Preview(f, () => Previews.Bar(s));
        f.VisibleWhen(() => !s.BarEnabled, f.Note(T("Activez « Styliser la barre » dans la rubrique Barre des tâches pour utiliser ces icônes.")));
        var items = f.Group(T("À afficher"));
        foreach (var (item, icon, title, detail) in new[]
        {
            (BarItem.Network, "\uE701", T("Réseau"), null), (BarItem.Volume, "\uE767", T("Volume"), null), (BarItem.Battery, "\uEBAA", T("Batterie"), null),
            (BarItem.BatteryPercent, "\uE94C", T("Pourcentage de batterie"), null), (BarItem.Clock, "\uE823", T("Heure"), null), (BarItem.Date, "\uE787", T("Date"), null),
            (BarItem.HiddenIcons, "\uE70E", T("Flèche"), (string?)T("Fait apparaître les icônes système d'origine")),
        })
            f.Switch(icon, title, detail, s.BarItems.Contains(item), v => { if (v) s.BarItems.Add(item); else s.BarItems.Remove(item); });

        var place = f.Group(T("Emplacement"));
        f.Choice("\uE8AB", T("Position"), null, [T("À gauche"), T("De chaque côté"), T("À droite")],
            s.BarSide switch { BarSide.Left => 0, BarSide.Both => 1, _ => 2 }, i => s.BarSide = i switch { 0 => BarSide.Left, 1 => BarSide.Both, _ => BarSide.Right });
        f.Choice("\uE7C4", T("Zone système d'origine"), T("Heure et icônes de Windows, à droite"), [T("Au survol du coin"), T("Toujours"), T("Jamais")], (int)s.Tray, i => s.Tray = (TrayMode)i);
        f.EnabledWhen(() => s.BarEnabled, items, place);
        return f;
    }

    SettingsForm GeneralPage(Action quit)
    {
        var f = Form(T("Général"), T("Langue, démarrage et informations."));
        f.Group(T("Langue"));
        var languages = new[] { (Code: "", Name: T("Automatique")) }.Concat(Lang.Languages);
        f.Tiles(3, [.. languages.Select(l => (l.Code, l.Name, (Func<FrameworkElement>)(() => Previews.Language(l.Code))))], _settings.Language, SetLanguage);
        f.Group(T("Démarrage"));
        f.Switch("\uE7E8", T("Lancer avec Windows"), null, StartupEntry.Enabled, v => StartupEntry.Enabled = v);
        f.Group(T("À propos"));
        f.Button("\uE943", T("Code source et nouvelles versions"), T("Logiciel libre, licence MIT"), T("Ouvrir GitHub"),
            () => Process.Start(new ProcessStartInfo(Repository + "/releases") { UseShellExecute = true })?.Dispose());
        f.Button("\uE7E8", T("Quitter Ilot"), T("La barre des tâches reprend son aspect normal"), T("Quitter"), quit);
        return f;
    }

    // ---- Plumbing ----

    static string Percent(double v) => T("{0:0} %", v * 100);
    static string Pixels(double v) => $"{v:0} px";

    SettingsForm Form(string title, string subtitle)
    {
        var form = new SettingsForm(this, Changed, title, subtitle);
        _forms.Add(form);
        return form;
    }

    static void Preview(SettingsForm form, Func<FrameworkElement> draw)
    {
        var slot = new Border();
        form.Preview(slot);
        form.OnRefresh(() => slot.Child = draw());
    }

    void Changed()
    {
        RefreshAccent();
        foreach (var f in _forms) f.Refresh();
        if (!_pending.IsEnabled) _pending.Start();
    }

    // The whole window is rebuilt in the new language, once the click is over.
    void SetLanguage(string code)
    {
        _settings.Language = code;
        Lang.Use(code);
        Dispatcher.BeginInvoke(() => Build(Navigation.Children.Count - 1));
    }

    void RefreshAccent()
    {
        var accent = Ui.ReadableOnBlack(Ui.Color(_settings.Accent, Colors.MediumPurple));
        Resources["Accent"] = Ui.Brush(accent);
        Resources["OnAccent"] = Ui.Luminance(accent) > 0.18 ? Brushes.Black : Brushes.White;
    }

    void AddPage(string icon, string title, SettingsForm form)
    {
        var item = new RadioButton { Style = (Style)FindResource("Nav"), Tag = icon, Content = title };
        item.Checked += (_, _) => Open(form.View);
        Navigation.Children.Add(item);
    }

    void Open(FrameworkElement page)
    {
        PageHost.Content = page;
        Scroll.ScrollToTop();
        if (!SystemParameters.ClientAreaAnimation) return;
        var rise = new TranslateTransform();
        PageHost.RenderTransform = rise;
        var time = TimeSpan.FromMilliseconds(200);
        rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
    }
}
