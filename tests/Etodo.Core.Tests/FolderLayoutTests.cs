namespace Etodo.Core.Tests;

public class FolderLayoutTests
{
    private static readonly string Downloads = Path.Combine(Path.GetTempPath(), "Ali Veli", "Downloads");

    private static Platform PlatformOf(string link) => Platform.From(new Uri(link), SiteDetector.Detect(link)!.Value);

    private static DownloadRequest Request(string link, MediaFormat format) =>
        new(new Uri(link), SiteDetector.Detect(link)!.Value, format, Downloads, Browser.Firefox);

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc", "YouTube")]
    [InlineData("https://youtu.be/abc", "YouTube")]
    [InlineData("https://www.instagram.com/reel/XYZ/", "Instagram")]
    [InlineData("https://x.com/nasa/status/1", "X (Twitter)")]
    [InlineData("https://twitter.com/nasa/status/1", "X (Twitter)")]
    [InlineData("https://mobile.twitter.com/nasa/status/1", "X (Twitter)")]
    [InlineData("https://www.tiktok.com/@a/video/1", "TikTok")]
    [InlineData("https://vm.tiktok.com/ZM123/", "TikTok")]
    [InlineData("https://www.vimeo.com/123", "Diğer/vimeo.com")]
    [InlineData("https://m.facebook.com/watch?v=1", "Diğer/m.facebook.com")]
    public void PlatformFolder(string link, string folder) => Assert.Equal(folder, PlatformOf(link).Folder);

    public static TheoryData<string, MediaFormat, string> KindCases => new()
    {
        { "https://www.youtube.com/watch?v=abc", new MediaFormat.Video(null), "Videolar" },
        { "https://www.youtube.com/shorts/abc", new MediaFormat.Video(720), "Shorts" },
        { "https://www.youtube.com/shorts/abc", new MediaFormat.Audio(128), "Sesler" },
        { "https://www.youtube.com/watch?v=abc", new MediaFormat.Audio(320), "Sesler" },
        { "https://www.instagram.com/reel/XYZ/", new MediaFormat.Video(null), "Reels" },
        { "https://www.instagram.com/reels/XYZ/", new MediaFormat.Video(null), "Reels" },
        { "https://www.instagram.com/stories/ali/123/", new MediaFormat.Video(null), "Hikâyeler" },
        { "https://www.instagram.com/p/XYZ/", new MediaFormat.Images(), "Gönderiler" },
        { "https://www.instagram.com/tv/XYZ/", new MediaFormat.Video(null), "Gönderiler" },
        { "https://www.instagram.com/reel/XYZ/", new MediaFormat.Audio(128), "Sesler" },
        { "https://x.com/nasa/status/1", new MediaFormat.Video(null), "Gönderiler" },
        { "https://x.com/nasa/status/1", new MediaFormat.Images(), "Gönderiler" },
        { "https://www.tiktok.com/@a/video/1", new MediaFormat.Video(null), "Videolar" },
        { "https://vimeo.com/123", new MediaFormat.Video(null), "Videolar" },
        { "https://vimeo.com/123", new MediaFormat.Audio(128), "Sesler" },
    };

    [Theory, MemberData(nameof(KindCases))]
    public void KindFolder(string link, MediaFormat format, string folder) =>
        Assert.Equal(folder, FolderLayout.KindFolder(new Uri(link), PlatformOf(link), format));

    [Fact]
    public void RootIsAppFolderInsideParent() => Assert.Equal(Path.Combine(Downloads, "Etodo"), FolderLayout.Root(Downloads));

    [Fact]
    public void FileTemplateLimitsTitleTo100Bytes() => Assert.Equal("%(title).100B [%(id)s].%(ext)s", FolderLayout.FileTemplate);

    [Fact]
    public void YoutubeTemplateUsesChannelDisplayName()
    {
        Assert.Equal("YouTube/%(channel,uploader|Bilinmeyen).50B/Videolar/%(title).100B [%(id)s].%(ext)s",
            FolderLayout.YtDlpOutputTemplate(Request("https://www.youtube.com/watch?v=abc", new MediaFormat.Video(null))));
        Assert.Equal("YouTube/%(channel,uploader|Bilinmeyen).50B/Sesler/%(title).100B [%(id)s].%(ext)s",
            FolderLayout.YtDlpOutputTemplate(Request("https://www.youtube.com/shorts/abc", new MediaFormat.Audio(128))));
    }

