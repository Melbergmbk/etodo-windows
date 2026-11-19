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

    public sealed record Kit(MainViewModel Model, FakeToolManager Tools, FakeDownloader Downloader, MemorySettingsStore Store, FakePlatform Platform);

    public static Kit Make(AppSettings? settings = null, Action<FakeToolManager>? tools = null)
    {
        var store = new MemorySettingsStore { Settings = settings ?? new AppSettings { DisclaimerAccepted = true } };
        var t = new FakeToolManager();
        tools?.Invoke(t);
        var d = new FakeDownloader();
        var p = new FakePlatform();
        var m = new MainViewModel(store, p, t, (_, before) => { d.BeforeCookies = before; return d; })
        {
            FetchDelay = TimeSpan.Zero,
            ToastDuration = TimeSpan.FromSeconds(30),
            PeriodicInterval = TimeSpan.FromHours(1),
        };
        return new(m, t, d, store, p);
    }

    public static async Task<Kit> Ready(AppSettings? settings = null, Action<FakeToolManager>? tools = null)
    {
        var k = Make(settings, tools);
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
