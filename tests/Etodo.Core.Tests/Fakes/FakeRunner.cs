using Etodo.Core.Processes;

namespace Etodo.Core.Tests.Fakes;

/// Betikli süreç: eşleşen ilk betiğin satırlarını verir ve sonucunu döner; çağrıları kaydeder.
public sealed class FakeRunner(params FakeRunner.Script[] scripts) : IProcessRunner
{
    public sealed record Script(Func<string, IReadOnlyList<string>, bool> Matches, ProcessResult Result, string[]? Lines = null);

    private readonly List<(string Exe, IReadOnlyList<string> Args)> _calls = [];
    public Exception? Throwing { get; init; }
    public IReadOnlyList<(string Exe, IReadOnlyList<string> Args)> Calls { get { lock (_calls) return [.. _calls]; } }

    public Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
    {
        if (Throwing is not null) throw Throwing;
        lock (_calls) _calls.Add((executable, arguments.ToList()));
        var s = scripts.FirstOrDefault(x => x.Matches(executable, arguments));
        if (s is null) return Task.FromResult(new ProcessResult(1, "", "no script"));
        foreach (var l in s.Lines ?? []) onLine(l);
        return Task.FromResult(s.Result);
    }

    public static ProcessResult Ok(string stdout = "") => new(0, stdout, "");
    public static ProcessResult Fail(string stderr) => new(1, "", stderr);
}

/// İptal edilene kadar bekler (gerçek bir indirmenin sürmesi gibi).
public sealed class BlockingRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        return new ProcessResult(0, "", "");
    }
}
