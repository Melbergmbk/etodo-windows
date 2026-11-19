using Etodo.Core;
using Etodo.Presentation.Settings;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class MainFormatTests
{
    [Fact]
    public async Task ChipsShowSizes()
    {
        var k = await Previewing(SizedInfo());
        var chips = k.Model.VideoChips;
        Assert.Equal(["En iyi · 4K", "1080p", "720p", "480p"], chips.Select(c => c.Label));
        Assert.Equal(["~1,2 GB", "~310 MB", "~160 MB", "~85 MB"], chips.Select(c => c.SizeText));
        Assert.True(chips[0].IsSelected);
        k.Model.SelectQuality(720);
        Assert.Equal(720, k.Model.VideoHeight);
        Assert.True(k.Model.VideoChips[2].IsSelected);
        Assert.Equal(720, k.Store.Settings.VideoHeight);
    }

    [Fact]
    public async Task EightQualitiesAllOffered()
    {
        var k = await Previewing(Info(heights: [2160, 1440, 1080, 720, 480, 360, 240, 144]));
        Assert.Equal(["En iyi · 4K", "2K", "1080p", "720p", "480p", "360p", "240p", "144p"], k.Model.VideoChips.Select(c => c.Label));
    }

    [Fact]
    public async Task UnknownSizesAreBlank()
    {
        var k = await Previewing(Info(duration: null));
        Assert.All(k.Model.VideoChips, c => Assert.Null(c.SizeText));
        k.Model.FormatKind = FormatKind.Audio;
        Assert.All(k.Model.AudioChips, c => Assert.Null(c.SizeText));
        Assert.Null(k.Model.EstimateText);
    }

    [Fact]
    public async Task EstimateTextForSelected()
    {
        var k = await Previewing(SizedInfo());
        Assert.Equal("Tahmini boyut: ~1,2 GB · 12:48", k.Model.EstimateText);
        k.Model.SelectQuality(1080);
        Assert.Equal("Tahmini boyut: ~310 MB · 12:48", k.Model.EstimateText);
    }

    [Fact]
    public async Task EstimateTextWithoutSize()
    {
        var k = await Previewing(Info());
        Assert.Equal("12:48", k.Model.EstimateText);
    }

    [Fact]
    public async Task AudioChipsAndChoiceRemembered()
    {
        var k = await Previewing(SizedInfo());
        k.Model.FormatKind = FormatKind.Audio;
        Assert.Equal(["320 kbps", "192 kbps", "128 kbps"], k.Model.AudioChips.Select(c => c.Label));
        Assert.Equal("~31 MB", k.Model.AudioChips[0].SizeText);
        Assert.True(k.Model.AudioChips[1].IsSelected);
        k.Model.SelectQuality(128);
        Assert.Equal("Tahmini boyut: ~12 MB · 12:48", k.Model.EstimateText);
        Assert.Equal("audio", k.Store.Settings.FormatKind);
        Assert.Equal(128, k.Store.Settings.AudioKbps);
        var again = Make(k.Store.Settings);
        Assert.Equal(FormatKind.Audio, again.Model.FormatKind);
        Assert.Equal(128, again.Model.AudioKbps);
    }

    [Fact]
    public void InvalidSavedKbpsFallsBackTo192() =>
        Assert.Equal(192, Make(new AppSettings { DisclaimerAccepted = true, AudioKbps = 64 }).Model.AudioKbps);

    [Fact]
    public async Task SubtitlesOnlyForYouTubeVideo()
    {
        var k = await Previewing(Info());
        Assert.True(k.Model.OffersSubtitles);
        k.Model.Subtitles = true;
        Assert.True(k.Store.Settings.Subtitles);
        k.Model.FormatKind = FormatKind.Audio;
        Assert.False(k.Model.OffersSubtitles);
        var ig = await Previewing(Info(), Instagram);
        Assert.False(ig.Model.OffersSubtitles);
    }

    [Fact]
    public async Task InstagramPostIsOriginalQuality()
    {
        var k = await Previewing(Info(), "https://www.instagram.com/p/XYZ/");
        Assert.True(k.Model.QualityIsOriginal);
        Assert.Null(k.Model.EstimateText);
        var reel = await Previewing(Info(), Instagram);
        Assert.False(reel.Model.QualityIsOriginal);
    }

    [Fact]
    public async Task PlayerWarningForAv1Only()
    {
        var k = await Previewing(SizedInfo());
        Assert.Equal("Bu kalite Windows'un oynatıcısında açılmayabilir; VLC ile açılır. Her yerde açılması için 1080p seç.", k.Model.PlayerWarning);
        k.Model.SelectQuality(1080);
        Assert.Null(k.Model.PlayerWarning);
        k.Model.SelectQuality(2160);
        k.Model.FormatKind = FormatKind.Audio;
        Assert.Null(k.Model.PlayerWarning);
    }

    [Fact]
    public async Task CanDownloadOnlyWithPreviewAndReadyTools()
    {
        var k = await Ready();
        Assert.False(k.Model.CanDownload);
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.CanDownload);
        var notReady = Make();
        notReady.Model.Link = YouTube;
        Assert.False(notReady.Model.CanDownload);
    }

    [Fact]
    public async Task DerivedValuesRaiseChange()
    {
        var k = await Ready();
        var changed = new List<string?>();
        k.Model.PropertyChanged += (_, e) => { lock (changed) changed.Add(e.PropertyName); };
        k.Downloader.Fetch = (_, _) => Task.FromResult<Etodo.Core.Downloading.FetchResult>(new Etodo.Core.Downloading.FetchResult.Media(SizedInfo()));
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        lock (changed)
            foreach (var name in new[] { nameof(MainViewModel.VideoChips), nameof(MainViewModel.EstimateText), nameof(MainViewModel.CanDownload) })
                Assert.Contains(name, changed);
    }
}
