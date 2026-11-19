namespace Etodo.Core.Processes;

public sealed record ProcessResult(int ExitCode, string Stdout, string Stderr);

public interface IProcessRunner
{
    /// `onLine` stdout satırlarını geldikçe alır; stderr sonuçta toplanır.
    /// İptalde süreç alt süreçleriyle birlikte öldürülür ve `OperationCanceledException` fırlatılır.
    Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct);
}
