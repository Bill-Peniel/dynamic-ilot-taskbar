using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ilot;

// settings.json, written atomically, with the previous version kept as a backup.
public class SettingsStore(string folder, Action<object?>? log = null)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    readonly string _file = Path.Combine(folder, "settings.json");
    readonly string _backup = Path.Combine(folder, "settings.bak.json");

    public static SettingsStore Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ilot"), Log.Write);

    public Settings Load()
    {
        if (TryRead(_file) is { } settings) return settings;
        // Set the damaged file aside: saving would otherwise turn it into the backup.
        try { if (File.Exists(_file)) File.Move(_file, Path.Combine(folder, "settings.damaged.json"), true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log?.Invoke(e); }
        return TryRead(_backup) ?? new();
    }

    public bool Save(Settings settings)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var temp = _file + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create))
            {
                JsonSerializer.Serialize(stream, settings, Json);
                stream.Flush(true); // on disk before it replaces the old one
            }
            if (File.Exists(_file)) File.Replace(temp, _file, _backup);
            else File.Move(temp, _file);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log?.Invoke(e); return false; }
    }

    Settings? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Json);
            if (settings != null) // "null" in a hand-edited file
            {
                settings.BarItems ??= [];
                settings.ShelfFiles ??= [];
                settings.WeatherCity ??= "";
                settings.WeatherCityLanguage ??= "fr";
                settings.Language ??= "";
            }
            return settings;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { log?.Invoke(e); return null; }
    }
}
