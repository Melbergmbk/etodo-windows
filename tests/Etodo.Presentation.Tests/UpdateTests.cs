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
        Assert.Equal(0, u.Installs);
        Assert.Equal("İndirme bitince güncellenebilir.", vm.Message);
    }

    [Fact]
    public async Task InstallReportsProgress()
    {
        var (vm, u, _) = Make();
        u.Check = _ => Task.FromResult<AppUpdate?>(new AppUpdate("0.1.0.5", null));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        u.Install = async (_, p, _) => { p.Report(0.5); await gate.Task; };
        await vm.CheckAsync(manual: false);
        var install = vm.InstallAsync();
        await WaitFor(() => vm.InstallProgress == 0.5);
        gate.SetResult();
        await install;
        Assert.Equal(1, u.Installs);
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
