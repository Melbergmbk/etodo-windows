using Etodo.Presentation.Updates;

namespace Etodo.Presentation.Tests.Fakes;

public sealed class FakeAppUpdater : IAppUpdater
{
    public Func<CancellationToken, Task<AppUpdate?>> Check { get; set; } = _ => Task.FromResult<AppUpdate?>(null);
    public Func<AppUpdate, IProgress<double>, CancellationToken, Task> Install { get; set; } = (_, _, _) => Task.CompletedTask;
    public int Checks;
    public int Installs;

    public Task<AppUpdate?> CheckAsync(CancellationToken ct) { Interlocked.Increment(ref Checks); return Check(ct); }

    public Task InstallAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct)
    {
        Interlocked.Increment(ref Installs);
        return Install(update, progress, ct);
    }
}
