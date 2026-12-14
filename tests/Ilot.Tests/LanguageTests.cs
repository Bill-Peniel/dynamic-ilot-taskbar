using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Ilot.Core;

namespace Ilot.Tests;

public class LanguageTests
{
    static string Root([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));

    // Every French text given to T, Follow or {local:Tr}, and the weather labels.
    static HashSet<string> UsedTexts()
    {
        var folders = new[] { "", "Pages", "SettingsUi" }.Select(f => Path.Combine(Root(), f));
        var code = folders.SelectMany(f => Directory.GetFiles(f, "*.cs").Concat(Directory.GetFiles(f, "*.xaml"))).Select(File.ReadAllText);
        var pattern = new Regex("""\bT\("((?:[^"\\]|\\.)*)"|Follow\([^"\n]*"([^"]*)"|local:Tr '([^']*)'""");
        var used = code.SelectMany(c => pattern.Matches(c)).Select(m => m.Groups.Values.Skip(1).First(g => g.Success).Value).ToHashSet();
        used.UnionWith(Enumerable.Range(0, 101).Select(c => Weather.Describe(c).Label));
        return used;
    }

    public static TheoryData<string> Translated => [.. Lang.Languages.Select(l => l.Code).Where(c => c != "fr")];

    [Theory, MemberData(nameof(Translated))]
    public void Every_text_is_translated_and_none_is_left_over(string code)
    {
        var used = UsedTexts();
        var known = Lang.Read(code);
        Assert.True(used.Count > 100);
        Assert.Empty(used.Except(known.Keys));
        Assert.Empty(known.Keys.Except(used));
        Assert.DoesNotContain(known.Values, string.IsNullOrWhiteSpace);
    }

    [Theory, MemberData(nameof(Translated))]
    public void Translations_keep_the_same_placeholders(string code)
    {
        static string Holes(string text) => string.Join(" ", Regex.Matches(text, @"\{[^}]*\}").Select(m => m.Value).Order());
        Assert.All(Lang.Read(code), t => Assert.Equal(Holes(t.Key), Holes(t.Value)));
    }

    [Fact]
    public void Switching_changes_texts_and_numbers()
    {
        try
        {
            Lang.Use("de");
            Assert.Equal("Wird geladen", Lang.T("En charge"));
            Assert.Equal("1,5 MB/s", Lang.T("{0:0.0} Mo/s", 1.5));
            Lang.Use("en");
            Assert.Equal("1.5 MB/s", Lang.T("{0:0.0} Mo/s", 1.5));
            Lang.Use("xx"); // unknown: follows Windows
            Assert.Contains(Lang.Code, Lang.Languages.Select(l => l.Code));
        }
        finally { Lang.Use("fr"); }
        Assert.Equal("En charge", Lang.T("En charge"));
    }
}
