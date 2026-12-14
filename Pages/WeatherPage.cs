using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Ilot.Core;
using Ilot.Services;

namespace Ilot.Pages;

public class WeatherPage : Grid, IIslandPage
{
    static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    static readonly FontFamily Symbols = new("Segoe UI Emoji, Segoe UI Symbol");

    readonly WeatherService _service = new();
    readonly TextBlock _icon = Text(40), _temperature = Text(34, true), _place = Text(15, true);
    readonly TextBlock _label = Text(13), _details = Text(12), _message = Text(13);
    readonly UniformGrid _days = new() { Rows = 1, Margin = new Thickness(0, 14, 0, 0) };
    readonly StackPanel _content = new();
    string _city = "";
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

    public void ApplySettings(Settings s) => _city = s.WeatherCity.Trim();

    // Asks the service only while the page is on screen.
    public void SetActive(bool active)
    {
        if (active == (_running != null)) return;
        if (!active) { _running!.Cancel(); _running = null; return; }
        _running = new();
        _ = LoadAsync(_city, _running.Token);
    }

    async Task LoadAsync(string city, CancellationToken ct)
    {
        if (city == "") { Say("Indiquez votre ville dans les réglages d'Ilot"); return; }
        if (_days.Children.Count == 0) Say("Chargement…");
        try
        {
            var found = await _service.GetAsync(city, ct);
            if (ct.IsCancellationRequested) return;
            if (found is { } f) Show(f.Place.Name, f.Report);
            else Say($"Ville introuvable : {city}");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception e)
        {
            Log.Write("Météo : " + e.Message);
            if (!ct.IsCancellationRequested) Say("Météo indisponible pour le moment");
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
        (_icon.Text, _label.Text) = Weather.Describe(r.Code);
        _temperature.Text = $"{r.Temperature:0}°";
        _place.Text = place;
        _details.Text = $"Ressenti {r.FeelsLike:0}° · Humidité {r.Humidity} % · Vent {r.Wind:0} km/h";

        _days.Children.Clear();
        foreach (var d in r.Days)
        {
            TextBlock name = Text(12), icon = Text(20), max = Text(13, true), min = Text(12);
            name.Text = d.Date == r.Days[0].Date ? "Auj." : d.Date.ToString("ddd", Fr);
            icon.Text = Weather.Describe(d.Code).Icon;
            icon.FontFamily = Symbols;
            icon.Margin = new Thickness(0, 3, 0, 3);
            max.Text = $"{d.Max:0}°";
            min.Text = $"{d.Min:0}°";
            name.Foreground = min.Foreground = Ui.DimText;
            var day = new StackPanel();
            foreach (var t in new[] { name, icon, max, min }) { t.HorizontalAlignment = HorizontalAlignment.Center; day.Children.Add(t); }
            _days.Children.Add(day);
        }
    }
}
