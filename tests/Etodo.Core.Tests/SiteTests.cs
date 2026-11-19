namespace Etodo.Core.Tests;

public class SiteTests
{
    [Theory]
    [InlineData("https://youtu.be/abc")]
    [InlineData("https://www.youtube.com/shorts/abc")]
    [InlineData("https://music.youtube.com/watch?v=abc")]
    [InlineData("https://m.youtube.com/watch?v=abc&list=PL1&t=30")]
    public void DetectsYouTube(string link) => Assert.Equal(Site.YouTube, SiteDetector.Detect(link));

    [Fact]
    public void DetectsInstagramAndStripsTracking()
    {
        const string link = "https://www.instagram.com/reel/XYZ/?igsh=123";
        Assert.Equal(Site.Instagram, SiteDetector.Detect(link));
        var url = SiteDetector.NormalizedUrl(link);
        Assert.NotNull(url);
        Assert.DoesNotContain("igsh", url.AbsoluteUri);
        Assert.Equal("https://www.instagram.com/reel/XYZ/", url.AbsoluteUri);
    }

    [Fact]
    public void NormalizedKeepsMeaningfulParameters()
    {
        var url = SiteDetector.NormalizedUrl("https://www.youtube.com/watch?v=abc&si=TRK&utm_source=x&t=30");
        Assert.Equal("https://www.youtube.com/watch?v=abc&t=30", url?.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://x.com/u/status/1")]
    [InlineData("https://twitter.com/u/status/1")]
    [InlineData("https://www.tiktok.com/@u/video/1")]
    public void OtherSites(string link) => Assert.Equal(Site.Other, SiteDetector.Detect(link));

    [Theory]
    [InlineData("merhaba")]
    [InlineData("")]
    [InlineData("ftp://a")]
    public void InvalidLinks(string link) => Assert.Null(SiteDetector.Detect(link));

    [Fact]
    public void TrimsPastedWhitespace() => Assert.Equal(Site.YouTube, SiteDetector.Detect("  https://youtu.be/abc  \n"));

    [Fact]
    public void PreservesEncodedQueryBytes()
    {
        var url = SiteDetector.NormalizedUrl("https://example.com/p?tok=a%2Bb%26c&igsh=1&x=%20y");
        Assert.Equal("https://example.com/p?tok=a%2Bb%26c&x=%20y", url?.AbsoluteUri);
        const string untouched = "https://example.com/p?tok=a%2Bb%26c";
        Assert.Equal(untouched, SiteDetector.NormalizedUrl(untouched)?.AbsoluteUri);
    }

    [Fact]
    public void PastedNonAsciiWithSpaces() => Assert.Equal(Site.Other, SiteDetector.Detect("https://example.com/ö ğ"));

    [Fact]
    public void LookalikeHostsAreNotYouTube()
    {
        Assert.Equal(Site.Other, SiteDetector.Detect("https://notyoutube.com/watch?v=1"));
        Assert.Equal(Site.Other, SiteDetector.Detect("https://youtube.com.evil.io/x"));
    }

    [Fact]
    public void InstagramPostPaths()
    {
        foreach (var path in new[] { "p", "reel", "reels", "tv" })
            Assert.True(SiteDetector.IsInstagramPost(new Uri($"https://www.instagram.com/{path}/ABC/")));
        Assert.False(SiteDetector.IsInstagramPost(new Uri("https://www.instagram.com/someone/")));
    }
}
