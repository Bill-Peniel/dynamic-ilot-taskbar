using Ilot.Core;
using Ilot.Services;

namespace Ilot.Tests;

public class WeatherTests
{
    [Fact]
    public void Reads_a_forecast()
    {
        var r = Weather.ParseReport("""
            {"current":{"time":"2026-01-01T12:00","temperature_2m":29.4,"apparent_temperature":33,"relative_humidity_2m":74,"weather_code":2,"wind_speed_10m":12.6},
             "daily":{"time":["2026-01-01","2026-01-02"],"weather_code":[2,95],"temperature_2m_max":[31.2,30],"temperature_2m_min":[24.1,23.9]}}
            """);
        Assert.Equal((29.4, 33.0, 74, 12.6, 2), (r.Temperature, r.FeelsLike, r.Humidity, r.Wind, r.Code));
        Assert.Equal([new(new(2026, 1, 1), 2, 24.1, 31.2), new(new(2026, 1, 2), 95, 23.9, 30)], r.Days);
    }

    [Fact]
    public void Reads_a_place() => Assert.Equal(new Place("Paris", 48.85, 2.35),
        Weather.ParsePlace("""{"results":[{"name":"Paris","latitude":48.85,"longitude":2.35,"country":"France"}]}"""));

    [Theory, InlineData("{}"), InlineData("""{"results":[]}""")]
    public void Unknown_place_is_null(string json) => Assert.Null(Weather.ParsePlace(json));

    [Theory, InlineData(0), InlineData(63), InlineData(99), InlineData(1234)]
    public void Every_code_has_a_label(int code) => Assert.NotEmpty(Weather.Describe(code).Label);

    [Fact]
    public void Package_family_becomes_a_short_name() =>
        Assert.Equal("WindowsCamera", PrivacyService.PackageName("Microsoft.WindowsCamera_8wekyb3d8bbwe"));
}