    [Fact]
    public void HandleTemplatesPrefixAtOnlyWhenPresent()
    {
        Assert.Equal("Instagram/%(channel&@{}|Bilinmeyen).50B/Reels/%(title).100B [%(id)s].%(ext)s",
            FolderLayout.YtDlpOutputTemplate(Request("https://www.instagram.com/reel/XYZ/", new MediaFormat.Video(null))));
        Assert.Equal("X (Twitter)/%(uploader_id&@{}|Bilinmeyen).50B/Gönderiler/%(title).100B [%(id)s].%(ext)s",
            FolderLayout.YtDlpOutputTemplate(Request("https://x.com/nasa/status/1", new MediaFormat.Video(null))));
        Assert.Equal("TikTok/%(uploader&@{}|Bilinmeyen).50B/Videolar/%(title).100B [%(id)s].%(ext)s",
            FolderLayout.YtDlpOutputTemplate(Request("https://www.tiktok.com/@a/video/1", new MediaFormat.Video(null))));
    }

    [Fact]
    public void OtherSiteTemplate() =>
        Assert.Equal("Diğer/vimeo.com/%(uploader,channel|Bilinmeyen).50B/Videolar/%(title).100B [%(id)s].%(ext)s",
            FolderLayout.YtDlpOutputTemplate(Request("https://www.vimeo.com/123", new MediaFormat.Video(null))));

    [Fact]
    public void InstagramPostsGoStraightToGalleryDlExceptAudio()
    {
        Assert.True(FolderLayout.UsesGalleryDl(Request("https://www.instagram.com/p/XYZ/", new MediaFormat.Video(null))));
        Assert.True(FolderLayout.UsesGalleryDl(Request("https://www.instagram.com/p/XYZ/", new MediaFormat.Images())));
        Assert.False(FolderLayout.UsesGalleryDl(Request("https://www.instagram.com/p/XYZ/", new MediaFormat.Audio(128))));
        Assert.False(FolderLayout.UsesGalleryDl(Request("https://www.instagram.com/reel/XYZ/", new MediaFormat.Video(null))));
        Assert.True(FolderLayout.UsesGalleryDl(Request("https://x.com/nasa/status/1", new MediaFormat.Images())));
        Assert.False(FolderLayout.UsesGalleryDl(Request("https://x.com/nasa/status/1", new MediaFormat.Video(null))));
    }

    private static Dictionary<string, string[]> Directory(string link) =>
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(
            FolderLayout.GalleryDlDirectory(Request(link, new MediaFormat.Images())))!;

    [Fact]
    public void InstagramGalleryDirectoryIsConditional()
    {
        var d = Directory("https://www.instagram.com/p/XYZ/");
        Assert.Equal(["Instagram", "@{username}", "Gönderiler", "{post_date:%Y-%m-%d} · {post_shortcode}"], d["username and count > 1"]);
        Assert.Equal(["Instagram", "@{username}", "Gönderiler"], d["username"]);
        Assert.Equal(["Instagram", "Bilinmeyen", "Gönderiler", "{post_date:%Y-%m-%d} · {post_shortcode}"], d["count > 1"]);
        Assert.Equal(["Instagram", "Bilinmeyen", "Gönderiler"], d[""]);
    }

    [Fact]
    public void InstagramGalleryConditionsAreOrderedMostSpecificFirst()
    {
        var json = FolderLayout.GalleryDlDirectory(Request("https://www.instagram.com/p/XYZ/", new MediaFormat.Images()));
        var positions = new[] { "\"username and count > 1\"", "\"username\"", "\"count > 1\"", "\"\"" }
            .Select(k => json.IndexOf(k, StringComparison.Ordinal)).ToArray();
        Assert.All(positions, p => Assert.True(p >= 0));
        Assert.Equal(positions.Order(), positions);
    }

    [Fact]
    public void XGalleryDirectory()
    {
        var d = Directory("https://x.com/nasa/status/1");
        Assert.Equal(["X (Twitter)", "@{author[name]}", "Gönderiler"], d["author['name']"]);
        Assert.Equal(["X (Twitter)", "Bilinmeyen", "Gönderiler"], d[""]);
    }

    [Fact]
    public void OtherGalleryDirectory() =>
        Assert.Equal(["Diğer", "flickr.com", "Bilinmeyen", "Gönderiler"], Directory("https://www.flickr.com/photos/a/1")[""]);

    [Fact]
    public void ParentFolderFallsBackWhenEmpty()
    {
        var fallback = Path.Combine(Path.GetTempPath(), "İndirilenler");
        Assert.Equal(fallback, FolderLayout.ParentFolder(null, fallback));
        Assert.Equal(fallback, FolderLayout.ParentFolder("", fallback));
    }

    [Fact]
    public void ParentFolderStripsEtodo()
    {
        var downloads = Path.Combine(Path.GetTempPath(), "Ali", "Downloads");
        Assert.Equal(downloads, FolderLayout.ParentFolder(Path.Combine(downloads, "Etodo"), "x"));
        Assert.Equal(downloads, FolderLayout.ParentFolder(Path.Combine(downloads, "MedyaIndirici"), "x"));
    }

    [Fact]
    public void ParentFolderKeepsOther()
    {
        var archive = Path.Combine(Path.GetTempPath(), "Arşiv");
        Assert.Equal(archive, FolderLayout.ParentFolder(archive, "x"));
    }
}
