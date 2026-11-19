namespace Etodo.Core.Tests;

public class ProgressParserTests
{
    [Fact]
    public void TotalBytes() =>
        Assert.Equal(new DownloadProgress(0.5, 2048.5, 3), ProgressParser.Parse("MI|500|1000|NA|2048.5|3"));

    [Fact]
    public void FallsBackToEstimate() =>
        Assert.Equal(new DownloadProgress(0.25, null, null), ProgressParser.Parse("MI|500|NA|2000|NA|NA"));

    [Fact]
    public void NoTotalAtAll() =>
        Assert.Equal(new DownloadProgress(null, 100, null), ProgressParser.Parse("MI|500|NA|NA|100|NA"));

    [Fact]
    public void ClampsAndTrims() => Assert.Equal(1.0, ProgressParser.Parse("MI|1200|1000|NA|NA|NA\r\n")?.Fraction);

    [Fact]
    public void IgnoresOtherLines()
    {
        Assert.Null(ProgressParser.Parse("[info] foo"));
        Assert.Null(ProgressParser.Parse(""));
        Assert.Null(ProgressParser.Parse("MI|bozuk"));
    }
}
