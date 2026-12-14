using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace Ilot;

// Texts are written in French in the code and translated by Languages/<code>.json.
// To add a language: a file with the same keys, and a line in Languages.
public sealed class Lang : INotifyPropertyChanged
{
    public static readonly (string Code, string Name)[] Languages =
        [("fr", "Français"), ("en", "English"), ("es", "Español"), ("pt", "Português (Brasil)"), ("de", "Deutsch")];

    static readonly Lang Instance = new();
    static readonly CultureInfo Windows = CultureInfo.CurrentUICulture, Region = CultureInfo.CurrentCulture;
    static Dictionary<string, string> _texts = [];

    public static string Code { get; private set; } = "fr";
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("fr-FR");

    public event PropertyChangedEventHandler? PropertyChanged;

    // Read by the bindings below, only to know when the language changes.
    public string Current => Code;

    // Empty or unknown: the language of Windows, or English when Ilot does not speak it.
    public static void Use(string setting)
    {
        bool Known(string code) => Languages.Any(l => l.Code == code);
        var code = Known(setting) ? setting : Known(Windows.TwoLetterISOLanguageName) ? Windows.TwoLetterISOLanguageName : "en";
        if (code == Code) return;
        _texts = code == "fr" ? [] : Read(code);
        Code = code;
        // Keep the regional habits of the user when they are in the same language.
        Culture = Region.TwoLetterISOLanguageName == code ? Region
            : CultureInfo.GetCultureInfo(code switch { "en" => "en-GB", "pt" => "pt-BR", "es" => "es-ES", "de" => "de-DE", _ => "fr-FR" });
        Instance.PropertyChanged?.Invoke(Instance, new(nameof(Current)));
    }

    public static Dictionary<string, string> Read(string code)
    {
        using var file = typeof(Lang).Assembly.GetManifestResourceStream(code + ".json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
    }

    public static string T(string french) => _texts.GetValueOrDefault(french, french);
    public static string T(string french, params object?[] values) => string.Format(Culture, T(french), values);

    // Keeps a property translated, whenever the language changes.
    public static void Follow(FrameworkElement element, DependencyProperty property, string french) =>
        element.SetBinding(property, Binding(french));

    internal static Binding Binding(string french) => new(nameof(Current)) { Source = Instance, Converter = new Translator(), ConverterParameter = french };

    class Translator : IValueConverter
    {
        public object Convert(object value, Type type, object french, CultureInfo culture) => T((string)french);
        public object ConvertBack(object value, Type type, object french, CultureInfo culture) => throw new NotSupportedException();
    }
}

// The same in XAML, with {local:Tr}.
public class TrExtension(string french) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider services) => Lang.Binding(french).ProvideValue(services);
}
