using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Core.Tools;
using Etodo.Presentation.Platform;
using Etodo.Presentation.Settings;
using Etodo.Presentation.Updates;

namespace Etodo.Presentation.Samples;

/// Ekran görüntüleri için sahte servisler: internet ve araç çalıştırmadan her ekranı örnek veriyle kurar.
internal sealed class SampleStore(AppSettings settings, IReadOnlyList<DownloadRecord> history) : ISettingsStore
{
    private AppSettings _settings = settings;
    private IReadOnlyList<DownloadRecord> _history = history;
    public AppSettings Load() => _settings;
    public void Save(AppSettings s) => _settings = s;
    public IReadOnlyList<DownloadRecord> LoadHistory() => _history;
    public void SaveHistory(IReadOnlyList<DownloadRecord> h) => _history = h;
}

internal sealed class SamplePlatform(string root) : IPlatform
{
    public string DownloadsFolder { get; } = Path.Combine(root, "İndirilenler");
    public string? ClipboardText() => null;
    public void Reveal(IReadOnlyList<string> files) { }
    public void OpenFolder(string path) { }
    public string? PickFolder(string initial) => null;
    public void NotifyDone(IReadOnlyList<string> files) { }
    public void Notify(string title, string text) { }
    public bool IsAppActive => true;
    public void CopyText(string text) { }
    public string OsDescription => "Windows 11 (26100)";
    public string CpuName => "Örnek işlemci";
    public string AppVersion => "0.1.0 (1)";
}

internal sealed class SampleTools(string root) : IToolManager
{
    public List<ToolStatus> Statuses { get; set; } =
    [
        new(ToolKind.Python, "3.12.16+20261110", true, ToolKind.Python.Source(), true, false),
        new(ToolKind.YtDlp, "2026.10.26", true, ToolKind.YtDlp.Source(), true, true),
        new(ToolKind.GalleryDl, "1.32.20", true, ToolKind.GalleryDl.Source(), true, false),
        new(ToolKind.Ffmpeg, "9.0.2", true, ToolKind.Ffmpeg.Source(), true, true),
        new(ToolKind.Deno, "v2.9.8", true, ToolKind.Deno.Source(), true, false),
    ];
    public Func<Action<ToolKind, double>, CancellationToken, Task> Install { get; set; } = (_, _) => Task.CompletedTask;
    public DateTimeOffset? Checked { get; set; } = DateTimeOffset.Now.AddHours(-2);

    public ToolPaths Paths { get; } = new(new ToolCommand("python.exe", []), new ToolCommand("python.exe", []), "ffmpeg", "deno.exe");
    public ActivityLog Log { get; } = new(Path.Combine(root, "activity.json"));
    public IReadOnlyList<ToolStatus> Status() => Statuses;
    public DateTimeOffset? LastCheck() => Checked;
    public void RemoveLeftovers() { }
    public Task InstallMissingAsync(Action<ToolKind, double> progress, CancellationToken ct) => Install(progress, ct);
    public Task<IReadOnlyList<ToolKind>> UpdateAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ToolKind>>([]);
    public Task RollbackAsync(ToolKind kind, CancellationToken ct) => Task.CompletedTask;
    public Task BeginDownloadAsync() => Task.CompletedTask;
    public void EndDownload() { }
}

internal sealed class SampleDownloader : IDownloader
{
    public string LastErrorOutput { get; set; } = "";
    public Func<DownloadRequest, CancellationToken, Task<FetchResult>> Fetch { get; set; } =
        (_, _) => Task.FromResult<FetchResult>(new FetchResult.Media(SampleStates.Info()));
    public Func<DownloadRequest, Action<DownloadProgress>, CancellationToken, Task<IReadOnlyList<string>>> Download { get; set; } =
        (_, _, ct) => Never<IReadOnlyList<string>>(ct);

    public Task<FetchResult> FetchInfoAsync(DownloadRequest r, CancellationToken ct) => Fetch(r, ct);
    public Task<IReadOnlyList<string>> DownloadAsync(DownloadRequest r, Action<DownloadProgress> progress, CancellationToken ct) => Download(r, progress, ct);

    public static async Task<T> Never<T>(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    }
}

internal sealed class SampleAppUpdater : IAppUpdater
{
    public Task<AppUpdate?> CheckAsync(CancellationToken ct) =>
        Task.FromResult<AppUpdate?>(new AppUpdate("0.1.0.7", "Instagram galerilerinde fotoğraf sırası düzeltildi.\nİndirme listesi daha hızlı açılıyor."));

    public Task DownloadAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct) => Task.CompletedTask;

    public Task InstallAsync(AppUpdate update, bool relaunch) => Task.CompletedTask;
}
