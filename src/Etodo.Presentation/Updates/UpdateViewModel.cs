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

    public UpdateViewModel(MainViewModel main, IAppUpdater updater, Func<DateTimeOffset>? now = null)
    {
        _main = main;
        _updater = updater;
        _now = now ?? (() => DateTimeOffset.Now);
    }

    public AppUpdate? Available { get; private set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(Badge)); } }
    public bool IsChecking { get; private set => SetProperty(ref field, value); }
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
            await _updater.InstallAsync(update, new Progress(this), CancellationToken.None);
        }
        catch (Exception)
        {
            OnUi(() => { Message = InstallFailedText; InstallProgress = null; });
        }
    }

    /// Açılışta hemen, sonra her `interval`'da bir sessiz kontrol.
    public async Task BackgroundLoopAsync(TimeSpan interval, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await CheckAsync(manual: false);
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

    /// `Progress<T>` bağlamı yakalar; burada doğrudan aktarılır, sıra korunur.
    private sealed class Progress(UpdateViewModel owner) : IProgress<double>
    {
        public void Report(double value) => owner.OnUi(() => owner.InstallProgress = value);
    }
}
