using Etodo.Core;
using Etodo.Core.Tools;

namespace Etodo.Presentation.Tests.Fakes;

public sealed class FakeToolManager : IToolManager
{
    private readonly object _lock = new();
    public List<ToolStatus> Statuses { get; set; } =
        [.. Enum.GetValues<ToolKind>().Select(k => new ToolStatus(k, "1.0", true, k.Source(), true, false))];
    public Func<Action<ToolKind, double>, CancellationToken, Task> Install { get; set; } = (_, _) => Task.CompletedTask;
    public Func<CancellationToken, Task<IReadOnlyList<ToolKind>>> Update { get; set; } = _ => Task.FromResult<IReadOnlyList<ToolKind>>([]);
    public Func<ToolKind, CancellationToken, Task> Rollback { get; set; } = (_, _) => Task.CompletedTask;
    public DateTimeOffset? LastCheckValue { get; set; } = DateTimeOffset.Now;
    public int UpdateCalls, BeginCalls, EndCalls, LeftoverCalls;

    public ToolPaths Paths { get; } = new(new ToolCommand("python.exe", ["-m", "yt_dlp"]), new ToolCommand("python.exe", ["-m", "gallery_dl"]), "ffmpeg", "deno.exe");
    public ActivityLog Log { get; } = new(Path.Combine(Path.GetTempPath(), $"etodo-log-{Guid.NewGuid():N}.json"));

    public IReadOnlyList<ToolStatus> Status() { lock (_lock) return [.. Statuses]; }
    public DateTimeOffset? LastCheck() => LastCheckValue;
    public void RemoveLeftovers() => Interlocked.Increment(ref LeftoverCalls);
    public Task InstallMissingAsync(Action<ToolKind, double> progress, CancellationToken ct) => Install(progress, ct);
    public Task<IReadOnlyList<ToolKind>> UpdateAllAsync(CancellationToken ct) { Interlocked.Increment(ref UpdateCalls); return Update(ct); }
    public Task RollbackAsync(ToolKind kind, CancellationToken ct) => Rollback(kind, ct);
    public Task BeginDownloadAsync() { Interlocked.Increment(ref BeginCalls); return Task.CompletedTask; }
    public void EndDownload() => Interlocked.Increment(ref EndCalls);

    public void SetMissing(params ToolKind[] kinds)
    {
        lock (_lock) Statuses = [.. Statuses.Select(s => kinds.Contains(s.Kind) ? s with { IsReady = false, InstalledVersion = null } : s)];
    }
}
