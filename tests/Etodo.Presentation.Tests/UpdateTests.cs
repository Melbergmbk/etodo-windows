using Etodo.Core;
using Etodo.Presentation.Settings;
using Etodo.Presentation.Tests.Fakes;
using Etodo.Presentation.Updates;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class UpdateTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.FromHours(3));

    private static (UpdateViewModel, FakeAppUpdater, Kit) Make(AppSettings? settings = null)
    {
        var k = Samples.Make(settings);
        var u = new FakeAppUpdater();
        return (new UpdateViewModel(k.Model, u, () => Now), u, k);
    }

    private static Func<CancellationToken, Task<AppUpdate?>> Found(string version) =>
        _ => Task.FromResult<AppUpdate?>(new AppUpdate(version, null));

    [Fact]
    public async Task AvailableShowsBadge()
    {
        var (vm, u, _) = Make();
        u.Check = _ => Task.FromResult<AppUpdate?>(new AppUpdate("0.1.0.5", null));
        await vm.CheckAsync(manual: false);
        Assert.Equal(UpdateBadgeState.UpdateAvailable, vm.Badge);
        Assert.Equal("0.1.0.5", vm.Available!.Version);
    }

    [Fact]
    public async Task UpToDateManualSaysCurrent()
    {
        var (vm, _, k) = Make();
        await vm.CheckAsync(manual: true);
        Assert.Equal("Etodo güncel.", vm.Message);
        Assert.Equal(Now, k.Store.Settings.LastAppUpdateCheck);
        Assert.Equal(UpdateBadgeState.Hidden, vm.Badge);
    }

    [Fact]
    public async Task UpToDateBackgroundSaysNothing()
    {
        var (vm, _, _) = Make();
        await vm.CheckAsync(manual: false);
        Assert.Null(vm.Message);
    }

    [Fact]
    public async Task FailedCheckIsNotSuccess()
    {
        var before = Now.AddDays(-3);
        var (vm, u, k) = Make(new AppSettings { DisclaimerAccepted = true, LastAppUpdateCheck = before });
        u.Check = _ => throw new UserFacingException(new UserFacingError(ErrorKind.NoInternet));
        await vm.CheckAsync(manual: true);
        Assert.Equal("Güncellemeler denetlenemedi; internet bağlantını kontrol et.", vm.Message);
        Assert.Equal(before, k.Store.Settings.LastAppUpdateCheck);
        Assert.Equal(UpdateBadgeState.CheckOverdue, vm.Badge);
    }

    [Fact]
    public async Task UnexpectedCheckErrorIsTreatedAsFailure()
    {
        var (vm, u, _) = Make();
        u.Check = _ => throw new HttpRequestException("404");
        await vm.CheckAsync(manual: true);
        Assert.Equal("Güncellemeler denetlenemedi; internet bağlantını kontrol et.", vm.Message);
        Assert.Null(vm.Available);
    }

    [Fact]
    public async Task InstallWaitsForDownloads()
    {
        var (vm, u, k) = Make();
        u.Check = _ => Task.FromResult<AppUpdate?>(new AppUpdate("0.1.0.5", null));
        await k.Model.PrepareToolsAsync();
        k.Downloader.Download = (_, _, ct) => FakeDownloader.Hang(ct).ContinueWith<IReadOnlyList<string>>(_ => [], TaskScheduler.Default);
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        k.Model.StartDownload();
        Assert.True(k.Model.IsBusy);
        await vm.CheckAsync(manual: false);
        await vm.InstallAsync();
        Assert.Empty(u.Installs);
        Assert.Equal("İndirme bitince güncellenebilir.", vm.Message);
    }

    [Fact]
    public async Task InstallReportsProgressThenRelaunches()
    {
        var (vm, u, _) = Make();
        u.Check = Found("0.1.0.5");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        u.Download = async (_, p, _) => { p.Report(0.5); await gate.Task; };
        await vm.CheckAsync(manual: false);
        var install = vm.InstallAsync();
        await WaitFor(() => vm.InstallProgress == 0.5);
        gate.SetResult();
        await install;
        Assert.Equal([("0.1.0.5", true)], u.Installs);
    }

    [Fact]
    public async Task BackgroundDownloadsAndTells()
    {
        var (vm, u, k) = Make();
        u.Check = Found("0.1.0.5");
        await vm.AutoUpdateAsync(CancellationToken.None);
        Assert.Equal(1, u.Downloads);
        Assert.True(vm.IsReady);
        Assert.Empty(u.Installs);
        Assert.Equal("Yeni sürüm hazır; Etodo kapanınca kurulacak", k.Model.Toast);
        Assert.Empty(k.Platform.Announced);
        Assert.Null(vm.InstallProgress);
    }

    [Fact]
    public async Task BackgroundUsesWindowsNoticeWhenNotInFront()
    {
        var (vm, u, k) = Make();
        k.Platform.IsAppActive = false;
        u.Check = Found("0.1.0.5");
        await vm.AutoUpdateAsync(CancellationToken.None);
        Assert.Equal([("Yeni sürüm hazır", "Etodo 0.1.0 (5), uygulama kapanınca kurulacak.")], k.Platform.Announced);
    }

    [Fact]
    public async Task ReadyVersionIsNotDownloadedOrAnnouncedAgain()
    {
        var (vm, u, k) = Make();
        k.Platform.IsAppActive = false;
        u.Check = Found("0.1.0.5");
        await vm.AutoUpdateAsync(CancellationToken.None);
        await vm.AutoUpdateAsync(CancellationToken.None);
        Assert.Equal(1, u.Downloads);
        Assert.Single(k.Platform.Announced);
        u.Check = Found("0.1.0.6");
        await vm.AutoUpdateAsync(CancellationToken.None);
        Assert.Equal(2, u.Downloads);
        await vm.InstallOnExitAsync();
        Assert.Equal([("0.1.0.6", false)], u.Installs);
    }

    [Fact]
    public async Task FailedBackgroundDownloadIsSilentAndRetried()
    {
        var (vm, u, k) = Make();
        u.Check = Found("0.1.0.5");
        u.Download = (_, _, _) => throw new HttpRequestException("koptu");
        await vm.AutoUpdateAsync(CancellationToken.None);
        Assert.False(vm.IsReady);
        Assert.Null(vm.Message);
        Assert.Null(k.Model.Toast);
        Assert.Equal(UpdateBadgeState.UpdateAvailable, vm.Badge);
        u.Download = (_, _, _) => Task.CompletedTask;
        await vm.AutoUpdateAsync(CancellationToken.None);
        Assert.True(vm.IsReady);
    }

    [Fact]
    public async Task ExitWithoutReadyUpdateInstallsNothing()
    {
        var (vm, u, _) = Make();
        Assert.False(await vm.InstallOnExitAsync());
        u.Check = Found("0.1.0.5");
        await vm.CheckAsync(manual: false);
        Assert.False(await vm.InstallOnExitAsync());
        Assert.Empty(u.Installs);
    }

    [Fact]
    public async Task ExitInstallFailureDoesNotBlockClosing()
    {
        var (vm, u, _) = Make();
        u.Check = Found("0.1.0.5");
        await vm.AutoUpdateAsync(CancellationToken.None);
        u.Install = (_, _) => throw new InvalidOperationException();
        Assert.False(await vm.InstallOnExitAsync());
    }

    [Fact]
    public async Task ReadyUpdateInstallsNowWithoutDownloadingAgain()
    {
        var (vm, u, _) = Make();
        u.Check = Found("0.1.0.5");
        await vm.AutoUpdateAsync(CancellationToken.None);
        await vm.InstallAsync();
        Assert.Equal(1, u.Downloads);
        Assert.Equal([("0.1.0.5", true)], u.Installs);
    }

    [Fact]
    public async Task InstallDuringBackgroundDownloadSharesIt()
    {
        var (vm, u, _) = Make();
        u.Check = Found("0.1.0.5");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        u.Download = (_, _, _) => gate.Task;
        var auto = vm.AutoUpdateAsync(CancellationToken.None);
        await WaitFor(() => u.Downloads == 1);
        var install = vm.InstallAsync();
        gate.SetResult();
        await Task.WhenAll(auto, install);
        Assert.Equal(1, u.Downloads);
        Assert.Equal([("0.1.0.5", true)], u.Installs);
    }

    [Fact]
    public async Task DownloadStartedMeanwhileStopsInstallNow()
    {
        var (vm, u, k) = Make();
        await k.Model.PrepareToolsAsync();
        k.Downloader.Download = (_, _, ct) => FakeDownloader.Hang(ct).ContinueWith<IReadOnlyList<string>>(_ => [], TaskScheduler.Default);
        k.Model.Link = YouTube;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
        u.Check = Found("0.1.0.5");
        u.Download = (_, _, _) => { k.Model.StartDownload(); return Task.CompletedTask; };
        await vm.CheckAsync(manual: false);
        await vm.InstallAsync();
        Assert.Empty(u.Installs);
        Assert.Equal(UpdateViewModel.BusyText, vm.Message);
        Assert.True(vm.IsReady);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("0.1.0 (5)", null)]
    [InlineData("0.1.0 (4)", "Etodo güncellendi: 0.1.0 (5)")]
    public void TellsOnceAfterUpdate(string? before, string? toast)
    {
        var (vm, _, k) = Make(new AppSettings { DisclaimerAccepted = true, LastRunVersion = before });
        vm.AnnounceIfUpdated("0.1.0 (5)");
        Assert.Equal(toast, k.Model.Toast);
        Assert.Equal("0.1.0 (5)", k.Store.Settings.LastRunVersion);
    }

    [Fact]
    public async Task SecondCheckWhileCheckingIgnored()
    {
        var (vm, u, _) = Make();
        var gate = new TaskCompletionSource<AppUpdate?>(TaskCreationOptions.RunContinuationsAsynchronously);
        u.Check = _ => gate.Task;
        var first = vm.CheckAsync(manual: true);
        Assert.True(vm.IsChecking);
        await vm.CheckAsync(manual: true);
        gate.SetResult(null);
        await first;
        Assert.Equal(1, u.Checks);
        Assert.False(vm.IsChecking);
    }

    [Fact]
    public void DisplayVersionShowsBuildInParentheses()
    {
        Assert.Equal("0.1.0 (7)", new AppUpdate("0.1.0.7", null).DisplayVersion);
        Assert.Equal("1.2.3", new AppUpdate("1.2.3", null).DisplayVersion);
    }
}
