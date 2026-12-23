using CommunityToolkit.Mvvm.ComponentModel;
using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Core.Tools;
using Etodo.Presentation.Platform;
using Etodo.Presentation.Settings;

namespace Etodo.Presentation;

/// Ana pencerenin durumu ve işleri; Mac'teki `AppModel`'in karşılığı.
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISettingsStore _store;
    private readonly IPlatform _platform;
    private readonly IToolManager _tools;
    private readonly Func<ToolPaths, Func<Browser, Task<bool>>, IDownloader> _makeDownloader;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private readonly CancellationTokenSource _life = new();
    private AppSettings _settings;
    private IDownloader? _downloader;
    private IDownloader? _fetcher;

    public MainViewModel(ISettingsStore store, IPlatform platform, IToolManager tools,
        Func<ToolPaths, Func<Browser, Task<bool>>, IDownloader> makeDownloader)
    {
        _store = store;
        _platform = platform;
        _tools = tools;
        _makeDownloader = makeDownloader;
        _settings = store.Load();
        Destination = FolderLayout.ParentFolder(_settings.Destination, platform.DownloadsFolder);
        InitDestination();
        InitFormat();
        InitQueue();
    }

    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.Now;
    public TimeSpan FetchDelay { get; init; } = TimeSpan.FromMilliseconds(400);
    public TimeSpan ToastDuration { get; init; } = TimeSpan.FromSeconds(4);
    public TimeSpan PeriodicInterval { get; init; } = UpdateSchedule.Interval;

    public bool DisclaimerAccepted => _settings.DisclaimerAccepted;

    public Browser Browser
    {
        get => _settings.Browser;
        set
        {
            if (value == _settings.Browser) return;
            Change(s => s with { Browser = value });
            OnPropertyChanged();
        }
    }

    public string Destination { get; private set => SetProperty(ref field, value); }

    /// Ayarlar tek yerden yazılır; güncelleme modeli son kontrolü buraya bırakır.
    public DateTimeOffset? LastAppUpdateCheck
    {
        get => _settings.LastAppUpdateCheck;
        set => Change(s => s with { LastAppUpdateCheck = value });
    }

    public string? LastRunVersion
    {
        get => _settings.LastRunVersion;
        set => Change(s => s with { LastRunVersion = value });
    }

    public ShownError? Error { get; private set => SetProperty(ref field, value); }

    public string? Toast { get; private set => SetProperty(ref field, value); }

    public void AcceptDisclaimer()
    {
        Change(s => s with { DisclaimerAccepted = true });
        OnPropertyChanged(nameof(DisclaimerAccepted));
    }

    public void DismissError() => Error = null;

    /// Uygulama kapanırken arka plan işlerini durdurur.
    public void Shutdown() => _life.Cancel();

    private void Change(Func<AppSettings, AppSettings> update)
    {
        _settings = update(_settings);
        _store.Save(_settings);
    }

    private void Show(UserFacingError error, string details)
    {
        if (error.Kind == ErrorKind.Cancelled) return;
        Error = new ShownError(error, details);
    }

    private int _toastVersion;

    /// Pencere öndeyse içinde kısa bir not, değilse Windows bildirimi.
    public void Announce(string toast, string title, string text)
    {
        if (_platform.IsAppActive) ShowToast(toast);
        else _platform.Notify(title, text);
    }

    private void ShowToast(string text)
    {
        var version = Interlocked.Increment(ref _toastVersion);
        OnUi(() => Toast = text);
        _ = Task.Delay(ToastDuration, _life.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled && version == _toastVersion) OnUi(() => Toast = null);
        }, TaskScheduler.Default);
    }

    /// Araçlardan ve arka plan işlerinden gelen değişiklikler pencerenin iş parçacığında uygulanır.
    private void OnUi(Action action)
    {
        if (_ui is null || SynchronizationContext.Current == _ui) action();
        else _ui.Post(_ => action(), null);
    }

    private DownloadRequest MakeRequest(Uri url, Site site, MediaFormat format) =>
        new(url, site, format, Destination, Browser);
}
