using System.Diagnostics;
using Etodo.Core.Downloading;
using Etodo.Core.Processes;
using Etodo.Core.Tools;
using Xunit.Abstractions;

namespace Etodo.Core.Tests.Live;

public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("ETODO_LIVE") != "1") Skip = "Canlı test: ETODO_LIVE=1 gerekir";
        else if (!OperatingSystem.IsWindows()) Skip = "Yalnız Windows";
    }
}

/// Gerçek internetle: araçları kurar, sürümlerini yazdırır, gerçek dosya indirir.
[Trait("Category", "Live")]
public sealed class LiveTests(ITestOutputHelper output)
{
    private static readonly Uri DirectMp4 = new("https://www.w3schools.com/html/mov_bbb.mp4");
    private static readonly Uri YouTube = new("https://www.youtube.com/watch?v=jNQXAC9IVRw");
    private static readonly Dictionary<string, string> NoEnv = [];

    [LiveFact]
    public async Task InstallsAllToolsAndDownloads()
    {
        var temp = Path.Combine(Path.GetTempPath(), "etodo-live-" + Guid.NewGuid().ToString("N"));
        var runner = new SystemProcessRunner();
        var manager = new ToolManager(Path.Combine(temp, "veri"), new HttpFetcher(), runner);

        var current = ToolKind.Python;
        try { await manager.InstallMissingAsync((k, _) => current = k, CancellationToken.None); }
        catch (UserFacingException e)
        {
            Assert.Fail($"{current} kurulamadı: {e.Error.Kind}\n{e.Error.Details}\n{e.InnerException}");
        }
        foreach (var s in manager.Status())
        {
            output.WriteLine($"{s.Kind.DisplayName()} {s.InstalledVersion} — {s.Source} (hazır: {s.IsReady})");
            Assert.True(s.IsReady, $"{s.Kind} hazır değil");
        }

        var paths = manager.Paths;
        await PrintVersion(paths.YtDlp.Executable, ["--version"]);
        await PrintVersion(paths.YtDlp.Executable, [.. paths.YtDlp.PrefixArguments, "--version"]);
        await PrintVersion(paths.GalleryDl.Executable, [.. paths.GalleryDl.PrefixArguments, "--version"]);
        await PrintVersion(Path.Combine(paths.FfmpegDir, "ffmpeg.exe"), ["-version"]);
        await PrintVersion(Path.Combine(paths.FfmpegDir, "ffprobe.exe"), ["-version"]);
        await PrintVersion(paths.Deno, ["--version"]);

        Assert.Empty(await manager.UpdateAllAsync(CancellationToken.None));

        var downloader = new Downloader(runner, paths);
        await DownloadsDirectMp4(downloader, Path.Combine(temp, "İndirilenler"));
        await DownloadsDirectMp4(downloader, Path.Combine(temp, "Çağrı Klasörü"));
        // CI makinesinde tarayıcı yok: çerez sorusuna "hayır" denir, asıl hata (ör. bot kontrolü) görünür.
        var noCookies = new Downloader(runner, paths, _ => Task.FromResult(false));
        var youTubeWorks = await TriesYouTube(noCookies, Path.Combine(temp, "YouTube"));
        await CancelLeavesNothingBehind(noCookies, Path.Combine(temp, "İptal"), youTubeWorks);
    }

    private async Task PrintVersion(string exe, string[] args)
    {
        var r = await new SystemProcessRunner().RunAsync(exe, args, NoEnv, _ => { }, CancellationToken.None);
        var first = (r.Stdout + r.Stderr).Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        output.WriteLine($"SÜRÜM {Path.GetFileName(exe)} {string.Join(' ', args)} → {first}");
        Assert.True(r.ExitCode == 0, $"{exe} {string.Join(' ', args)} çıkış kodu {r.ExitCode}: {r.Stderr}");
    }

    private async Task DownloadsDirectMp4(Downloader d, string destination)
    {
        var request = new DownloadRequest(DirectMp4, Site.Other, new MediaFormat.Video(null), destination, Browser.Firefox);
        IReadOnlyList<string> files = [];
        try { files = await d.DownloadAsync(request, _ => { }, CancellationToken.None); }
        catch (UserFacingException e) { Assert.Fail($"w3schools indirmesi düştü: {e.Error.Kind}\n{d.LastErrorOutput}"); }
        var mp4 = Assert.Single(files, f => f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase));
        output.WriteLine($"İNDİRİLDİ {mp4} ({new FileInfo(mp4).Length} bayt)");
        Assert.True(new FileInfo(mp4).Length > 100_000);
        Assert.StartsWith(Path.Combine(destination, "Etodo", "Diğer", "w3schools.com") + Path.DirectorySeparatorChar, mp4);
    }

    /// YouTube CI makinelerinin IP'lerine bot kontrolü uygulayabilir; o durumda atlanır.
    private async Task<bool> TriesYouTube(Downloader d, string destination)
    {
        var request = new DownloadRequest(YouTube, Site.YouTube, new MediaFormat.Video(360), destination, Browser.Firefox);
        try
        {
            var files = await d.DownloadAsync(request, _ => { }, CancellationToken.None);
            Assert.NotEmpty(files);
            foreach (var f in files) Assert.True(File.Exists(f), f);
            output.WriteLine($"YOUTUBE İNDİRİLDİ {string.Join(", ", files)}");
            return true;
        }
        catch (UserFacingException e) when (e.Error.Kind == ErrorKind.YouTubeBotCheck)
        {
            output.WriteLine("YOUTUBE ATLANDI: bot kontrolü");
            return false;
        }
        catch (UserFacingException e)
        {
            Assert.Fail($"YouTube indirmesi düştü: {e.Error.Kind}\n{d.LastErrorOutput}");
            return false;
        }
    }

    private async Task CancelLeavesNothingBehind(Downloader d, string destination, bool useYouTube)
    {
        var request = useYouTube
            ? new DownloadRequest(YouTube, Site.YouTube, new MediaFormat.Video(360), destination, Browser.Firefox)
            : new DownloadRequest(DirectMp4, Site.Other, new MediaFormat.Video(null), destination, Browser.Firefox);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var e = await Assert.ThrowsAsync<UserFacingException>(() => d.DownloadAsync(request, _ => { }, cts.Token));
        Assert.Equal(ErrorKind.Cancelled, e.Error.Kind);

        var root = Path.Combine(destination, "Etodo");
        var partials = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".part", StringComparison.OrdinalIgnoreCase) || f.Contains(".part-")).ToList()
            : [];
        Assert.Empty(partials);

        await Task.Delay(500);
        Assert.Empty(Process.GetProcessesByName("ffmpeg"));
        output.WriteLine($"İPTAL TAMAM ({(useYouTube ? "YouTube" : "w3schools")})");
    }
}
