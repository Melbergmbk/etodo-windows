using Etodo.Presentation.Updates;

namespace Etodo.Presentation.Tests.Fakes;

public sealed class FakeAppUpdater : IAppUpdater
{
    public Func<CancellationToken, Task<AppUpdate?>> Check { get; set; } = _ => Task.FromResult<AppUpdate?>(null);
    public Func<AppUpdate, IProgress<double>, CancellationToken, Task> Download { get; set; } = (_, _, _) => Task.CompletedTask;
    public Func<AppUpdate, bool, Task> Install { get; set; } = (_, _) => Task.CompletedTask;
    public int Checks;
    public int Downloads;
    public List<(string Version, bool Relaunch)> Installs { get; } = [];

    public Task<AppUpdate?> CheckAsync(CancellationToken ct) { Interlocked.Increment(ref Checks); return Check(ct); }

    public Task DownloadAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct)
    {
        Interlocked.Increment(ref Downloads);
        return Download(update, progress, ct);
    }

    public Task InstallAsync(AppUpdate update, bool relaunch)
    {
        Installs.Add((update.Version, relaunch));
        return Install(update, relaunch);
    }
}
