using System.Diagnostics;
using System.Text;

namespace Etodo.Core.Processes;

/// Araçlar kabuksuz, pencere açmadan çalışır; Python araçları UTF-8 kipinde (yoksa Windows "ş, ğ, ı"yı bozar).
public sealed class SystemProcessRunner(ProcessRegistry? registry = null) : IProcessRunner
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false);
    private readonly ProcessRegistry _registry = registry ?? ProcessRegistry.Shared;

    public async Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var psi = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        foreach (var a in arguments) psi.ArgumentList.Add(a);
        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var (k, v) in environment) psi.Environment[k] = v;

        using var process = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            stdout.Append(e.Data).Append('\n');
            onLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.Append(e.Data).Append('\n'); };

        process.Start();
        _registry.Add(process);
        try
        {
            process.StandardInput.Close();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            ProcessRegistry.KillTree(process);
            throw;
        }
        finally
        {
            _registry.Remove(process);
        }
        return new ProcessResult(process.ExitCode, stdout.ToString(), stderr.ToString());
    }
}

/// Uygulama kapanırken süren araçların hepsi (alt süreçleriyle) beklemeden kapatılır.
public sealed class ProcessRegistry
{
    public static ProcessRegistry Shared { get; } = new();
    private readonly HashSet<Process> _running = [];

    internal void Add(Process p) { lock (_running) _running.Add(p); }
    internal void Remove(Process p) { lock (_running) _running.Remove(p); }

    public void TerminateAll()
    {
        Process[] all;
        lock (_running) all = [.. _running];
        foreach (var p in all) KillTree(p);
    }

    internal static void KillTree(Process p)
    {
        try
        {
            p.Kill(entireProcessTree: true);
            p.WaitForExit(2000);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
}
