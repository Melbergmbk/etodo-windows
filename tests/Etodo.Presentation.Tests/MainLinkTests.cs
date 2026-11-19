using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Presentation.Settings;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class MainLinkTests
{
    [Fact]
    public async Task PastingYouTubeLinkSelectsTabAndPreviews()
    {
        var k = await Ready();
        k.Model.Link = YouTube;
        Assert.Equal(Site.YouTube, k.Model.Site);
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        Assert.Equal("İstanbul'da Bir Gün", ((PreviewState.Media)k.Model.Preview).Info.Title);
        Assert.Equal(1, k.Tools.BeginCalls);
        Assert.Equal(1, k.Tools.EndCalls);
    }

    [Fact]
    public async Task InvalidLinkEmptiesPreview()
    {
        var k = await Ready();
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        k.Model.Link = "bu bir link değil";
        Assert.Equal(PreviewState.Empty, k.Model.Preview);
    }

    [Fact]
    public async Task NewLinkCancelsPreviousFetch()
    {
        var k = await Ready();
        k.Downloader.Fetch = async (r, ct) =>
        {
            if (r.Url.Host.Contains("youtube")) await Etodo.Presentation.Tests.Fakes.FakeDownloader.Hang(ct);
            return new FetchResult.Media(Info("Reel"));
        };
        k.Model.Link = YouTube;
        await WaitFor(() => k.Downloader.Fetched.Count == 1);
        k.Model.Link = Instagram;
        Assert.Equal(Site.Instagram, k.Model.Site);
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        Assert.Equal("Reel", ((PreviewState.Media)k.Model.Preview).Info.Title);
        await Task.Delay(50);
        Assert.Null(k.Model.Error);
        Assert.IsType<PreviewState.Media>(k.Model.Preview);
    }

    [Fact]
    public async Task GalleryPreview()
    {
        var k = await Ready();
        k.Downloader.Fetch = (_, _) => Task.FromResult<FetchResult>(new FetchResult.Images());
        k.Model.Link = "https://www.instagram.com/p/XYZ/";
        await WaitFor(() => k.Model.Preview == PreviewState.Gallery);
    }

    [Fact]
    public async Task PreferredHeightApplied()
    {
        var k = await Ready(new AppSettings { DisclaimerAccepted = true, VideoHeight = 720 });
        k.Downloader.Fetch = (_, _) => Task.FromResult<FetchResult>(new FetchResult.Media(Info(heights: [1080, 720, 480])));
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        Assert.Equal(720, k.Model.VideoHeight);
        k.Downloader.Fetch = (_, _) => Task.FromResult<FetchResult>(new FetchResult.Media(Info(heights: [480, 360])));
        k.Model.Link = YouTube + "&t=1";
        await WaitFor(() => k.Model.VideoHeight == 480);
        // Videoya göre seçilen en yakın kalite tercihi değiştirmez.
        Assert.Equal(720, k.Store.Settings.VideoHeight);
    }

    [Fact]
    public async Task FetchErrorShowsMessage()
    {
        var k = await Ready();
        k.Downloader.LastErrorOutput = "ERROR: Private video";
        k.Downloader.Fetch = (_, _) => throw new UserFacingException(new UserFacingError(ErrorKind.PrivateOrDeleted));
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Error is not null);
        Assert.Equal(ErrorKind.PrivateOrDeleted, k.Model.Error!.Error.Kind);
        Assert.Equal("ERROR: Private video", k.Model.Error.Details);
        Assert.Equal(PreviewState.Empty, k.Model.Preview);
        k.Model.DismissError();
        Assert.Null(k.Model.Error);
    }

    [Fact]
    public async Task ToolUpdateRetriedOnce()
    {
        var k = await Ready();
        var calls = 0;
        k.Downloader.Fetch = (_, _) => ++calls == 1
            ? throw new UserFacingException(new UserFacingError(ErrorKind.NeedsToolUpdate))
            : Task.FromResult<FetchResult>(new FetchResult.Media(Info()));
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        Assert.Equal(1, k.Tools.UpdateCalls);
        Assert.Equal(2, k.Tools.BeginCalls);
        Assert.Equal(2, k.Tools.EndCalls);
    }

    [Fact]
    public async Task SelectSiteClearsLink()
    {
        var k = await Ready();
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        k.Model.SelectSite(Site.Instagram);
        Assert.Equal(Site.Instagram, k.Model.Site);
        Assert.Equal("", k.Model.Link);
        Assert.Equal(PreviewState.Empty, k.Model.Preview);
    }

    [Fact]
    public async Task RequestUsesSettings()
    {
        var k = await Ready(new AppSettings { DisclaimerAccepted = true, Browser = Browser.Edge, Destination = Path.Combine(Path.GetTempPath(), "Arşiv") });
        k.Model.Link = YouTube;
        await WaitFor(() => k.Downloader.Fetched.Count == 1);
        Assert.Equal(Browser.Edge, k.Downloader.Fetched[0].Browser);
        Assert.Equal(Path.Combine(Path.GetTempPath(), "Arşiv"), k.Downloader.Fetched[0].Destination);
    }
}
