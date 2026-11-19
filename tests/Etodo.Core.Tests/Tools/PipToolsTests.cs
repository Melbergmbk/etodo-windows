using Etodo.Core.Tests.Fakes;
using Etodo.Core.Tools;

namespace Etodo.Core.Tests.Tools;

public class PipToolsTests : ManagerTestBase
{
    [Fact]
    public async Task YtDlpIsInstalledThroughPipWithExtras()
    {
        var root = TempRoot(); var r = new MultiPipRunner();
        FakePython(root);
        var m = new ToolManager(root, new FakeFetcher(), r);
        Assert.Contains(ToolKind.YtDlp, await m.UpdateAllAsync(default));
        var st = StatusOf(m, ToolKind.YtDlp);
        Assert.Equal("2026.11.01", st.InstalledVersion);
        Assert.True(st.IsReady);
        Assert.Equal("PyPI (pip)", st.Source);
        Assert.Contains(r.Calls, c => c.Args.Contains("pip") && c.Args.Contains("--upgrade") && c.Args.Contains("yt-dlp[default,curl-cffi]"));
        var pip = r.Calls.First(c => c.Args.Contains("pip"));
        Assert.Equal(["-I", "-m", "pip", "install", "--no-user", "--timeout", "10", "--retries", "1"], pip.Args.Take(9));
        Assert.EndsWith("python.exe", pip.Exe);
        Assert.Contains("yt-dlp 2026.11.01 kuruldu (sağlık kontrolü geçti)", m.Log.Entries().Select(e => e.Message));
        Assert.Equal($"3.12.1\n2026.11.01\n", File.ReadAllText(Path.Combine(root, "tools", "ytdlp", "state")));
    }

    [Fact]
    public async Task SameVersionIsNotReportedAsUpdate()
    {
        var root = TempRoot();
        FakePython(root);
        var m = new ToolManager(root, new FakeFetcher(), new MultiPipRunner());
        await m.UpdateAllAsync(default);
        Assert.DoesNotContain(ToolKind.YtDlp, await m.UpdateAllAsync(default));
    }

    [Fact]
    public async Task YtDlpRollbackAndSkip()
    {
        var root = TempRoot(); var r = new MultiPipRunner();
        FakePython(root);
        var m = new ToolManager(root, new FakeFetcher(), r);
        await m.UpdateAllAsync(default);
        r.SetLatest("yt-dlp", "2026.11.15");
        Assert.Contains(ToolKind.YtDlp, await m.UpdateAllAsync(default));
        Assert.True(StatusOf(m, ToolKind.YtDlp).HasPrevious);
        await m.RollbackAsync(ToolKind.YtDlp, default);
        Assert.Equal("2026.11.01", StatusOf(m, ToolKind.YtDlp).InstalledVersion);
        Assert.Contains(r.Calls, c => c.Args.Contains("yt-dlp[default,curl-cffi]==2026.11.01"));
        Assert.True(File.Exists(Path.Combine(root, "tools", "skipped", "ytdlp")));
        // Geri dönülen sürüm yeniden kurulmaz; daha yenisi çıkınca kurulur.
        Assert.DoesNotContain(ToolKind.YtDlp, await m.UpdateAllAsync(default));
        r.SetLatest("yt-dlp", "2026.12.01");
        Assert.Contains(ToolKind.YtDlp, await m.UpdateAllAsync(default));
        Assert.Equal("2026.12.01", StatusOf(m, ToolKind.YtDlp).InstalledVersion);
    }

    [Fact]
    public async Task PipToolsNotReadyWithoutPython()
    {
        var m = new ToolManager(TempRoot(), new FakeFetcher(), new MultiPipRunner());
        Assert.DoesNotContain(ToolKind.YtDlp, await m.UpdateAllAsync(default));
        Assert.False(StatusOf(m, ToolKind.YtDlp).IsReady);
    }

    [Fact]
    public async Task PipEnvironmentIsIsolated()
    {
        var root = TempRoot();
        FakePython(root);
        IReadOnlyDictionary<string, string>? env = null;
        var r = new EnvRunner(e => env ??= e);
        await new ToolManager(root, new FakeFetcher(), r).UpdateAllAsync(default);
        Assert.NotNull(env);
        Assert.Equal("", env["PYTHONPATH"]);
        Assert.Equal("", env["PYTHONHOME"]);
        Assert.Equal("1", env["PIP_DISABLE_PIP_VERSION_CHECK"]);
    }

    private sealed class EnvRunner(Action<IReadOnlyDictionary<string, string>> seen) : Etodo.Core.Processes.IProcessRunner
    {
        public Task<Etodo.Core.Processes.ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
            IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
        {
            if (arguments.Contains("pip")) seen(environment);
            return Task.FromResult(new Etodo.Core.Processes.ProcessResult(1, "", "x"));
        }
    }
}
