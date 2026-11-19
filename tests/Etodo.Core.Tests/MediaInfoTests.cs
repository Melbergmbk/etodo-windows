using System.Text;

namespace Etodo.Core.Tests;

public class MediaInfoTests
{
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".json"));
    private static MediaInfo Parse(string json) => MediaInfo.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void ParsesYouTube()
    {
        var info = MediaInfo.Parse(Fixture("youtube-info"));
        Assert.Equal("Big Buck Bunny 60fps 4K - Official Blender Foundation Short Film", info.Title);
        Assert.Equal("Blender", info.Uploader);
        Assert.Equal(635, info.DurationSeconds);
        Assert.NotNull(info.ThumbnailUrl);
        Assert.Equal([2160, 1080, 720, 360], info.AvailableHeights);
    }

    [Fact]
    public void ParsesInstagramReel()
    {
        var info = MediaInfo.Parse(Fixture("instagram-reel-info"));
        Assert.Equal("Video by ornek_hesap", info.Title);
        Assert.Equal("Örnek Hesap", info.Uploader);
        Assert.Equal(14.8, info.DurationSeconds);
        Assert.Equal([1280, 960], info.AvailableHeights);
    }

    [Fact]
    public void MissingOptionalFields()
    {
        var info = Parse("""{"id":"abc","formats":[]}""");
        Assert.Equal("abc", info.Title);
        Assert.Null(info.Uploader);
        Assert.Null(info.DurationSeconds);
        Assert.Null(info.ThumbnailUrl);
        Assert.Empty(info.AvailableHeights);
    }

    [Fact]
    public void MissingVcodecCountsAsVideoButStoryboardsDoNot()
    {
        var info = Parse("""
            {"id":"a","formats":[
              {"height":720},
              {"height":90,"ext":"mhtml","format_note":"storyboard"},
              {"height":45,"vcodec":"none"},
              {"height":480,"vcodec":"avc1"}]}
            """);
        Assert.Equal([720, 480], info.AvailableHeights);
    }

    [Fact]
    public void InvalidJsonThrows() => Assert.ThrowsAny<Exception>(() => Parse("not json"));

    [Fact]
    public void EstimatesVideoSizePreferringH264AndM4A()
    {
        var info = Parse("""
            {"id":"a","duration":100,"formats":[
              {"height":1080,"vcodec":"avc1.640028","acodec":"none","filesize":50000000},
              {"height":1080,"vcodec":"vp09.00.40.08","acodec":"none","filesize":40000000},
              {"height":720,"vcodec":"avc1.4d401f","acodec":"none","filesize_approx":20000000},
              {"height":2160,"vcodec":"vp09.00.51.08","acodec":"none","tbr":16000},
              {"vcodec":"none","acodec":"mp4a.40.2","filesize":3000000},
              {"vcodec":"none","acodec":"opus","filesize":2500000}
            ]}
            """);
        Assert.Equal(53_000_000, info.EstimatedVideoBytes(1080));
        Assert.Equal(23_000_000, info.EstimatedVideoBytes(900));
        Assert.Equal(203_000_000, info.EstimatedVideoBytes(2160));
        Assert.Equal(203_000_000, info.EstimatedVideoBytes(null));
        Assert.Null(info.EstimatedVideoBytes(360));
    }

    [Fact]
    public void EstimatesAudioSizeFromBitrateAndDuration()
    {
        Assert.Equal(1_440_000, new MediaInfo("", null, 60, null, []).EstimatedAudioBytes(192));
        Assert.Null(new MediaInfo("", null, null, null, []).EstimatedAudioBytes(192));
    }

    [Fact]
    public void CombinedFormatsCountOnce() =>
        Assert.Equal(1_000_000, Parse("""{"id":"a","duration":10,"formats":[{"height":640,"vcodec":"avc1","acodec":"mp4a","filesize":1000000}]}""")
            .EstimatedVideoBytes(640));

    [Fact]
    public void IgnoresHlsCopiesWhenDirectDownloadExists()
    {
        var info = Parse("""
            {"id":"a","duration":100,"formats":[
              {"height":1080,"vcodec":"avc1.64002A","acodec":"none","protocol":"m3u8_native","tbr":7400},
              {"height":1080,"vcodec":"avc1.64002A","acodec":"none","protocol":"https","filesize":257000000},
              {"vcodec":"none","acodec":"mp4a.40.2","protocol":"https","filesize":30000000}
            ]}
            """);
        Assert.Equal(287_000_000, info.EstimatedVideoBytes(1080));
    }

    [Fact]
    public void VerticalVideoIsNamedByShortSide()
    {
        var info = Parse("""{"id":"a","formats":[{"height":1920,"width":1080,"vcodec":"avc1"},{"height":1280,"width":720,"vcodec":"avc1"},{"height":1080,"width":1920,"vcodec":"avc1"}]}""");
        Assert.Equal(1080, info.QualityName(1920));
        Assert.Equal(720, info.QualityName(1280));
        Assert.Equal(1080, info.QualityName(1080));
        Assert.Equal(999, info.QualityName(999));
    }

    [Fact]
    public void RemembersQualityClosestToLastChoice()
    {
        var info = new MediaInfo("t", null, null, null, [2160, 1080, 720, 480]);
        Assert.Equal(2160, info.HeightClosestTo(null));
        Assert.Equal(1080, info.HeightClosestTo(1080));
        Assert.Equal(720, info.HeightClosestTo(900));
        Assert.Equal(480, info.HeightClosestTo(360));
    }

    [Fact]
    public void WarnsWhenChosenQualityWontOpenInDefaultPlayer()
    {
        MediaInfo.Stream[] streams =
        [
            new(2160, 3840, "vp09.00.50.08", "none", 900, false),
            new(1080, 1920, "avc1.640028", "none", 300, false),
            new(1080, 1920, "vp09.00.40.08", "none", 250, false),
        ];
        var info = new MediaInfo("t", null, null, null, [2160, 1080], streams);
        Assert.False(info.OpensInDefaultPlayer(2160));
        Assert.False(info.OpensInDefaultPlayer(null));
        Assert.True(info.OpensInDefaultPlayer(1080));
        Assert.True(new MediaInfo("t", null, null, null, [720]).OpensInDefaultPlayer(720));
    }
}
