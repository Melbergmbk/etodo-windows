using Etodo.Core;
using Etodo.Core.Tools;
using Etodo.Presentation.Settings;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class MainStartupTests
{
    [Fact]
    public async Task NothingRunsBeforeDisclaimer()
    {
        var k = Make(new AppSettings());
        await k.Model.PrepareToolsAsync();
        Assert.Equal(ToolsState.Checking, k.Model.ToolsState);
        Assert.Equal(0, k.Tools.LeftoverCalls);
        k.Model.AcceptDisclaimer();
        Assert.True(k.Store.Settings.DisclaimerAccepted);
        await k.Model.PrepareToolsAsync();
        Assert.Equal(ToolsState.Ready, k.Model.ToolsState);
    }

    [Fact]
    public async Task MissingToolsShowSetupThenReady()
    {
        var gate = new TaskCompletionSource();
        var k = Make(tools: t =>
        {
            t.SetMissing(ToolKind.Deno);
            t.Install = async (progress, _) =>
            {
                progress(ToolKind.Deno, 0.4);
                progress(ToolKind.Deno, 0.2);
                await gate.Task;
            };
        });
        var run = k.Model.PrepareToolsAsync();
        await WaitFor(() => k.Model.SetupProgress.GetValueOrDefault(ToolKind.Deno) > 0);
        Assert.Equal(ToolsState.Preparing, k.Model.ToolsState);
        Assert.Equal([ToolKind.Deno], k.Model.SetupKinds);
        Assert.Equal(0.4, k.Model.SetupProgress[ToolKind.Deno]);
        gate.SetResult();
        await run;
        Assert.Equal(ToolsState.Ready, k.Model.ToolsState);
    }

    [Fact]
    public async Task InstallFailureShowsError()
    {
        var k = Make(tools: t =>
        {
            t.SetMissing(ToolKind.Python);
            t.Install = (_, _) => throw new UserFacingException(new UserFacingError(ErrorKind.NoInternet));
        });
        await k.Model.PrepareToolsAsync();
        Assert.Equal(ToolsState.Failed, k.Model.ToolsState);
        Assert.Equal(ErrorKind.NoInternet, k.Model.Error?.Error.Kind);
        // "Tekrar dene"
        k.Tools.Install = (_, _) => Task.CompletedTask;
        await k.Model.PrepareToolsAsync();
        Assert.Equal(ToolsState.Ready, k.Model.ToolsState);
        Assert.Null(k.Model.Error);
    }

    [Fact]
    public async Task StaleCheckUpdatesInBackgroundAndToasts()
    {
        var k = await Ready(tools: t =>
        {
            t.LastCheckValue = DateTimeOffset.Now.AddDays(-3);
            t.Update = _ => Task.FromResult<IReadOnlyList<ToolKind>>([ToolKind.YtDlp]);
        });
        await WaitFor(() => k.Model.Toast is not null);
        Assert.Equal("İndirme araçları güncellendi", k.Model.Toast);
        Assert.Equal(1, k.Tools.UpdateCalls);
    }

    [Fact]
    public async Task FreshCheckDoesNotUpdate()
    {
        var k = await Ready();
        await Task.Delay(100);
        Assert.Equal(0, k.Tools.UpdateCalls);
    }

    [Fact]
    public async Task PeriodicCheckRepeats()
    {
        var k = Make();
        k = k with { Model = new MainViewModel(k.Store, k.Platform, k.Tools, (_, _) => k.Downloader) { PeriodicInterval = TimeSpan.FromMilliseconds(50) } };
        await k.Model.PrepareToolsAsync();
        await WaitFor(() => k.Tools.UpdateCalls >= 2);
        k.Model.Shutdown();
    }

    [Fact]
    public async Task ToastDisappears()
    {
        var k = Make(tools: t =>
        {
            t.LastCheckValue = null;
            t.Update = _ => Task.FromResult<IReadOnlyList<ToolKind>>([ToolKind.Ffmpeg]);
        });
        k = k with { Model = new MainViewModel(k.Store, k.Platform, k.Tools, (_, _) => k.Downloader) { ToastDuration = TimeSpan.FromMilliseconds(50) } };
        // Yavaş makinede 50 ms'lik bildirim yoklamadan önce gelip gidebilir; görülen değerler kaydedilir.
        var seen = new System.Collections.Concurrent.ConcurrentQueue<string?>();
        k.Model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(MainViewModel.Toast)) seen.Enqueue(k.Model.Toast); };
        await k.Model.PrepareToolsAsync();
        await WaitFor(() => seen.Any(t => t is not null));
        await WaitFor(() => k.Model.Toast is null && seen.Last() is null);
        Assert.Equal("İndirme araçları güncellendi", seen.First(t => t is not null));
    }

    [Fact]
    public async Task CookieNoticeAskedOnceThenRemembered()
    {
        var k = await Ready();
        var ask = k.Downloader.BeforeCookies!(Browser.Firefox);
        await WaitFor(() => k.Model.CookieNotice is not null);
        Assert.Equal(Browser.Firefox, k.Model.CookieNotice);
        k.Model.AnswerCookieNotice(true);
        Assert.True(await ask);
        Assert.Null(k.Model.CookieNotice);
        Assert.True(k.Store.Settings.CookieNoticeShown);
        Assert.True(await k.Downloader.BeforeCookies!(Browser.Firefox));
    }

    [Fact]
    public async Task DecliningCookieNoticeIsNotRemembered()
    {
        var k = await Ready();
        var ask = k.Downloader.BeforeCookies!(Browser.Chrome);
        await WaitFor(() => k.Model.CookieNotice is not null);
        k.Model.AnswerCookieNotice(false);
        Assert.False(await ask);
        Assert.False(k.Store.Settings.CookieNoticeShown);
    }

    [Fact]
    public async Task ClipboardLinkDetected()
    {
        var k = await Ready();
        k.Platform.Clipboard = "merhaba";
        k.Model.RefreshClipboard();
        Assert.False(k.Model.ClipboardHasLink);
        k.Platform.Clipboard = "  " + Samples.YouTube + "\n";
        k.Model.RefreshClipboard();
        Assert.True(k.Model.ClipboardHasLink);
        k.Model.PasteFromClipboard();
        Assert.Equal(Samples.YouTube, k.Model.Link);
    }
}
