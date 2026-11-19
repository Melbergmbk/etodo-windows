namespace Etodo.Core.Tests;

public class DownloadHistoryTests
{
    private static DownloadRecord Record(int n) => new(
        Guid.NewGuid(), $"Video {n}", "1080p", $"https://youtu.be/{n}", Site.YouTube,
        new MediaFormat.Video(1080), n % 2 == 0, [$@"C:\tmp\{n}.mp4"], DateTimeOffset.UtcNow);

    [Fact]
    public void NewestFirstAndCappedAtTwenty()
    {
        IReadOnlyList<DownloadRecord> list = [];
        for (var n = 1; n <= 25; n++) list = DownloadHistory.Adding(Record(n), list);
        Assert.Equal(20, list.Count);
        Assert.Equal("Video 25", list[0].Title);
        Assert.Equal("Video 6", list[^1].Title);
    }

    [Fact]
    public void DownloadingTheSameThingAgainKeepsOneRow()
    {
        var list = DownloadHistory.Adding(Record(1), []);
        list = DownloadHistory.Adding(Record(2), list);
        list = DownloadHistory.Adding(Record(1), list);
        Assert.Equal(["Video 1", "Video 2"], list.Select(r => r.Title));
        var mp3 = Record(1) with { Format = new MediaFormat.Audio(192) };
        Assert.Equal(3, DownloadHistory.Adding(mp3, list).Count);
    }

    [Fact]
    public void RoundTripsAllFormats()
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        IReadOnlyList<DownloadRecord> list =
        [
            Record(1) with { FinishedAt = at },
            new(Guid.NewGuid(), "Ses", "MP3", "x", Site.Other, new MediaFormat.Audio(192), false, [], at),
            new(Guid.NewGuid(), "Foto", "Orijinal", "y", Site.Instagram, new MediaFormat.Images(), false, [@"C:\a.jpg", @"C:\b.jpg"], at),
            new(Guid.NewGuid(), "En iyi", "", "z", Site.YouTube, new MediaFormat.Video(null), true, [], at),
        ];
        Assert.Equal(list, DownloadHistory.Decode(DownloadHistory.Encode(list)));
    }

    [Fact]
    public void GarbageDecodesToEmpty()
    {
        Assert.Empty(DownloadHistory.Decode("bozuk"u8.ToArray()));
        Assert.Empty(DownloadHistory.Decode(null));
    }
}
