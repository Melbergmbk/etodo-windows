using Etodo.Core.Processes;

namespace Etodo.Core.Tests.Fakes;

/// pip'le kurulan paketlerin sürümünü hatırlar; `Latest` PyPI'daki en yeni sürüm. Diğer her şey başarılı.
public sealed class MultiPipRunner : IProcessRunner
{
    private readonly Dictionary<string, string> _versions = [];
    private readonly Dictionary<string, string> _latest = new() { ["yt-dlp"] = "2026.11.01", ["gallery-dl"] = "1.0.0" };
    private readonly List<(string Exe, IReadOnlyList<string> Args)> _calls = [];
    private static readonly Dictionary<string, string> Modules = new() { ["yt_dlp"] = "yt-dlp", ["gallery_dl"] = "gallery-dl" };
    private bool _offline;

    public IReadOnlyList<(string Exe, IReadOnlyList<string> Args)> Calls { get { lock (_calls) return [.. _calls]; } }
    public void SetLatest(string pkg, string v) { lock (_calls) _latest[pkg] = v; }
    public bool Offline { set { lock (_calls) _offline = value; } }

    public Task<ProcessResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, Action<string> onLine, CancellationToken ct)
    {
        lock (_calls)
        {
            _calls.Add((executable, arguments.ToList()));
            if (arguments.Contains("pip"))
            {
                if (_offline)
                    return Task.FromResult(new ProcessResult(1, "",
                        "WARNING: Retrying after connection broken by 'NewConnectionError(...: Failed to establish a new connection: [WinError 10060] A connection attempt failed')'"));
                var spec = arguments[^1];
                var pkg = new string(spec.TakeWhile(c => c is not ('[' or '=' or '!')).ToArray());
                var eq = spec.IndexOf("==", StringComparison.Ordinal);
                if (eq >= 0) _versions[pkg] = spec[(eq + 2)..];
                else
                {
                    var ne = spec.IndexOf("!=", StringComparison.Ordinal);
                    var excluded = ne >= 0 ? spec[(ne + 2)..] : null;
                    if (_latest.TryGetValue(pkg, out var latest) && latest != excluded) _versions[pkg] = latest;
                }
                return Task.FromResult(new ProcessResult(0, "", ""));
            }
            var m = arguments.ToList().IndexOf("-m");
            if (m >= 0 && m + 1 < arguments.Count && Modules.TryGetValue(arguments[m + 1], out var p))
                return Task.FromResult(_versions.TryGetValue(p, out var v) ? new ProcessResult(0, v + "\n", "") : new ProcessResult(1, "", "No module"));
            return Task.FromResult(new ProcessResult(0, "ok\n", ""));
        }
    }
}
