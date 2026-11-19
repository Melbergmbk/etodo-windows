using Etodo.Core.Tests.Fakes;
using Etodo.Core.Tools;
using static Etodo.Core.Tests.Fakes.ReleaseFixtures;

namespace Etodo.Core.Tests.Tools;

public class ToolManagerTests : ManagerTestBase
{
    [Fact]
    public void RemoveLeftoversDeletesOnlyInterruptedInstallFolders()
    {
        var root = TempRoot();
        var tools = Path.Combine(root, "tools");
        var keep = Path.Combine(tools, "deno", "v1");
        foreach (var d in new[] { Path.Combine(tools, ".staging-abc", "out"), keep }) Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(tools, "deno", ".current-xyz"), "v1");
        Manager(root, new FakeFetcher(), DenoRunner()).RemoveLeftovers();
        Assert.False(Directory.Exists(Path.Combine(tools, ".staging-abc")));
        Assert.False(File.Exists(Path.Combine(tools, "deno", ".current-xyz")));
        Assert.True(Directory.Exists(keep));
    }

    [Fact]
    public async Task ChecksumMismatchInstallsNothing()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1", sumOverride: new string('a', 64));
        Assert.DoesNotContain(ToolKind.Deno, await Manager(root, f, DenoRunner()).UpdateAllAsync(default));
        Assert.Empty(Dirs(root, "deno"));
        Assert.Null(Current(root, "deno"));
    }

    [Fact]
    public async Task ChecksumMismatchSurfacesAsError()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1", sumOverride: new string('a', 64));
        await Assert.ThrowsAsync<UserFacingException>(() => Manager(root, f, DenoRunner()).InstallMissingAsync((_, _) => { }, default));
    }

    [Theory]
    [InlineData(403)]
    [InlineData(429)]
    [InlineData(503)]
    public async Task GithubLimitOrOutageSaysTryLater(int code)
    {
        var f = new FakeFetcher { Failure = new FetchException(code) };
        Assert.Equal(ErrorKind.ServerBusy, await KindOf(() => Manager(TempRoot(), f, DenoRunner()).InstallMissingAsync((_, _) => { }, default)));
    }

    [Fact]
    public async Task FailedHealthCheckKeepsOldVersion()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var m = Manager(root, f, DenoRunner(failingVersion: "v2"));
        Assert.Contains(ToolKind.Deno, await m.UpdateAllAsync(default));
        PublishDeno(f, "v2");
        Assert.DoesNotContain(ToolKind.Deno, await m.UpdateAllAsync(default));
        Assert.Equal("v1", Current(root, "deno"));
        Assert.Equal(["v1"], Dirs(root, "deno"));
    }

    [Fact]
    public async Task SwapWaitsForActiveDownload()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var m = Manager(root, f, DenoRunner());
        await m.UpdateAllAsync(default);
        PublishDeno(f, "v2");
        await m.BeginDownloadAsync();
        var task = Task.Run(() => m.UpdateAllAsync(default));
        await WaitFor(() => f.Requested.Contains(new Uri(DenoUrl("v2"))));
        await Task.Delay(150);
        Assert.Equal("v1", Current(root, "deno"));
        m.EndDownload();
        Assert.Contains(ToolKind.Deno, await task);
        Assert.Equal("v2", Current(root, "deno"));
    }

    [Fact]
    public async Task DownloadStartingRightAfterEndPreventsSwap()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var m = Manager(root, f, DenoRunner());
        await m.UpdateAllAsync(default);
        PublishDeno(f, "v2");
        await m.BeginDownloadAsync();
        var task = Task.Run(() => m.UpdateAllAsync(default));
        await WaitFor(() => f.Requested.Contains(new Uri(DenoUrl("v2"))));
        await Task.Delay(100);
        m.EndDownloadThenBeginForTest();
        await Task.Delay(150);
        Assert.Equal("v1", Current(root, "deno"));
        m.EndDownload();
        Assert.Contains(ToolKind.Deno, await task);
        Assert.Equal("v2", Current(root, "deno"));
    }

    [Fact]
    public async Task BeginDownloadWaitsWhileSwapInProgress()
    {
        var root = TempRoot();
        FakePython(root);
        var gate = new GateRunner();
        var m = Manager(root, new FakeFetcher(), gate);
        var upd = Task.Run(() => m.UpdateAllAsync(default));
        await WaitFor(() => gate.Started);
        Assert.True(gate.Started);
        var began = false;
        var b = Task.Run(async () => { await m.BeginDownloadAsync(); began = true; });
        await Task.Delay(150);
        Assert.False(began);
        gate.Open();
        await b;
        Assert.True(began);
        // Bekleyen indirme iki takas arasına girer; sıradaki takas onun bitmesini bekler.
        m.EndDownload();
        await upd;
    }

    [Fact]
    public async Task OnlyTwoVersionFoldersRemain()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f, DenoRunner());
        foreach (var v in new[] { "v1", "v2", "v3" })
        {
            PublishDeno(f, v);
            Assert.Contains(ToolKind.Deno, await m.UpdateAllAsync(default));
        }
        Assert.Equal(["v2", "v3"], Dirs(root, "deno"));
        Assert.Equal("v3", Current(root, "deno"));
    }

    [Fact]
    public async Task SameVersionIsNotReinstalled()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var m = Manager(root, f, DenoRunner());
        await m.UpdateAllAsync(default);
        Assert.DoesNotContain(ToolKind.Deno, await m.UpdateAllAsync(default));
    }

    [Fact]
    public async Task ConcurrentUpdateAllRunsOnce()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeGet = u => u.AbsoluteUri == DenoApi ? hold.Task : Task.CompletedTask;
        var m = Manager(root, f, DenoRunner());
        var a = m.UpdateAllAsync(default);
        await WaitFor(() => f.Requested.Any(u => u.AbsoluteUri == FfmpegApi));
        await Task.Delay(50);
        var b = m.UpdateAllAsync(default);
        hold.SetResult();
        await Task.WhenAll(a, b);
        Assert.Single(f.Requested, u => u.AbsoluteUri == DenoApi);
    }

    /// Bekleyen tek çağıran vazgeçse de kontrol biter; sonraki çağrı eski sonucu değil yeni kontrolü görür.
    [Fact]
    public async Task UpdateAllAfterAbandonedWaitChecksAgain()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeGet = u => u.AbsoluteUri == DenoApi ? hold.Task : Task.CompletedTask;
        var m = Manager(root, f, DenoRunner());
        using var cts = new CancellationTokenSource();
        var a = m.UpdateAllAsync(cts.Token);
        await WaitFor(() => f.Requested.Any(u => u.AbsoluteUri == DenoApi));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => a);
        hold.SetResult();
        await WaitFor(() => m.LastCheck() is not null);
        await Task.Delay(200);

        f.BeforeGet = null;
        PublishDeno(f, "v2");
        Assert.Contains(ToolKind.Deno, await m.UpdateAllAsync(default));
        Assert.Equal("v2", StatusOf(m, ToolKind.Deno).InstalledVersion);
    }

    [Fact]
    public async Task NetworkFailureIsNoInternet()
    {
        var f = new FakeFetcher { Failure = new HttpRequestException("No such host is known.") };
        Assert.Equal(ErrorKind.NoInternet, await KindOf(() => Manager(TempRoot(), f, DenoRunner()).InstallMissingAsync((_, _) => { }, default)));
    }

    [Fact]
    public async Task StatusAndPathsAfterInstall()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var m = Manager(root, f, DenoRunner());
        await m.UpdateAllAsync(default);
        var st = StatusOf(m, ToolKind.Deno);
        Assert.Equal("v1", st.InstalledVersion);
        Assert.True(st.IsReady);
        Assert.True(File.Exists(m.Paths.Deno));
        Assert.Equal(Path.Combine(root, "tools", "deno", "v1", "deno.exe"), m.Paths.Deno);
    }

    [Fact]
    public void PathsRunPythonModulesWithoutWrapper()
    {
        var root = TempRoot();
        FakePython(root, V1);
        var m = Manager(root, new FakeFetcher(), PyRunner());
        Assert.Equal(Path.Combine(root, "tools", "python", V1, "python.exe"), m.Paths.YtDlp.Executable);
        // -I, PYTHONUTF8/PYTHONIOENCODING'i yok sayar; Türkçe yollar için UTF-8 komut satırından verilir.
        Assert.Equal(["-I", "-X", "utf8", "-m", "yt_dlp"], m.Paths.YtDlp.PrefixArguments);
        Assert.Equal(["-I", "-X", "utf8", "-m", "gallery_dl"], m.Paths.GalleryDl.PrefixArguments);
        Assert.Equal(m.Paths.YtDlp.Executable, m.Paths.GalleryDl.Executable);
        Assert.False(Directory.Exists(Path.Combine(root, "tools", "bin")));
    }

    [Fact]
    public async Task PythonUpdateWithFailingPipKeepsOldPythonAndGalleryDl()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishPython(f, V1);
        var m = Manager(root, f, PyRunner(failPipIn: "3.12.2"));
        Assert.Contains(ToolKind.Python, await m.UpdateAllAsync(default));
        PublishPython(f, V2);
        Assert.DoesNotContain(ToolKind.Python, await m.UpdateAllAsync(default));
        Assert.Equal(V1, Current(root, "python"));
        Assert.Equal([V1], Dirs(root, "python"));
        Assert.True(StatusOf(m, ToolKind.GalleryDl).IsReady);
    }

    [Fact]
    public async Task PythonUpdateInstallsPipToolsIntoNewPython()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishPython(f, V1);
        var r = PyRunner();
        var m = Manager(root, f, r);
        await m.UpdateAllAsync(default);
        PublishPython(f, V2);
        Assert.Contains(ToolKind.Python, await m.UpdateAllAsync(default));
        Assert.Equal(V2, Current(root, "python"));
        // Windows'ta Python yolu sürüm klasörünü içerir; sonraki pip yükseltmeleri de V2'de çalışır.
        var pip = r.Calls.First(c => c.Exe.Contains(V2) && c.Args.Contains("gallery-dl==1.0.0"));
        Assert.Contains("-I", pip.Args);
        Assert.Contains(r.Calls, c => c.Exe.Contains(V2) && c.Args.Contains("yt-dlp[default,curl-cffi]==ok"));
        Assert.True(StatusOf(m, ToolKind.YtDlp).IsReady);
        var g = StatusOf(m, ToolKind.GalleryDl);
        Assert.True(g.IsReady);
        Assert.Equal("1.0.0", g.InstalledVersion);
        Assert.EndsWith(Path.Combine(V2, "python.exe"), m.Paths.GalleryDl.Executable);
    }

    [Fact]
    public async Task GalleryDlNotReadyWhenPythonChangedUnderneath()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishPython(f, V1);
        var m = Manager(root, f, PyRunner());
        await m.UpdateAllAsync(default);
        File.WriteAllText(Path.Combine(root, "tools", "python", "current"), "other");
        Assert.False(StatusOf(m, ToolKind.GalleryDl).IsReady);
    }

    [Fact]
    public async Task UnsafeReleaseMapsToNeedsToolUpdate()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishPython(f, V1);
        f.Set(FfmpegApi, """
        [{"tag_name":"autobuild-1","assets":[
          {"name":"ffmpeg-n9.0-win64-gpl-9.0.zip","browser_download_url":"http://evil.example.com/ffmpeg.zip"},
          {"name":"checksums.sha256","browser_download_url":"https://dl.test/checksums.sha256"}]}]
        """);
        Assert.Equal(ErrorKind.NeedsToolUpdate, await KindOf(() => Manager(root, f, PyRunner()).InstallMissingAsync((_, _) => { }, default)));
    }

    [Fact]
    public async Task RollingBackToKeptPreviousVersionSurvives()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f, DenoRunner());
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        var marker = Path.Combine(root, "tools", "deno", "v1", "marker");
        File.WriteAllText(marker, "m");
        PublishDeno(f, "v1");
        Assert.Contains(ToolKind.Deno, await m.UpdateAllAsync(default));
        Assert.Equal("v1", Current(root, "deno"));
        Assert.True(File.Exists(marker));
        Assert.Equal(["v1", "v2"], Dirs(root, "deno"));
    }

    [Fact]
    public async Task GalleryDlFailedUpgradeLeavesStateUntouched()
    {
        var root = TempRoot();
        FakePython(root, V1);
        var state = Path.Combine(root, "tools", "galleryDL", "state");
        Directory.CreateDirectory(Path.GetDirectoryName(state)!);
        File.WriteAllText(state, $"{V1}\n1.0.0\n");
        var n = 0;
        var r = new HybridRunner((_, a) => a.Contains("gallery_dl")
            ? (Interlocked.Increment(ref n) == 1 ? HybridRunner.Ok("1.0.0\n") : HybridRunner.Fail("broken"))
            : HybridRunner.Ok());
        var m = Manager(root, new FakeFetcher(), r);
        Assert.DoesNotContain(ToolKind.GalleryDl, await m.UpdateAllAsync(default));
        Assert.Contains(r.Calls, c => c.Args.Contains("gallery-dl==1.0.0"));
        Assert.Equal($"{V1}\n1.0.0\n", File.ReadAllText(state));
    }
}
