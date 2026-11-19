using Etodo.Core.Downloading;
using Etodo.Core.Processes;
using Etodo.Core.Tests.Fakes;

namespace Etodo.Core.Tests;

public class DownloaderTests
{
    private static readonly ToolPaths Tools = new(
        new ToolCommand(@"C:\t\python.exe", ["-I", "-m", "yt_dlp"]),
        new ToolCommand(@"C:\t\python.exe", ["-I", "-m", "gallery_dl"]),
        @"C:\t\ffmpeg", @"C:\t\deno.exe");

    private const string Tweet = "https://x.com/nasa/status/1";
    private const string Cookies = "--cookies-from-browser";

    private static bool IsYtDlp(string _, IReadOnlyList<string> a) => a.Contains("yt_dlp");
    private static bool IsGallery(string _, IReadOnlyList<string> a) => a.Contains("gallery_dl");
    private static bool Any(string _, IReadOnlyList<string> __) => true;

    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), $"etodo-dl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return d;
    }

    private static string Touch(string name, string dir)
    {
        var f = Path.Combine(dir, name);
        File.WriteAllText(f, "x");
        return f;
    }

    private static DownloadRequest Request(Site site, MediaFormat format, string dest, string? link = null) =>
        new(new Uri(link ?? (site == Site.Instagram ? "https://www.instagram.com/p/XYZ/" : "https://youtu.be/abc")),
            site, format, dest, Browser.Chrome);

    private static Task<IReadOnlyList<string>> Download(Downloader d, DownloadRequest r, Action<DownloadProgress>? progress = null) =>
        d.DownloadAsync(r, progress ?? (_ => { }), default);

    private static async Task<ErrorKind> KindOf(Func<Task> act) =>
        (await Assert.ThrowsAsync<UserFacingException>(act)).Error.Kind;

    [Fact]
    public async Task TriesWithoutCookiesFirstThenRetriesWithCookies()
    {
        var dir = TempDir();
        var file = Touch("v.mp4", dir);
        var runner = new FakeRunner(
            new((_, a) => IsYtDlp("", a) && !a.Contains(Cookies), FakeRunner.Fail("ERROR: [youtube] abc: Sign in to confirm your age")),
            new((_, a) => IsYtDlp("", a) && a.Contains(Cookies), FakeRunner.Ok(), [file]));
        var files = await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), dir));
        Assert.Equal([file], files);
        Assert.Equal(2, runner.Calls.Count);
        Assert.DoesNotContain(Cookies, runner.Calls[0].Args);
        Assert.Contains(Cookies, runner.Calls[1].Args);
    }

    [Fact]
    public async Task ToolPrefixComesFirst()
    {
        var dir = TempDir();
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok(), [Touch("v.mp4", dir)]));
        await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Audio(128), dir));
        Assert.Equal(@"C:\t\python.exe", runner.Calls[0].Exe);
        Assert.Equal(["-I", "-m", "yt_dlp"], runner.Calls[0].Args.Take(3));
    }

    [Fact]
    public async Task SuccessWithoutCookiesNeverTouchesBrowser()
    {
        var dir = TempDir();
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok(), [Touch("v.mp4", dir)]));
        await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Audio(128), dir));
        Assert.Single(runner.Calls);
        Assert.DoesNotContain(Cookies, runner.Calls[0].Args);
    }

    [Fact]
    public async Task NoInternetDoesNotRetryWithCookies()
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp,
            FakeRunner.Fail("ERROR: Unable to download webpage: <urlopen error [Errno 11001] getaddrinfo failed>")));
        Assert.Equal(ErrorKind.NoInternet,
            await KindOf(() => Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Audio(128), TempDir()))));
        Assert.Single(runner.Calls);
    }

    [Theory]
    [InlineData("ERROR: [youtube] abc: Video unavailable. This video has been removed by the uploader", ErrorKind.PrivateOrDeleted)]
    [InlineData("ERROR: HTTP Error 403: Forbidden", ErrorKind.NeedsToolUpdate)]
    [InlineData("ERROR: Unsupported URL: https://example.com/x", ErrorKind.UnsupportedLink)]
    public async Task ErrorsLoginCannotFixAreShownWithoutCookieRetry(string stderr, ErrorKind expected)
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Fail(stderr)));
        Assert.Equal(expected, await KindOf(() => Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), TempDir()))));
        Assert.Single(runner.Calls);
    }

    [Theory]
    [InlineData("ERROR: [youtube] abc: Private video. Sign in if you've been granted access to this video")]
    [InlineData("ERROR: [youtube] abc: Sign in to confirm you’re not a bot")]
    [InlineData("[instagram][error] HTTP redirect to login page (https://www.instagram.com/accounts/login/)")]
    [InlineData("ERROR: [twitter] 1: NSFW tweet requires authentication")]
    public async Task LoginTypeErrorsRetryWithCookies(string stderr)
    {
        var runner = new FakeRunner(new FakeRunner.Script(Any, FakeRunner.Fail(stderr)));
        await Assert.ThrowsAsync<UserFacingException>(() => Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), TempDir())));
        Assert.Equal(2, runner.Calls.Count);
        Assert.Contains(Cookies, runner.Calls[1].Args);
    }

    [Fact]
    public void RemovedVideoNeverAsksForCookies()
    {
        Assert.False(Downloader.LoginMightHelp("ERROR: [youtube] abc: Video unavailable. This video is no longer available because the uploader has closed their account. Sign in"));
        Assert.False(Downloader.LoginMightHelp("ERROR: Unable to download JSON metadata: HTTP Error 404: Not Found (login)"));
        Assert.True(Downloader.LoginMightHelp("ERROR: [youtube] abc: Private video. Sign in if you've been granted access to this video"));
    }

    [Fact]
    public void RecognisesPartialFileNames()
    {
        Assert.True(Downloader.IsPartial("a [x].f315.webm.part"));
        Assert.True(Downloader.IsPartial("a [x].f137.mp4"));
        Assert.True(Downloader.IsPartial("a [x].mp4.part-Frag3"));
        Assert.True(Downloader.IsPartial("a [x].mp4.ytdl"));
        Assert.False(Downloader.IsPartial("a [x].mp4"));
        Assert.False(Downloader.IsPartial("parti.mp3"));
    }

    [Fact]
    public void CancelCleanupRemovesOnlyNewPartialsInsideEtodo()
    {
        var b = TempDir();
        var root = Path.Combine(b, "Etodo");
        var folder = Path.Combine(root, "YouTube", "Kanal", "Video");
        Directory.CreateDirectory(folder);
        var old = Path.Combine(folder, "eski [z].f251.webm.part");
        File.WriteAllText(old, "");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-1));
        var start = DateTimeOffset.Now;
        foreach (var name in new[] { "a [x].f137.mp4.part", "a [x].f251.webm", "a [x].mp4.ytdl", "bitmis [y].mp4" })
            File.WriteAllText(Path.Combine(folder, name), "");
        var outside = Path.Combine(b, "baska.mp4.part");
        File.WriteAllText(outside, "");

        Downloader.RemovePartials(root, start);

        Assert.Equal(["bitmis [y].mp4", "eski [z].f251.webm.part"], Directory.GetFiles(folder).Select(Path.GetFileName).Order());
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public async Task CancelRemovesPartialsAndRethrows()
    {
        var dir = TempDir();
        var folder = Path.Combine(dir, "Etodo", "YouTube", "K", "Videolar");
        Directory.CreateDirectory(folder);
        using var cts = new CancellationTokenSource();
        var task = new Downloader(new BlockingRunner(), Tools)
            .DownloadAsync(Request(Site.YouTube, new MediaFormat.Video(null), dir), _ => { }, cts.Token);
        File.WriteAllText(Path.Combine(folder, "x [id].mp4.part"), "");
        File.WriteAllText(Path.Combine(folder, "x [id].f137.mp4"), "");
        cts.Cancel();
        Assert.Equal(ErrorKind.Cancelled, await KindOf(() => task));
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public async Task DeclinedCookieConsentShowsOriginalErrorWithoutRetry()
    {
        var runner = new FakeRunner(new FakeRunner.Script(Any,
            FakeRunner.Fail("ERROR: [Instagram] X: Requested content is not available, rate-limit reached or login required")));
        var asked = new List<Browser>();
        var d = new Downloader(runner, Tools, b => { asked.Add(b); return Task.FromResult(false); });
        var e = await Assert.ThrowsAsync<UserFacingException>(() => d.FetchInfoAsync(Request(Site.Instagram, new MediaFormat.Video(null), TempDir()), default));
        Assert.Equal(new UserFacingError(ErrorKind.InstagramLoginRequired, Browser.Chrome), e.Error);
        Assert.Equal([Browser.Chrome], asked);
        Assert.Single(runner.Calls);
    }

    [Fact]
    public async Task CookieRetryWithLockedChromeExplainsFirefox()
    {
        var runner = new FakeRunner(
            new((_, a) => !a.Contains(Cookies), FakeRunner.Fail("ERROR: [Instagram] X: Requested content is not available, rate-limit reached or login required")),
            new((_, a) => a.Contains(Cookies), FakeRunner.Fail("ERROR: Could not copy Chrome cookie database. See https://github.com/yt-dlp/yt-dlp/issues/7271")));
        var e = await Assert.ThrowsAsync<UserFacingException>(() =>
            new Downloader(runner, Tools).FetchInfoAsync(Request(Site.Instagram, new MediaFormat.Video(null), TempDir()), default));
        Assert.Equal(ErrorKind.ChromiumCookiesLocked, e.Error.Kind);
    }

    [Fact]
    public async Task YtDlpSuccessReportsProgressAndReturnsFile()
    {
        var dir = TempDir();
        var file = Touch("v.mp4", dir);
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok(), ["MI|50|100|NA|1000|5", "MI|100|100|NA|1000|0", file]));
        var progress = new List<DownloadProgress>();
        var files = await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), dir), progress.Add);
        Assert.Equal([file], files);
        Assert.NotEmpty(progress);
        Assert.Equal(1, progress[^1].Fraction);
    }

    [Fact]
    public async Task DetectsTurkishWindowsPathFromOutput()
    {
        var dir = TempDir();
        var file = Touch("Çağrı'nın Şık Videosu [abc].mp4", dir);
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok(), [file]));
        Assert.Equal([file], await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), dir)));
    }

    [Fact]
    public async Task InstagramPostGoesStraightToGalleryDl()
    {
        var dir = TempDir();
        var a = Touch("1.jpg", dir);
        var b = Touch("2.mp4", dir);
        var runner = new FakeRunner(new FakeRunner.Script(IsGallery, FakeRunner.Ok(), [a, "# " + b]));
        var files = await Download(new Downloader(runner, Tools), Request(Site.Instagram, new MediaFormat.Video(null), dir));
        Assert.Equal([a, b], files);
        Assert.DoesNotContain(runner.Calls, c => c.Args.Contains("yt_dlp"));
        Assert.Contains("-d", runner.Calls[0].Args);
    }

    [Fact]
    public async Task InstagramPostGalleryDlRetriesWithCookies()
    {
        var dir = TempDir();
        var a = Touch("1.jpg", dir);
        var runner = new FakeRunner(
            new((_, x) => IsGallery("", x) && !x.Contains(Cookies), FakeRunner.Fail("[instagram][error] HttpError: 'Redirect to login page'")),
            new((_, x) => IsGallery("", x) && x.Contains(Cookies), FakeRunner.Ok(), [a]));
        Assert.Equal([a], await Download(new Downloader(runner, Tools), Request(Site.Instagram, new MediaFormat.Images(), dir)));
        Assert.Equal(2, runner.Calls.Count);
    }

    [Fact]
    public async Task InstagramPostAudioUsesYtDlp()
    {
        var dir = TempDir();
        var f = Touch("a.mp3", dir);
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok(), [f]));
        Assert.Equal([f], await Download(new Downloader(runner, Tools), Request(Site.Instagram, new MediaFormat.Audio(128), dir)));
        Assert.DoesNotContain(runner.Calls, c => c.Args.Contains("gallery_dl"));
    }

    [Fact]
    public async Task TweetWithoutVideoFallsBackToGalleryDl()
    {
        var dir = TempDir();
        var a = Touch("1.jpg", dir);
        var b = Touch("2.jpg", dir);
        var c = Touch("3.jpg", dir);
        var runner = new FakeRunner(
            new(IsYtDlp, FakeRunner.Fail("ERROR: [twitter] 1: No video could be found in this tweet")),
            new(IsGallery, FakeRunner.Ok(), [a, "# " + b, c]));
        Assert.Equal([a, b, c], await Download(new Downloader(runner, Tools), Request(Site.Other, new MediaFormat.Video(null), dir, Tweet)));
        Assert.Contains(runner.Calls, x => x.Args.Contains("gallery_dl"));
    }

    [Fact]
    public async Task FetchInfoTweetWithoutVideoIsImages()
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Fail("ERROR: [twitter] 1: No video could be found in this tweet")));
        var r = await new Downloader(runner, Tools).FetchInfoAsync(Request(Site.Other, new MediaFormat.Video(null), TempDir(), Tweet), default);
        Assert.IsType<FetchResult.Images>(r);
    }

    [Fact]
    public async Task DownloadCreatesAppRootInsideChosenFolder()
    {
        var dir = TempDir();
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok()));
        try { await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), dir)); } catch (UserFacingException) { }
        var root = Path.Combine(dir, "Etodo");
        Assert.True(Directory.Exists(root));
        var args = runner.Calls[0].Args.ToList();
        Assert.Equal(root, args[args.IndexOf("-P") + 1]);
    }

    [Fact]
    public async Task ImagesFormatGoesStraightToGalleryDl()
    {
        var dir = TempDir();
        var a = Touch("1.jpg", dir);
        var runner = new FakeRunner(new FakeRunner.Script(IsGallery, FakeRunner.Ok(), [a]));
        Assert.Equal([a], await Download(new Downloader(runner, Tools), Request(Site.Instagram, new MediaFormat.Images(), dir)));
        Assert.DoesNotContain(runner.Calls, c => c.Args.Contains("yt_dlp"));
    }

    [Fact]
    public async Task Http403NeedsToolUpdateAndKeepsRawStderr()
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Fail("ERROR: HTTP Error 403: Forbidden")));
        var d = new Downloader(runner, Tools);
        Assert.Equal(ErrorKind.NeedsToolUpdate, await KindOf(() => Download(d, Request(Site.YouTube, new MediaFormat.Video(null), TempDir()))));
        Assert.Contains("403", d.LastErrorOutput);
    }

    [Fact]
    public async Task UnwritableDestinationFails()
    {
        var dir = TempDir();
        var blocker = Touch("dosya", dir);
        var runner = new FakeRunner();
        Assert.Equal(ErrorKind.DestinationNotWritable,
            await KindOf(() => Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), Path.Combine(blocker, "alt")))));
        Assert.Empty(runner.Calls);
    }

    [UnixFact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task ReadOnlyDestinationFails()
    {
        var dir = TempDir();
        File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var runner = new FakeRunner();
            Assert.Equal(ErrorKind.DestinationNotWritable,
                await KindOf(() => Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), dir))));
            Assert.Empty(runner.Calls);
        }
        finally { File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }

    [Fact]
    public async Task CreatesMissingDestination()
    {
        var dir = Path.Combine(TempDir(), "a", "b");
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Ok()));
        try { await Download(new Downloader(runner, Tools), Request(Site.YouTube, new MediaFormat.Video(null), dir)); } catch (UserFacingException) { }
        Assert.True(Directory.Exists(dir));
    }

    [Fact]
    public async Task FetchInfoParsesMedia()
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp,
            FakeRunner.Ok("""{"id":"abc","title":"Merhaba","formats":[{"height":720,"vcodec":"avc1","ext":"mp4"}]}""")));
        var r = await new Downloader(runner, Tools).FetchInfoAsync(Request(Site.YouTube, new MediaFormat.Video(null), TempDir()), default);
        var media = Assert.IsType<FetchResult.Media>(r);
        Assert.Equal("Merhaba", media.Info.Title);
        Assert.Equal([720], media.Info.AvailableHeights);
    }

    [Theory]
    [InlineData("ERROR: There is no video in this post")]
    [InlineData("ERROR: No video formats found!")]
    public async Task FetchInfoImages(string stderr)
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Fail(stderr)));
        Assert.IsType<FetchResult.Images>(await new Downloader(runner, Tools)
            .FetchInfoAsync(Request(Site.Instagram, new MediaFormat.Video(null), TempDir()), default));
    }

    [Fact]
    public async Task CancellationMapsToCancelled()
    {
        var d = new Downloader(new FakeRunner { Throwing = new OperationCanceledException() }, Tools);
        Assert.Equal(ErrorKind.Cancelled, await KindOf(() => Download(d, Request(Site.YouTube, new MediaFormat.Video(null), TempDir()))));
    }

    [Fact]
    public async Task MissingToolExecutableMeansToolUpdate()
    {
        var d = new Downloader(new FakeRunner { Throwing = new FileNotFoundException("python.exe") }, Tools);
        Assert.Equal(ErrorKind.NeedsToolUpdate, await KindOf(() => Download(d, Request(Site.YouTube, new MediaFormat.Video(null), TempDir()))));
        Assert.Contains("python.exe", d.LastErrorOutput);
    }

    [Fact]
    public async Task MissingToolWithRealRunnerMapsToNeedsToolUpdate()
    {
        var missing = Tools with { YtDlp = new ToolCommand(Path.Combine(Path.GetTempPath(), "yok", "python.exe"), ["-I", "-m", "yt_dlp"]) };
        var d = new Downloader(new SystemProcessRunner(), missing);
        Assert.Equal(ErrorKind.NeedsToolUpdate, await KindOf(() => Download(d, Request(Site.YouTube, new MediaFormat.Video(null), TempDir()))));
        Assert.NotEmpty(d.LastErrorOutput);
    }

    [Fact]
    public async Task FetchInfoNoVideoOnYoutubeIsNotImages()
    {
        var runner = new FakeRunner(new FakeRunner.Script(IsYtDlp, FakeRunner.Fail("ERROR: No video formats found!")));
        await Assert.ThrowsAsync<UserFacingException>(() =>
            new Downloader(runner, Tools).FetchInfoAsync(Request(Site.YouTube, new MediaFormat.Video(null), TempDir()), default));
    }

    [Fact]
    public async Task MixedGalleryMergesYtDlpAndGalleryPaths()
    {
        var dir = TempDir();
        var v = Touch("v.mp4", dir);
        var a = Touch("1.jpg", dir);
        var b = Touch("2.jpg", dir);
        var runner = new FakeRunner(
            new(IsYtDlp, FakeRunner.Fail("ERROR: [twitter] 1: No video could be found in this tweet"), [v]),
            new(IsGallery, FakeRunner.Ok(), ["# " + v, a, b]));
        Assert.Equal([v, a, b], await Download(new Downloader(runner, Tools), Request(Site.Other, new MediaFormat.Video(null), dir, Tweet)));
    }
}
