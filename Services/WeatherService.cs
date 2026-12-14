using System.Globalization;
using System.Net.Http;
using Ilot.Core;

namespace Ilot.Services;

// open-meteo.com: free, no account. The only part of Ilot that uses the Internet, off by default.
public class WeatherService
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(30);

    string? _city, _language;
    Place? _place;
    WeatherReport? _report;
    DateTime _at;

    // Null when the city is unknown. Throws when the service cannot be reached.
    public async Task<(Place Place, WeatherReport Report)?> GetAsync(string city, string language, CancellationToken ct)
    {
        if (city != _city || language != _language) (_city, _language, _place, _report) = (city, language, null, null);
        if (_place == null)
        {
            var found = Weather.ParsePlace(await Http.GetStringAsync(
                $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1&language={language}", ct));
            if (found == null) return null;
            _place = found;
        }
        if (_report == null || DateTime.Now - _at > Fresh)
        {
            _report = Weather.ParseReport(await Http.GetStringAsync(string.Create(CultureInfo.InvariantCulture,
                $"https://api.open-meteo.com/v1/forecast?latitude={_place.Latitude}&longitude={_place.Longitude}&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5"), ct));
            _at = DateTime.Now;
        }
        return (_place, _report);
    }
}
