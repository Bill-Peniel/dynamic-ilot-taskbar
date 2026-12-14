using System.IO;

namespace Ilot.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "ilot-tests-" + Guid.NewGuid());
    string File_ => Path.Combine(_folder, "settings.json");
    SettingsStore Store => new(_folder);

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Fact]
    public void First_run_gives_defaults() => Assert.Equal(new Settings().Accent, Store.Load().Accent);

    [Fact]
    public void Saved_settings_come_back()
    {
        Assert.True(Store.Save(new() { Accent = "#112233", BarStyle = BarStyle.Neon, BarItems = [BarItem.Clock] }));
        var s = Store.Load();
        Assert.Equal(("#112233", BarStyle.Neon), (s.Accent, s.BarStyle));
        Assert.Equal([BarItem.Clock], s.BarItems);
        Assert.False(File.Exists(File_ + ".tmp"));
    }

    [Theory, InlineData(""), InlineData("{ \"Accent\": \"#11"), InlineData("null"), InlineData("{ \"BarStyle\": \"Nope\" }")]
    public void Damaged_file_falls_back_to_the_backup(string content)
    {
        Store.Save(new() { Accent = "#000001" });
        Store.Save(new() { Accent = "#000002" });
        File.WriteAllText(File_, content);
        Assert.Equal("#000001", Store.Load().Accent);

        // The good backup must survive the next save and a second accident.
        Store.Save(new() { Accent = "#000003" });
        File.WriteAllText(File_, content);
        Assert.Equal("#000001", Store.Load().Accent);
    }

    [Fact]
    public void Damaged_file_without_backup_gives_defaults_and_is_set_aside()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(File_, "garbage");
        Assert.Equal(new Settings().Accent, Store.Load().Accent);
        Assert.Equal("garbage", File.ReadAllText(Path.Combine(_folder, "settings.damaged.json")));
    }

    [Fact]
    public void Failed_save_is_reported_not_thrown()
    {
        Store.Save(new());
        using var locked = new FileStream(File_, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.False(Store.Save(new()));
    }

    [Fact]
    public void Null_icon_list_is_tolerated()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(File_, "{ \"BarItems\": null }");
        Assert.Empty(Store.Load().BarItems);
    }
}
