using Etodo.Presentation.Samples;

namespace Etodo.Presentation.Tests;

/// Ekran görüntüsü kipindeki her örnek durum gerçekten o duruma ulaşır.
public class SampleStatesTests
{
    public static TheoryData<string> AllNames() => [.. SampleStates.Names];

    [Theory]
    [MemberData(nameof(AllNames))]
    public async Task EveryStateBuilds(string name)
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var scene = await SampleStates.BuildAsync(name, Path.Combine(Path.GetTempPath(), $"etodo-ornek-{Guid.NewGuid():N}"));
        var m = scene.Main;
        Assert.Equal(name, scene.Name);
        switch (name)
        {
            case "Disclaimer": Assert.False(m.DisclaimerAccepted); break;
            case "Setup": Assert.Equal(ToolsState.Preparing, m.ToolsState); break;
            case "SetupFailed": Assert.Equal(ToolsState.Failed, m.ToolsState); Assert.NotNull(m.Error); break;
            case "Empty": Assert.Null(m.Site); Assert.Equal(ToolsState.Ready, m.ToolsState); break;
            case "Loading": Assert.Equal(PreviewState.Loading, m.Preview); break;
            case "Preview" or "LongTitle": Assert.IsType<PreviewState.Media>(m.Preview); break;
            case "PreviewAudio": Assert.Equal(FormatKind.Audio, m.FormatKind); break;
            case "ManyQualities": Assert.Equal(8, m.VideoChips.Count); break;
            case "Gallery": Assert.Equal(PreviewState.Gallery, m.Preview); break;
            case "Downloading": Assert.IsType<DownloadPhase.Downloading>(m.Phase); Assert.Single(m.Queue); Assert.NotEmpty(m.History); break;
            case "Queued": Assert.Equal(2, m.Queue.Count); Assert.IsType<PreviewState.Media>(m.Preview); break;
            case "Error": Assert.NotNull(m.Error); break;
            case "History": Assert.Equal(3, m.History.Count); break;
            case "CookieNotice": Assert.NotNull(m.CookieNotice); break;
            case "Update-Badge" or "Update-Dialog":
                Assert.Equal(Etodo.Core.UpdateBadgeState.UpdateAvailable, scene.Updates!.Badge);
                Assert.Equal("0.1.0.7", scene.Updates.Available!.Version);
                break;
            default:
                Assert.StartsWith("Settings-", name);
                Assert.NotNull(scene.Settings);
                Assert.Equal(5, scene.Settings!.Tools.Count);
                Assert.Equal(3, scene.Settings.ActivityLines.Count);
                break;
        }
        if (name == "Settings-General") Assert.NotNull(scene.Settings!.BrowserNote);
        m.Shutdown();
    }
}
