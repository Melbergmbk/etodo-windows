namespace Etodo.Core.Tests;

public class CommandBuilderTests
{
    private static readonly string Downloads = Path.Combine(Path.GetTempPath(), "Ali Veli", "Downloads");
    private static readonly string Root = Path.Combine(Downloads, "Etodo");

    private static readonly ToolPaths Tools = new(
        new ToolCommand(@"C:\t\python.exe", ["-I", "-m", "yt_dlp"]),
        new ToolCommand(@"C:\t\python.exe", ["-I", "-m", "gallery_dl"]),
        @"C:\t\ffmpeg", @"C:\t\deno.exe");

    private static DownloadRequest Request(Site site, MediaFormat format, Browser browser = Browser.Chrome)
    {
        var link = site == Site.Instagram ? "https://www.instagram.com/reel/XYZ/" : "https://youtu.be/abc";
        return new DownloadRequest(new Uri(link), site, format, Downloads, browser, UseCookies: true);
    }

    private static bool ContainsRun(IReadOnlyList<string> args, params string[] sub)
    {
        for (var i = 0; i + sub.Length <= args.Count; i++)
            if (args.Skip(i).Take(sub.Length).SequenceEqual(sub)) return true;
        return false;
    }

    [Fact]
    public void NoCookiesUnlessRequested()
    {
        var r = Request(Site.YouTube, new MediaFormat.Video(null)) with { UseCookies = false };
        Assert.DoesNotContain("--cookies-from-browser", CommandBuilder.YtDlpArguments(r, Tools));
        Assert.DoesNotContain("--cookies-from-browser", CommandBuilder.InfoArguments(r, Tools));
        Assert.DoesNotContain("--cookies-from-browser", CommandBuilder.GalleryDlArguments(r with { Format = new MediaFormat.Images() }));
    }

