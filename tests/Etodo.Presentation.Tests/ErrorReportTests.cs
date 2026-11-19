using Etodo.Core;

namespace Etodo.Presentation.Tests;

/// "Sorun Bildirimini Kopyala": ekranda görünen metnin aynısı (tanı bilgisi + ayrıntı) panoya gider.
public class ErrorReportTests
{
    [Fact]
    public void DetailPrefersShownDetailsThenErrorDetails()
    {
        Assert.Equal("yt-dlp çıktısı", new ShownError(new UserFacingError(ErrorKind.Unknown, Details: "iç"), "  yt-dlp çıktısı \n").DetailText);
        Assert.Equal("iç", new ShownError(new UserFacingError(ErrorKind.Unknown, Details: " iç "), "").DetailText);
        Assert.Equal("", new ShownError(new UserFacingError(ErrorKind.NoInternet), "").DetailText);
    }

    [Fact]
    public async Task CopyReportJoinsDiagnosticsAndDetail()
    {
        var k = await Samples.Ready();
        var shown = new ShownError(new UserFacingError(ErrorKind.Unknown), "ERROR: bozuk");
        Assert.Equal(k.Model.Diagnostics + "\n\nERROR: bozuk", k.Model.ReportText(shown));
        k.Model.CopyReport(shown);
        Assert.Equal([k.Model.ReportText(shown)], k.Platform.Copied);
        k.Model.Shutdown();
    }
}
