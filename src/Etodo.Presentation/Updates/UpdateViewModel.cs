using CommunityToolkit.Mvvm.ComponentModel;
using Etodo.Core;

namespace Etodo.Presentation.Updates;

/// "Yeni sürüm" rozeti, "Güncellemeleri Kontrol Et…" ve güncelleme penceresinin durumu.
public sealed class UpdateViewModel : ObservableObject
{
    public const string UpToDateText = "Etodo güncel.";
    public const string FailedText = "Güncellemeler denetlenemedi; internet bağlantını kontrol et.";
    public const string BusyText = "İndirme bitince güncellenebilir.";
    public const string InstallFailedText = "Güncelleme indirilemedi; daha sonra yeniden dene.";

    private readonly MainViewModel _main;
    private readonly IAppUpdater _updater;
    private readonly Func<DateTimeOffset> _now;
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    private string? _ready;
    private string? _announced;
    private (string Version, Task Task)? _download;

    public UpdateViewModel(MainViewModel main, IAppUpdater updater, Func<DateTimeOffset>? now = null)
    {
        _main = main;
        _updater = updater;
        _now = now ?? (() => DateTimeOffset.Now);
    }

    public AppUpdate? Available { get; private set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(Badge)); } }
    public bool IsChecking { get; private set => SetProperty(ref field, value); }
    /// Bulunan sürüm indirilmiş ve doğrulanmış; kurulmayı bekliyor.
    public bool IsReady => Available is { } update && update.Version == _ready;
    public double? InstallProgress { get; private set => SetProperty(ref field, value); }
    public string? Message { get; private set => SetProperty(ref field, value); }

    public UpdateBadgeState Badge => UpdateSchedule.Badge(Available is not null, _main.LastAppUpdateCheck, _now());

    /// Elle kontrolde sonuç her zaman söylenir; arka planda yalnız yeni sürüm rozetle görünür.
    public async Task CheckAsync(bool manual)
    {
        if (IsChecking) return;
        IsChecking = true;
        if (manual) Message = null;
        try
        {
            var update = await _updater.CheckAsync(CancellationToken.None);
            OnUi(() =>
            {
                Available = update;
                _main.LastAppUpdateCheck = _now();
                OnPropertyChanged(nameof(Badge));
                if (manual && update is null) Message = UpToDateText;
            });
        }
        // Appcast'e ulaşılamaması (internet yok, 404, imza) başarılı kontrol sayılmaz.
        catch (Exception) { OnUi(() => { if (manual) Message = FailedText; }); }
        finally { OnUi(() => IsChecking = false); }
    }

    public async Task InstallAsync()
    {
        if (Available is not { } update || InstallProgress is not null) return;
        if (_main.IsBusy)
        {
            Message = BusyText;
            return;
        }
        Message = null;
        InstallProgress = 0;
        try
        {
            await DownloadOnceAsync(update, CancellationToken.None);
            // Güncelleme inerken yeni bir indirme başlatılmış olabilir.
            if (_main.IsBusy)
            {
                OnUi(() => { Message = BusyText; InstallProgress = null; });
                return;
            }
            await _updater.InstallAsync(update, relaunch: true);
        }
        catch (Exception)
        {
            _ready = null;
            OnUi(() => { Message = InstallFailedText; InstallProgress = null; });
        }
    }

    /// Yeni sürümü sessizce indirir ve hazır olduğunu bir kez haber verir; kurulum uygulama kapanınca yapılır.
    public async Task AutoUpdateAsync(CancellationToken ct)
    {
        await CheckAsync(manual: false);
        if (Available is not { } update || IsReady) return;
        try { await DownloadOnceAsync(update, ct); }
        // Rozet zaten görünüyor; bir sonraki turda yeniden denenir.
        catch (Exception) { return; }
        if (InstallProgress is not null || _announced == update.Version) return;
        _announced = update.Version;
        _main.Announce("Yeni sürüm hazır; Etodo kapanınca kurulacak",
            "Yeni sürüm hazır", $"Etodo {update.DisplayVersion}, uygulama kapanınca kurulacak.");
    }

    /// Uygulama kapanırken çağrılır; hazır sürüm varsa kurulumu başlatır. Hata kapanmayı engellemez.
    public async Task<bool> InstallOnExitAsync()
    {
        if (!IsReady || InstallProgress is not null) return false;
        try
        {
            await _updater.InstallAsync(Available!, relaunch: false);
            return true;
        }
        catch (Exception) { return false; }
    }

    /// Güncellemeden sonraki ilk açılışta bir kez haber verir.
    public void AnnounceIfUpdated(string version)
    {
        var before = _main.LastRunVersion;
        if (before == version) return;
        _main.LastRunVersion = version;
        if (before is not null) _main.Announce($"Etodo güncellendi: {version}", "Etodo güncellendi", $"Sürüm {version}");
    }

    /// Arka plan ve "Şimdi güncelle" aynı indirmeyi paylaşır.
    private async Task DownloadOnceAsync(AppUpdate update, CancellationToken ct)
    {
        if (_ready == update.Version) return;
        if (_download is not { } running || running.Version != update.Version || running.Task.IsCompleted)
            _download = running = (update.Version, _updater.DownloadAsync(update, new Progress(this), ct));
        await running.Task;
        _ready = update.Version;
    }

    /// Açılışta hemen, sonra her `interval`'da bir sessiz kontrol ve indirme.
    public async Task BackgroundLoopAsync(TimeSpan interval, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await AutoUpdateAsync(ct);
                await Task.Delay(interval, ct);
            }
        }
        catch (OperationCanceledException) { }
    }

    private void OnUi(Action action)
    {
        if (_ui is null || SynchronizationContext.Current == _ui) action();
        else _ui.Post(_ => action(), null);
    }

    /// `Progress<T>` bağlamı yakalar; burada doğrudan aktarılır, sıra korunur. Arka plan indirmesi görünmez.
    private sealed class Progress(UpdateViewModel owner) : IProgress<double>
    {
        public void Report(double value) => owner.OnUi(() =>
        {
            if (owner.InstallProgress is not null) owner.InstallProgress = value;
        });
    }
}
