using Etodo.Core;
using Etodo.Presentation.Settings;

namespace Etodo.Presentation.Tests;

public class SettingsStoreTests
{
    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), $"etodo-ayar-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public void RoundTrips()
    {
        var dir = TempDir();
        var s = new AppSettings
        {
            Browser = Browser.Edge, DisclaimerAccepted = true, CookieNoticeShown = true, FormatKind = "audio",
            VideoHeight = 720, AudioKbps = 128, Subtitles = true, Destination = @"D:\Arşiv", RecentFolders = [@"D:\Arşiv", @"C:\İndir"],
        };
        new JsonSettingsStore(dir).Save(s);
        var back = new JsonSettingsStore(dir).Load();
        Assert.Equal(s with { RecentFolders = back.RecentFolders }, back);
        Assert.Equal(s.RecentFolders, back.RecentFolders);
    }

    [Fact]
    public void MissingFileGivesDefaults()
    {
        var d = new AppSettings();
        var loaded = new JsonSettingsStore(TempDir()).Load();
        Assert.Equal(d, loaded with { RecentFolders = d.RecentFolders });
        Assert.Empty(loaded.RecentFolders);
    }

    [Fact]
    public void CorruptFileGivesDefaults()
    {
        var dir = TempDir();
        File.WriteAllText(Path.Combine(dir, "settings.json"), "{bozuk");
        var loaded = new JsonSettingsStore(dir).Load();
        Assert.Equal(Browser.Firefox, loaded.Browser);
        Assert.Equal(192, loaded.AudioKbps);
        Assert.Empty(loaded.RecentFolders);
    }

    [Fact]
    public void HistoryRoundTrips()
    {
        var dir = TempDir();
        var record = new DownloadRecord(Guid.NewGuid(), "Başlık", "1080p", "https://youtu.be/x", Site.YouTube,
            new MediaFormat.Video(1080), false, [@"C:\a.mp4"], DateTimeOffset.Parse("2026-11-20T10:00:00+03:00"));
        new JsonSettingsStore(dir).SaveHistory([record]);
        Assert.Equal([record], new JsonSettingsStore(dir).LoadHistory());
    }

    [Fact]
    public void WriteIsAtomic()
    {
        var dir = TempDir();
        new JsonSettingsStore(dir).Save(new AppSettings { AudioKbps = 320 });
        Assert.Equal(["settings.json"], Directory.GetFiles(dir).Select(Path.GetFileName));
    }

    [Fact]
    public void CreatesMissingFolder()
    {
        var dir = Path.Combine(TempDir(), "yok", "Etodo");
        new JsonSettingsStore(dir).Save(new AppSettings());
        Assert.True(File.Exists(Path.Combine(dir, "settings.json")));
    }

    [Fact]
    public void UnwritableFolderDoesNotCrash()
    {
        // Klasör yerine dosya: yazma IOException verir (disk dolu, izin yok gibi).
        var blocker = Path.Combine(Path.GetTempPath(), $"etodo-engel-{Guid.NewGuid():N}");
        File.WriteAllText(blocker, "x");
        var store = new Etodo.Presentation.Settings.JsonSettingsStore(blocker);
        store.Save(new Etodo.Presentation.Settings.AppSettings());
        store.SaveHistory([]);
        File.Delete(blocker);
    }
}
