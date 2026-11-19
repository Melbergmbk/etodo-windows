using Etodo.Core.Processes;
using Etodo.Core.Tests.Fakes;
using Etodo.Core.Tools;
using static Etodo.Core.Tests.Fakes.ReleaseFixtures;

namespace Etodo.Core.Tests.Tools;

public class ToolStatusRollbackLogTests : ManagerTestBase
{
    private static ToolManager Manager(string root, FakeFetcher f) => new(root, f, DenoRunner());

    [Fact]
    public async Task StatusReportsSourceAndVerified()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var m = Manager(root, f);
        await m.UpdateAllAsync(default);
        var deno = StatusOf(m, ToolKind.Deno);
        Assert.True(deno.Verified);
        Assert.Equal("github.com/denoland", deno.Source);
        var yt = StatusOf(m, ToolKind.YtDlp);
        Assert.False(yt.Verified);
        Assert.Equal("PyPI (pip)", yt.Source);
        Assert.Equal("github.com/BtbN", StatusOf(m, ToolKind.Ffmpeg).Source);
        Assert.Equal("github.com/astral-sh", StatusOf(m, ToolKind.Python).Source);
        Assert.Equal("PyPI (pip)", StatusOf(m, ToolKind.GalleryDl).Source);
    }

    [Fact]
    public void InstallWithoutVerificationRecordIsNotVerified()
    {
        var root = TempRoot();
        var dir = Path.Combine(root, "tools", "deno", "old");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "deno.exe"), "x");
        File.WriteAllText(Path.Combine(root, "tools", "deno", "current"), "old");
        var st = StatusOf(Manager(root, new FakeFetcher()), ToolKind.Deno);
        Assert.True(st.IsReady);
        Assert.False(st.Verified);
    }

    [Fact]
    public async Task RollbackReturnsToPreviousVersion()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        Assert.Equal("v2", Current(root, "deno"));
        await m.RollbackAsync(ToolKind.Deno, default);
        Assert.Equal("v1", Current(root, "deno"));
        var st = StatusOf(m, ToolKind.Deno);
        Assert.Equal("v1", st.InstalledVersion);
        Assert.True(st.Verified);
        // Yeni sürüm de saklanır: tekrar ileri dönülebilir.
        await m.RollbackAsync(ToolKind.Deno, default);
        Assert.Equal("v2", Current(root, "deno"));
    }

    [Fact]
    public async Task RollbackWithoutPreviousVersionFails()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        var e = await Assert.ThrowsAsync<UserFacingException>(() => m.RollbackAsync(ToolKind.Deno, default));
        Assert.Equal(ErrorKind.NoPreviousVersion, e.Error.Kind);
        Assert.NotEmpty(e.Error.Message);
        Assert.Equal("v1", Current(root, "deno"));
    }

    [Fact]
    public async Task RollbackWaitsForActiveDownload()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        await m.BeginDownloadAsync();
        var task = Task.Run(() => m.RollbackAsync(ToolKind.Deno, default));
        await Task.Delay(200);
        Assert.Equal("v2", Current(root, "deno"));
        m.EndDownload();
        await task;
        Assert.Equal("v1", Current(root, "deno"));
    }

    [Fact]
    public async Task ManagerLogsInstallUpdateAndRollback()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        await m.RollbackAsync(ToolKind.Deno, default);
        var messages = m.Log.Entries().Select(e => e.Message).ToList();
        Assert.Contains("deno v1 kuruldu (doğrulandı)", messages);
        Assert.Contains("deno v1 → v2 (doğrulandı, eski sürüm saklandı)", messages);
        Assert.Contains("deno önceki sürüme döndü: v2 → v1", messages);
        Assert.True(File.Exists(Path.Combine(root, "activity.json")));
    }

    [Fact]
    public async Task ManagerLogsUpToDateCheck()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        await m.UpdateAllAsync(default);
        Assert.StartsWith("Güncelleme kontrolü", m.Log.Entries()[^1].Message);
    }

    [Fact]
    public async Task LastCheckRecordedOnlyWhenOnline()
    {
        var root = TempRoot();
        var f = new FakeFetcher { Failure = new HttpRequestException("No such host is known.") };
        var m = Manager(root, f);
        await m.UpdateAllAsync(default);
        Assert.Null(m.LastCheck());
        f.Failure = null;
        PublishDeno(f, "v1");
        await m.UpdateAllAsync(default);
        var last = m.LastCheck();
        Assert.NotNull(last);
        Assert.True((DateTimeOffset.Now - last.Value).Duration() < TimeSpan.FromSeconds(60));
        Assert.NotNull(Manager(root, f).LastCheck());
    }

    /// pip'le kurulan gallery-dl sürümünü hatırlar; `Latest` PyPI'daki en yeni sürüm. Diğer pip araçları kurulamaz.
    private sealed class PipRunner(string version) : IProcessRunner
    {
        private string _version = version;
        private readonly object _lock = new();
        public string Latest { get; set; } = "2.0.0";
        public bool Offline { get; set; }

        public Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
            IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
        {
            lock (_lock)
            {
                if (arguments.Contains("pip"))
                {
                    if (!arguments.Any(a => a.StartsWith("gallery-dl"))) return Task.FromResult(new ProcessResult(1, "", ""));
                    if (Offline)
                        return Task.FromResult(new ProcessResult(1, "", """
                        WARNING: Retrying (Retry(total=4)) after connection broken by 'NewConnectionError('<pip._vendor.urllib3.connection.HTTPSConnection object>: Failed to establish a new connection: [Errno 11001] getaddrinfo failed')': /simple/gallery-dl/
                        ERROR: Could not find a version that satisfies the requirement gallery-dl==1.0.0 (from versions: none)
                        """));
                    if (arguments.FirstOrDefault(a => a.StartsWith("gallery-dl==")) is { } spec) _version = spec["gallery-dl==".Length..];
                    else if (arguments.Contains("--upgrade"))
                    {
                        var excluded = arguments.FirstOrDefault(a => a.StartsWith("gallery-dl!="))?["gallery-dl!=".Length..];
                        if (excluded != Latest) _version = Latest;
                    }
                    return Task.FromResult(new ProcessResult(0, "", ""));
                }
                return Task.FromResult(new ProcessResult(0, arguments.Contains("gallery_dl") ? _version + "\n" : "", ""));
            }
        }
    }

    [Fact]
    public async Task GalleryDlRollbackReinstallsPreviousVersion()
    {
        var root = TempRoot();
        FakePython(root);
        var m = new ToolManager(root, new FakeFetcher(), new PipRunner("1.0.0"));
        await m.UpdateAllAsync(default);
        var g = StatusOf(m, ToolKind.GalleryDl);
        Assert.Equal("2.0.0", g.InstalledVersion);
        Assert.True(g.Verified);
        await m.RollbackAsync(ToolKind.GalleryDl, default);
        g = StatusOf(m, ToolKind.GalleryDl);
        Assert.Equal("1.0.0", g.InstalledVersion);
        Assert.True(g.IsReady);
        Assert.Contains("gallery-dl önceki sürüme döndü: 2.0.0 → 1.0.0", m.Log.Entries().Select(e => e.Message));
    }

    [Fact]
    public async Task GalleryDlRollbackWithoutPreviousFails()
    {
        var root = TempRoot();
        FakePython(root);
        var m = new ToolManager(root, new FakeFetcher(), new PipRunner("2.0.0"));
        await m.UpdateAllAsync(default);
        Assert.Equal(ErrorKind.NoPreviousVersion, await KindOf(() => m.RollbackAsync(ToolKind.GalleryDl, default)));
    }

    [Fact]
    public async Task RollbackIsNotUndoneByNextUpdate()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        await m.RollbackAsync(ToolKind.Deno, default);
        Assert.DoesNotContain(ToolKind.Deno, await m.UpdateAllAsync(default));
        Assert.Equal("v1", Current(root, "deno"));
        Assert.DoesNotContain(ToolKind.Deno, await Manager(root, f).UpdateAllAsync(default));
        Assert.Equal("v1", Current(root, "deno"));
    }

    [Fact]
    public async Task NewerVersionAfterRollbackIsInstalled()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        await m.RollbackAsync(ToolKind.Deno, default);
        PublishDeno(f, "v3");
        Assert.Contains(ToolKind.Deno, await m.UpdateAllAsync(default));
        Assert.Equal("v3", Current(root, "deno"));
        PublishDeno(f, "v2");
        Assert.Contains(ToolKind.Deno, await m.UpdateAllAsync(default));
        Assert.Equal("v2", Current(root, "deno"));
    }

    [Fact]
    public async Task GalleryDlRollbackIsNotUndoneByNextUpdate()
    {
        var root = TempRoot();
        FakePython(root);
        var r = new PipRunner("1.0.0");
        var m = new ToolManager(root, new FakeFetcher(), r);
        await m.UpdateAllAsync(default);
        await m.RollbackAsync(ToolKind.GalleryDl, default);
        Assert.DoesNotContain(ToolKind.GalleryDl, await m.UpdateAllAsync(default));
        Assert.Equal("1.0.0", StatusOf(m, ToolKind.GalleryDl).InstalledVersion);
        r.Latest = "3.0.0";
        Assert.Contains(ToolKind.GalleryDl, await m.UpdateAllAsync(default));
        Assert.Equal("3.0.0", StatusOf(m, ToolKind.GalleryDl).InstalledVersion);
    }

    [Fact]
    public async Task GalleryDlRollbackOfflineIsNoInternet()
    {
        var root = TempRoot();
        FakePython(root);
        var r = new PipRunner("1.0.0");
        var m = new ToolManager(root, new FakeFetcher(), r);
        await m.UpdateAllAsync(default);
        r.Offline = true;
        Assert.Equal(ErrorKind.NoInternet, await KindOf(() => m.RollbackAsync(ToolKind.GalleryDl, default)));
        Assert.Equal("2.0.0", StatusOf(m, ToolKind.GalleryDl).InstalledVersion);
    }

    [Fact]
    public void PipNetworkErrorsAreRecognized()
    {
        Assert.True(ToolManager.PipLooksOffline("ERROR: ... Failed to establish a new connection: [Errno 8] nodename nor servname provided"));
        Assert.True(ToolManager.PipLooksOffline("Temporary failure in name resolution"));
        Assert.True(ToolManager.PipLooksOffline("ReadTimeoutError: HTTPSConnectionPool(host='pypi.org', port=443): Read timed out."));
        Assert.False(ToolManager.PipLooksOffline("ERROR: No matching distribution found for gallery-dl==9.9.9"));
    }

    [Theory]
    [InlineData("pip._vendor.urllib3: [WinError 10060] A connection attempt failed because the connected party did not properly respond")]
    [InlineData("[Errno 11001] getaddrinfo failed")]
    [InlineData("[WinError 10061] No connection could be made because the target machine actively refused it")]
    public void WindowsPipNetworkErrorIsOffline(string stderr) => Assert.True(ToolManager.PipLooksOffline(stderr));

    [Fact]
    public async Task StatusReportsWhetherPreviousVersionIsKept()
    {
        var root = TempRoot(); var f = new FakeFetcher();
        var m = Manager(root, f);
        PublishDeno(f, "v1"); await m.UpdateAllAsync(default);
        Assert.False(StatusOf(m, ToolKind.Deno).HasPrevious);
        PublishDeno(f, "v2"); await m.UpdateAllAsync(default);
        Assert.True(StatusOf(m, ToolKind.Deno).HasPrevious);
    }

    [Fact]
    public async Task GalleryDlHasPreviousAfterUpgrade()
    {
        var root = TempRoot();
        FakePython(root);
        var m = new ToolManager(root, new FakeFetcher(), new PipRunner("2.0.0"));
        await m.UpdateAllAsync(default);
        Assert.False(StatusOf(m, ToolKind.GalleryDl).HasPrevious);
        var m2 = new ToolManager(root, new FakeFetcher(), new PipRunner("1.0.0"));
        await m2.UpdateAllAsync(default);
        Assert.True(StatusOf(m2, ToolKind.GalleryDl).HasPrevious);
    }

    [Fact]
    public void QuietCheckWritesNoLogLine()
    {
        Assert.Null(ToolManager.CheckSummary([], [], false));
        Assert.Equal("Güncelleme kontrolü — 1 araç güncellendi", ToolManager.CheckSummary([ToolKind.YtDlp], [], false));
        Assert.Equal("Güncelleme kontrolü — deno güncellenemedi, eski sürüm kullanılıyor", ToolManager.CheckSummary([], [ToolKind.Deno], false));
        Assert.Equal("Güncelleme kontrolü yapılamadı (internet yok)", ToolManager.CheckSummary([], [ToolKind.Deno], true));
    }
}
