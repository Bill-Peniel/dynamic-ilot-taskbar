using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Ilot.Core;
using Ilot.Services;
using static Ilot.Lang;

namespace Ilot.Pages;

public class WeatherPage : Grid, IIslandPage
{
    static readonly FontFamily Symbols = new("Segoe UI Emoji, Segoe UI Symbol");

    readonly WeatherService _service = new();
    readonly TextBlock _icon = Text(40), _temperature = Text(34, true), _place = Text(15, true);
    readonly TextBlock _label = Text(13), _details = Text(12), _message = Text(13);
    readonly UniformGrid _days = new() { Rows = 1, Margin = new Thickness(0, 14, 0, 0) };
    readonly StackPanel _content = new();
    string _city = "", _language = "fr";
    CancellationTokenSource? _running;

    public FrameworkElement View => this;
    public bool IsWanted(Settings s) => s.ShowWeather;

    public WeatherPage()
    {
        Width = 380;
        Height = 156;
        _icon.FontFamily = Symbols;
        _icon.Margin = new Thickness(0, 0, 12, 0);
        _label.Foreground = _details.Foreground = _message.Foreground = Ui.DimText;
        _message.HorizontalAlignment = HorizontalAlignment.Center;

        var words = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var t in new[] { _place, _label, _details }) words.Children.Add(t);
        var now = new DockPanel();
        foreach (var e in new UIElement[] { _icon, _temperature, words }) now.Children.Add(e);
        _content.Children.Add(now);
        _content.Children.Add(_days);
        Children.Add(_content);
        Children.Add(_message);
        Say("");
    }

    static TextBlock Text(double size, bool strong = false) => new()
    {
        FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
    };

    public void ApplySettings(Settings s) => (_city, _language) = (s.WeatherCity.Trim(), s.WeatherCityLanguage);

    // Asks the service only while the page is on screen.
    public void SetActive(bool active)
    {
        if (active == (_running != null)) return;
        if (!active) { _running!.Cancel(); _running = null; return; }
        _running = new();
        _ = LoadAsync(_city, _language, _running.Token);
    }

    async Task LoadAsync(string city, string language, CancellationToken ct)
    {
        if (city == "") { Say(T("Indiquez votre ville dans les réglages d'Ilot")); return; }
        if (_days.Children.Count == 0) Say(T("Chargement…"));
        try
        {
            var found = await _service.GetAsync(city, language, ct);
            if (ct.IsCancellationRequested) return;
            if (found is { } f) Show(f.Place.Name, f.Report);
            else Say(T("Ville introuvable : {0}", city));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception e)
        {
            Log.Write("Météo : " + e.Message);
            if (!ct.IsCancellationRequested) Say(T("Météo indisponible pour le moment"));
        }
    }

    void Say(string text)
    {
        _days.Children.Clear();
        _message.Text = text;
        _content.Visibility = Visibility.Collapsed;
    }

    void Show(string place, WeatherReport r)
    {
        _message.Text = "";
        _content.Visibility = Visibility.Visible;
        var (icon, label) = Weather.Describe(r.Code);
        _icon.Text = icon;
        _label.Text = T(label);
        _temperature.Text = $"{r.Temperature:0}°";
        _place.Text = place;
        _details.Text = T("Ressenti {0:0}° · Humidité {1} % · Vent {2:0} km/h", r.FeelsLike, r.Humidity, r.Wind);

        _days.Children.Clear();
        foreach (var d in r.Days)
        {
            TextBlock name = Text(12), sky = Text(20), max = Text(13, true), min = Text(12);
            name.Text = d.Date == r.Days[0].Date ? T("Auj.") : d.Date.ToString("ddd", Culture);
            sky.Text = Weather.Describe(d.Code).Icon;
            sky.FontFamily = Symbols;
            sky.Margin = new Thickness(0, 3, 0, 3);
            max.Text = $"{d.Max:0}°";
            min.Text = $"{d.Min:0}°";
            name.Foreground = min.Foreground = Ui.DimText;
            var day = new StackPanel();
            foreach (var t in new[] { name, sky, max, min }) { t.HorizontalAlignment = HorizontalAlignment.Center; day.Children.Add(t); }
            _days.Children.Add(day);
        }
    }
}
