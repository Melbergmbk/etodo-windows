using System.Diagnostics;
using Etodo.Core.Processes;

namespace Etodo.Core.Tests;

public class ProcessRunnerTests
{
    private static readonly bool Win = OperatingSystem.IsWindows();
    private static readonly Dictionary<string, string> NoEnv = [];

    /// Windows'ta PowerShell, diğerlerinde /bin/sh.
    private static (string, string[]) Script(string unix, string windows) => Win
        ? ("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " + windows])
        : ("/bin/sh", ["-c", unix]);

    private static Task<ProcessResult> Run((string Exe, string[] Args) s, List<string>? lines = null,
        IReadOnlyDictionary<string, string>? env = null, CancellationToken ct = default, ProcessRegistry? registry = null) =>
        new SystemProcessRunner(registry).RunAsync(s.Exe, s.Args, env ?? NoEnv, l => { lock (lines ?? []) lines?.Add(l); }, ct);

    private static async Task<bool> GoneWithin(int pid, int ms = 3000)
    {
        for (var waited = 0; waited < ms; waited += 100)
        {
            try { using var p = Process.GetProcessById(pid); if (p.HasExited) return true; }
            catch (ArgumentException) { return true; }
            await Task.Delay(100);
        }
        return false;
    }

    private static async Task<int> FirstPid(List<string> lines)
    {
        for (var i = 0; i < 200; i++) // CI'da PowerShell'in ilk açılışı 5 sn'yi geçebiliyor.
        {
            // Windows'ta alt süreç (ping) aynı çıktıya yazar; pid ilk satır olmayabilir.
            lock (lines) foreach (var l in lines) if (int.TryParse(l.Trim(), out var pid)) return pid;
            await Task.Delay(100);
        }
        throw new TimeoutException("pid gelmedi");
    }

    [Fact]
    public async Task CollectsLinesAndStderr()
    {
        var lines = new List<string>();
        var r = await Run(Script("echo a; echo b; echo err >&2; exit 3",
            "Write-Output a; Write-Output b; [Console]::Error.WriteLine('err'); exit 3"), lines);
        Assert.Equal(3, r.ExitCode);
        Assert.Equal(["a", "b"], lines);
        Assert.Equal("a\nb\n", r.Stdout);
        Assert.Contains("err", r.Stderr);
    }

    [Fact]
    public async Task LargeOutputDoesNotDeadlock()
    {
        var r = await Run(Script("yes x | head -c 3000000; yes y | head -c 3000000 >&2",
            "[Console]::Out.Write('x' * 3000000); [Console]::Error.Write('y' * 3000000)"));
        Assert.Equal(0, r.ExitCode);
        Assert.True(r.Stderr.Length >= 3_000_000);
    }

    [Fact]
    public async Task EnvironmentIsPassed()
    {
        var lines = new List<string>();
        await Run(Script("echo $MI_TEST", "Write-Output $env:MI_TEST"), lines, new Dictionary<string, string> { ["MI_TEST"] = "merhaba" });
        Assert.Equal(["merhaba"], lines);
    }

    [Fact]
    public async Task PythonIsToldToUseUtf8()
    {
        var lines = new List<string>();
        await Run(Script("echo $PYTHONUTF8-$PYTHONIOENCODING", "Write-Output \"$env:PYTHONUTF8-$env:PYTHONIOENCODING\""), lines);
        Assert.Equal(["1-utf-8"], lines);
    }

    [Fact]
    public async Task ReadsTurkishCharactersIntact()
    {
        var lines = new List<string>();
        await Run(Script("printf 'Çağrı şık ığ\\n'", "Write-Output 'Çağrı şık ığ'"), lines);
        Assert.Equal(["Çağrı şık ığ"], lines);
    }

    [Fact]
    public async Task ArgumentWithSpacesArrivesAsOne()
    {
        var lines = new List<string>();
        (string, string[]) s = Win
            ? ("powershell.exe", ["-NoProfile", "-NonInteractive", "-File", WriteArgsScript(), "a b c"])
            : ("/bin/sh", ["-c", "printf '%s\\n' \"$#:$1\"", "_", "a b c"]);
        await Run(s, lines);
        Assert.Equal(["1:a b c"], lines);
    }

    private static string WriteArgsScript()
    {
        var file = Path.Combine(Path.GetTempPath(), $"etodo-args-{Guid.NewGuid():N}.ps1");
        File.WriteAllText(file, "Write-Output \"$($args.Count):$($args[0])\"");
        return file;
    }

    [Fact]
    public async Task CancelKillsProcess()
    {
        var lines = new List<string>();
        using var cts = new CancellationTokenSource();
        var task = Run(Script("echo $$; exec /bin/sleep 30", "Write-Output $PID; Start-Sleep 30"), lines, ct: cts.Token);
        var pid = await FirstPid(lines);
        var start = Stopwatch.StartNew();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(start.Elapsed < TimeSpan.FromSeconds(3));
        Assert.True(await GoneWithin(pid));
    }

    [Fact]
    public async Task CancelKillsChildProcesses()
    {
        var lines = new List<string>();
        using var cts = new CancellationTokenSource();
        var task = Run(Script("/bin/sleep 30 & echo $!; wait",
            "$p = Start-Process -PassThru -NoNewWindow ping -ArgumentList '-n','30','127.0.0.1'; Write-Output $p.Id; $p.WaitForExit()"),
            lines, ct: cts.Token);
        var child = await FirstPid(lines);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(await GoneWithin(child));
    }

    [UnixFact]
    public async Task CancelKillsGrandchildThatIgnoresTerm()
    {
        var lines = new List<string>();
        using var cts = new CancellationTokenSource();
        const string inner = "trap '' TERM; /bin/sleep 30 & echo $!; wait";
        var task = Run(("/bin/sh", ["-c", "/bin/sh -c \"$INNER\" & wait"]), lines,
            new Dictionary<string, string> { ["INNER"] = inner }, cts.Token);
        var grandchild = await FirstPid(lines);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(await GoneWithin(grandchild));
    }

    [Fact]
    public async Task TerminateAllKillsRunningTreesSynchronously()
    {
        var lines = new List<string>();
        var registry = new ProcessRegistry();
        var task = Run(Script("/bin/sleep 30 & echo $!; wait",
            "$p = Start-Process -PassThru -NoNewWindow ping -ArgumentList '-n','30','127.0.0.1'; Write-Output $p.Id; $p.WaitForExit()"),
            lines, registry: registry);
        var child = await FirstPid(lines);
        registry.TerminateAll();
        // Uygulama kapanırken beklenemez: dönüşte hepsi ölmüş olmalı.
        Assert.True(await GoneWithin(child, 200));
        try { await task; } catch { }
    }

    [Fact]
    public async Task MissingExecutableThrows() =>
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new SystemProcessRunner().RunAsync(Path.Combine(Path.GetTempPath(), "yok", "tool.exe"), [], NoEnv, _ => { }, default));
}