    [Fact]
    public void CommonFlags()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Video(null), Browser.Firefox), Tools);
        Assert.True(ContainsRun(a, "--cookies-from-browser", "firefox"));
        Assert.Contains("--no-playlist", a);
        Assert.True(ContainsRun(a, "--ffmpeg-location", @"C:\t\ffmpeg"));
        Assert.Contains("--newline", a);
        Assert.True(ContainsRun(a, "--progress-template",
            "download:MI|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s"));
        Assert.True(ContainsRun(a, "-P", Root));
        Assert.True(ContainsRun(a, "-o", "YouTube/%(channel,uploader|Bilinmeyen).50B/Videolar/%(title).100B [%(id)s].%(ext)s"));
        Assert.Contains("--windows-filenames", a);
    }

    [Fact]
    public void PathsWithSpacesStayOneArgument()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Video(null)), Tools);
        Assert.Equal(Root, a[a.ToList().IndexOf("-P") + 1]);
    }

    [Fact]
    public void ChromiumCookieArgUsesBrowserName() =>
        Assert.True(ContainsRun(CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Video(null), Browser.Edge), Tools),
            "--cookies-from-browser", "edge"));

    [Fact]
    public void PrintsFinalPathAndKeepsProgress()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Audio(128)), Tools);
        Assert.True(ContainsRun(a, "--print", "after_move:filepath"));
        Assert.Contains("--progress", a);
    }

    [Fact]
    public void YoutubeAudio()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Audio(192)), Tools);
        Assert.True(ContainsRun(a, "-x", "--audio-format", "mp3", "--audio-quality", "192K"));
        Assert.True(ContainsRun(a, "--remote-components", "ejs:github"));
        Assert.True(ContainsRun(a, "--js-runtimes", @"deno:C:\t\deno.exe"));
        Assert.Equal("https://youtu.be/abc", a[^1]);
    }

    [Fact]
    public void InstagramHasNoYouTubeOnlyFlags()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.Instagram, new MediaFormat.Video(null)), Tools);
        Assert.DoesNotContain("--remote-components", a);
        Assert.DoesNotContain("--js-runtimes", a);
        Assert.Equal("https://www.instagram.com/reel/XYZ/", a[^1]);
    }

    [Fact]
    public void VideoWithHeight()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Video(720)), Tools);
        Assert.True(ContainsRun(a, "-f", "bv*[height<=720]+ba/b[height<=720]"));
        Assert.True(ContainsRun(a, "--merge-output-format", "mp4"));
        Assert.True(ContainsRun(a, "-S", "res,vcodec:h264,acodec:m4a"));
    }

    [Fact]
    public void VideoBest()
    {
        var a = CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Video(null)), Tools);
        Assert.True(ContainsRun(a, "-f", "bv*+ba/b"));
        Assert.Contains("--ignore-config", a);
    }

    [Fact]
    public void SubtitlesOnlyForYouTubeVideoWhenAsked()
    {
        var r = Request(Site.YouTube, new MediaFormat.Video(1080));
        Assert.DoesNotContain("--embed-subs", CommandBuilder.YtDlpArguments(r, Tools));
        var a = CommandBuilder.YtDlpArguments(r with { Subtitles = true }, Tools);
        Assert.True(ContainsRun(a, "--write-auto-subs", "--sub-langs", "tr,en", "--embed-subs"));
        Assert.DoesNotContain("--write-subs", a);
        Assert.DoesNotContain("--embed-subs", CommandBuilder.YtDlpArguments(Request(Site.YouTube, new MediaFormat.Audio(192)) with { Subtitles = true }, Tools));
        Assert.DoesNotContain("--embed-subs", CommandBuilder.YtDlpArguments(Request(Site.Instagram, new MediaFormat.Video(null)) with { Subtitles = true }, Tools));
    }

    [Fact]
    public void InfoArguments()
    {
        var a = CommandBuilder.InfoArguments(Request(Site.YouTube, new MediaFormat.Video(null), Browser.Firefox), Tools);
        Assert.Contains("-J", a);
        Assert.True(ContainsRun(a, "--remote-components", "ejs:github"));
        Assert.True(ContainsRun(a, "--js-runtimes", @"deno:C:\t\deno.exe"));
        Assert.Contains("--no-playlist", a);
        Assert.Contains("--ignore-config", a);
        Assert.True(ContainsRun(a, "--cookies-from-browser", "firefox"));
        Assert.Equal("https://youtu.be/abc", a[^1]);
    }

    [Fact]
    public void InfoArgumentsInstagramHasNoYoutubeFlags()
    {
        var a = CommandBuilder.InfoArguments(Request(Site.Instagram, new MediaFormat.Video(null)), Tools);
        Assert.DoesNotContain("--js-runtimes", a);
        Assert.DoesNotContain("--remote-components", a);
    }

    [Fact]
    public void GalleryDl()
    {
        var r = Request(Site.Instagram, new MediaFormat.Images(), Browser.Brave);
        Assert.Equal(["--cookies-from-browser", "brave", "--config-ignore", "-d", Root,
                      "-o", "directory=" + FolderLayout.GalleryDlDirectory(r), "https://www.instagram.com/reel/XYZ/"],
            CommandBuilder.GalleryDlArguments(r));
    }

    [Fact]
    public void InstagramReelOutputTemplate() =>
        Assert.True(ContainsRun(CommandBuilder.YtDlpArguments(Request(Site.Instagram, new MediaFormat.Video(null)), Tools),
            "-o", "Instagram/%(channel&@{}|Bilinmeyen).50B/Reels/%(title).100B [%(id)s].%(ext)s"));

    [Fact]
    public void BrowserNamesAndFirefoxIsDefault()
    {
        Assert.Equal("Chrome", Browser.Chrome.DisplayName());
        Assert.Equal("Edge", Browser.Edge.DisplayName());
        Assert.Equal("Firefox'ta", Browser.Firefox.Locative());
        Assert.Equal(4, Enum.GetValues<Browser>().Length);
        Assert.Equal(Browser.Firefox, BrowserExtensions.Default);
    }
}
