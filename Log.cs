using System.IO;

namespace Ilot;

static class Log
{
    static string? _last;

    public static void Write(object? o)
    {
        var text = $"{o}";
        if (text == _last) return; // a failing timer would flood the file
        _last = text;
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ilot");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "ilot.log"), $"{DateTime.Now:s} {text}{Environment.NewLine}");
        }
        catch (IOException) { }
    }
}
