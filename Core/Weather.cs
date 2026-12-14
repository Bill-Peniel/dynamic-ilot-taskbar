using System.Globalization;
using System.Text.Json;

namespace Ilot.Core;

public record DayForecast(DateTime Date, int Code, double Min, double Max);
public record WeatherReport(double Temperature, double FeelsLike, int Humidity, double Wind, int Code, IReadOnlyList<DayForecast> Days);
public record Place(string Name, double Latitude, double Longitude);

// Reads the Open-Meteo answers. No network here.
public static class Weather
{
    public static Place? ParsePlace(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) return null;
        var r = results[0];
        return new(r.GetProperty("name").GetString() ?? "", r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble());
    }

    public static WeatherReport ParseReport(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var now = doc.RootElement.GetProperty("current");
        var daily = doc.RootElement.GetProperty("daily");
        var days = daily.GetProperty("time").EnumerateArray().Select((t, i) => new DayForecast(
            DateTime.ParseExact(t.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            daily.GetProperty("weather_code")[i].GetInt32(),
            daily.GetProperty("temperature_2m_min")[i].GetDouble(),
            daily.GetProperty("temperature_2m_max")[i].GetDouble())).ToList();
        return new(
            now.GetProperty("temperature_2m").GetDouble(), now.GetProperty("apparent_temperature").GetDouble(),
            (int)Math.Round(now.GetProperty("relative_humidity_2m").GetDouble()), now.GetProperty("wind_speed_10m").GetDouble(),
            now.GetProperty("weather_code").GetInt32(), days);
    }

    // WMO weather codes. The labels are translated by the caller.
    public static (string Icon, string Label) Describe(int code) => code switch
    {
        0 => ("☀", "Ciel dégagé"),
        1 => ("🌤", "Plutôt dégagé"),
        2 => ("⛅", "Partiellement nuageux"),
        3 => ("☁", "Couvert"),
        45 or 48 => ("🌫", "Brouillard"),
        >= 51 and <= 57 => ("🌦", "Bruine"),
        >= 61 and <= 67 => ("🌧", "Pluie"),
        >= 71 and <= 77 => ("❄", "Neige"),
        >= 80 and <= 82 => ("🌦", "Averses"),
        85 or 86 => ("❄", "Averses de neige"),
        >= 95 and <= 99 => ("⛈", "Orage"),
        _ => ("☁", "Temps variable"),
    };
}
