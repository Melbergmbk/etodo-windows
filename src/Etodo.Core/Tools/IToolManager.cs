namespace Etodo.Core.Tools;

/// Arayüzün araç yöneticisinden kullandıkları; testlerde sahtesi verilir.
public interface IToolManager
{
    ToolPaths Paths { get; }
    ActivityLog Log { get; }
    IReadOnlyList<ToolStatus> Status();
    DateTimeOffset? LastCheck();
    void RemoveLeftovers();
    Task InstallMissingAsync(Action<ToolKind, double> progress, CancellationToken ct);
    Task<IReadOnlyList<ToolKind>> UpdateAllAsync(CancellationToken ct);
    Task RollbackAsync(ToolKind kind, CancellationToken ct);
    Task BeginDownloadAsync();
    void EndDownload();
}
