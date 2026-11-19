using Etodo.Core.Processes;

namespace Etodo.Core.Tests.Fakes;

/// Her çağrıyı kaydeder ve işleyiciye sorar.
public sealed class HybridRunner(Func<string, IReadOnlyList<string>, ProcessResult> handler) : IProcessRunner
{
    private readonly List<(string Exe, IReadOnlyList<string> Args)> _calls = [];
    public IReadOnlyList<(string Exe, IReadOnlyList<string> Args)> Calls { get { lock (_calls) return [.. _calls]; } }

    public Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
    {
        lock (_calls) _calls.Add((executable, arguments.ToList()));
        return Task.FromResult(handler(executable, arguments));
    }

    public static ProcessResult Ok(string stdout = "") => new(0, stdout, "");
    public static ProcessResult Fail(string stderr = "") => new(1, "", stderr);
}

/// Kapı açılana kadar `pip --upgrade` bekler.
public sealed class GateRunner : IProcessRunner
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _started;
    public bool Started => _started;
    public void Open() => _gate.TrySetResult();

    public async Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
    {
        if (arguments.Contains("--upgrade"))
        {
            _started = true;
            await _gate.Task;
            return new(0, "", "");
        }
        return new(0, arguments.Contains("gallery_dl") ? "1.0.0\n" : "", "");
    }
}
