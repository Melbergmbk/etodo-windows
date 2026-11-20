using Etodo.Presentation;

namespace Etodo.Presentation.Tests;

public class FormattingTests
{
    [Fact] public void Megabytes() => Assert.Equal("~310 MB", Formatting.Size(310_000_000));
    [Fact] public void Gigabytes() => Assert.Equal("~1,2 GB", Formatting.Size(1_200_000_000));
    [Fact] public void UnderOneMegabyte() => Assert.Equal("<1 MB", Formatting.Size(850_000));
    [Fact] public void UnknownSizeIsBlank() => Assert.Null(Formatting.Size(null));
    [Fact] public void ZeroSizeIsBlank() => Assert.Null(Formatting.Size(0));

    [Fact] public void MinutesAndSeconds() => Assert.Equal("12:48", Formatting.Duration(768));
    [Fact] public void Hours() => Assert.Equal("1:02:03", Formatting.Duration(3723));
    [Fact] public void UnknownDurationIsBlank() { Assert.Null(Formatting.Duration(null)); Assert.Null(Formatting.Duration(0)); }

    [Fact]
    public void QualityLabels()
    {
        Assert.Equal("4K", Formatting.QualityLabel(2160));
        Assert.Equal("2K", Formatting.QualityLabel(1440));
        Assert.Equal("1080p", Formatting.QualityLabel(1080));
    }

    [Fact]
    public void SpeedLikeMac()
    {
        Assert.Equal("3,4 MB/sn", Formatting.Speed(3_400_000));
        Assert.Equal("820 KB/sn", Formatting.Speed(820_000));
    }

    /// Mac: süre biçimi + " kaldı" (DownloadsList.swift).
    [Fact]
    public void EtaLikeMac()
    {
        Assert.Equal("0:45 kaldı", Formatting.Eta(45));
        Assert.Equal("2:30 kaldı", Formatting.Eta(150));
    }

    [Fact]
    public void RelativeTimes()
    {
        var now = new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.FromHours(3));
        Assert.Equal("az önce", Formatting.Ago(now.AddSeconds(-20), now));
        Assert.Equal("5 dakika önce", Formatting.Ago(now.AddMinutes(-5), now));
        Assert.Equal("2 saat önce", Formatting.Ago(now.AddMinutes(-150), now));
        Assert.Equal("dün", Formatting.Ago(now.AddHours(-26), now));
        Assert.Equal("4 gün önce", Formatting.Ago(now.AddDays(-4), now));
        Assert.Equal("3 Kasım", Formatting.Ago(now.AddDays(-17), now));
    }
}
