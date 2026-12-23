using Etodo.Core;
using Etodo.Presentation.Settings;
using Etodo.Presentation.Tests.Fakes;

namespace Etodo.Presentation.Tests;

internal static class Samples
{
    public const string YouTube = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
    public const string Instagram = "https://www.instagram.com/reel/ABC123/";

    public static MediaInfo Info(string title = "İstanbul'da Bir Gün", IReadOnlyList<int>? heights = null, double? duration = 768) =>
        new(title, "Gezgin Kamera", duration, null, heights ?? [2160, 1080, 720, 480]);

    /// yt-dlp çıktısı gibi: 4K AV1, altı H.264, ayrı M4A ses; süre 12:48.
    public static MediaInfo SizedInfo(string extraFormats = "") => MediaInfo.Parse(System.Text.Encoding.UTF8.GetBytes($$"""
        {"title":"İstanbul'da Bir Gün","uploader":"Gezgin Kamera","duration":768,"formats":[
         {"height":2160,"width":3840,"vcodec":"av01.0.12M.08","acodec":"none","filesize":1150000000},
         {"height":1080,"width":1920,"vcodec":"avc1.640028","acodec":"none","filesize":300000000},
         {"height":720,"width":1280,"vcodec":"avc1.4d401f","acodec":"none","filesize":150000000},
         {"height":480,"width":854,"vcodec":"avc1.4d401e","acodec":"none","filesize":75000000},
         {{extraFormats}}
         {"vcodec":"none","acodec":"mp4a.40.2","filesize":10000000}]}
        """));

    public static async Task<Kit> Previewing(MediaInfo info, string link = YouTube, Etodo.Presentation.Settings.AppSettings? settings = null)
    {
        var k = await Ready(settings);
        k.Downloader.Fetch = (_, _) => Task.FromResult<Etodo.Core.Downloading.FetchResult>(new Etodo.Core.Downloading.FetchResult.Media(info));
        k.Model.Link = link;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        return k;
    }

    public sealed record Kit(MainViewModel Model, FakeToolManager Tools, FakeDownloader Downloader, MemorySettingsStore Store, FakePlatform Platform);

    public static Kit Make(AppSettings? settings = null, Action<FakeToolManager>? tools = null, Func<DateTimeOffset>? now = null)
    {
        // Gerçek pencerede değişiklikler tek iş parçacığında sırayla işlenir; testte de sıralı kalsın diye bağlam yok.
        SynchronizationContext.SetSynchronizationContext(null);
        var store = new MemorySettingsStore { Settings = settings ?? new AppSettings { DisclaimerAccepted = true } };
        var t = new FakeToolManager();
        tools?.Invoke(t);
        var d = new FakeDownloader();
        var p = new FakePlatform();
        var m = new MainViewModel(store, p, t, (_, before) => { d.BeforeCookies = before; return d; })
        {
            Now = now ?? (() => DateTimeOffset.Now),
            FetchDelay = TimeSpan.Zero,
            ToastDuration = TimeSpan.FromSeconds(30),
            PeriodicInterval = TimeSpan.FromHours(1),
        };
        return new(m, t, d, store, p);
    }

    public static async Task<Kit> Ready(AppSettings? settings = null, Action<FakeToolManager>? tools = null, Func<DateTimeOffset>? now = null)
    {
        var k = Make(settings, tools, now);
        await k.Model.PrepareToolsAsync();
        Assert.Equal(ToolsState.Ready, k.Model.ToolsState);
        return k;
    }

    public static async Task WaitFor(Func<bool> condition, int ms = 3000)
    {
        for (var waited = 0; !condition(); waited += 10)
        {
            if (waited > ms) Assert.Fail("Beklenen durum gelmedi");
            await Task.Delay(10);
        }
    }
}
