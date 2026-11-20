using Etodo.Core;
using Etodo.Core.Tools;

namespace Etodo.Presentation;

public sealed partial class MainViewModel
{
    private TaskCompletionSource<bool>? _cookieAnswer;
    private Task? _periodic;

    public ToolsState ToolsState { get; private set => SetProperty(ref field, value); } = ToolsState.Checking;
    public IReadOnlyList<ToolKind> SetupKinds { get; private set => SetProperty(ref field, value); } = [];
    public IReadOnlyDictionary<ToolKind, double> SetupProgress { get; private set => SetProperty(ref field, value); } =
        new Dictionary<ToolKind, double>();
    public bool IsUpdatingTools { get; private set => SetProperty(ref field, value); }

    /// Doluyken çerez açıklaması gösterilir; kullanıcı cevap verince indirme devam eder.
    public Browser? CookieNotice { get; private set => SetProperty(ref field, value); }

    /// Eksik araç varsa kurar (kurulum ekranı), sonra ana pencereye geçer; kurulum olmadıysa arka planda güncelleme denetler.
    public async Task PrepareToolsAsync()
    {
        if (!DisclaimerAccepted || ToolsState is not (ToolsState.Checking or ToolsState.Failed)) return;
        _tools.RemoveLeftovers();
        var missing = _tools.Status().Where(s => !s.IsReady).Select(s => s.Kind).ToList();
        if (missing.Count > 0)
        {
            SetupKinds = missing;
            SetupProgress = new Dictionary<ToolKind, double>();
            Error = null;
            ToolsState = ToolsState.Preparing;
            try
            {
                await Task.Run(() => _tools.InstallMissingAsync((kind, value) => OnUi(() => Advance(kind, value)), _life.Token));
            }
            catch (UserFacingException e)
            {
                ToolsState = ToolsState.Failed;
                Show(e.Error, "");
                return;
            }
        }
        // Ön izleme ve indirme ayrı nesnelerle: biri ötekinin hata çıktısını (LastErrorOutput) silmesin.
        _downloader = _makeDownloader(_tools.Paths, AllowCookiesAsync);
        _fetcher = _makeDownloader(_tools.Paths, AllowCookiesAsync);
        Error = null;
        ToolsState = ToolsState.Ready;
        // Açılışta yalnız 2 günde bir bakılır; bir site bozulursa indirme hatası zaten güncellemeyi tetikler.
        if (missing.Count == 0 && UpdateSchedule.ShouldCheck(_tools.LastCheck(), DateTimeOffset.Now))
            _ = UpdateToolsAsync(announce: true);
        _periodic ??= RunPeriodicAsync();
    }

    private readonly Lock _progressLock = new();

    /// Yalnız artan değer gösterilir (ilerleme geriye gitmez).
    private void Advance(ToolKind kind, double value)
    {
        lock (_progressLock)
        {
            if (value <= SetupProgress.GetValueOrDefault(kind)) return;
            SetupProgress = new Dictionary<ToolKind, double>(SetupProgress) { [kind] = value };
        }
    }

    /// Uygulama günlerce açık kalırsa araçlar yine 2 günde bir güncellenir.
    private async Task RunPeriodicAsync()
    {
        try
        {
            while (true)
            {
                await Task.Delay(PeriodicInterval, _life.Token);
                await UpdateToolsAsync(announce: true);
            }
        }
        catch (OperationCanceledException) { }
    }

    /// Güncellenen araç varsa `true`. Aynı anda ikinci çağrı yok sayılır.
    public async Task<bool> UpdateToolsAsync(bool announce)
    {
        if (IsUpdatingTools) return false;
        IsUpdatingTools = true;
        try
        {
            var updated = await Task.Run(() => _tools.UpdateAllAsync(_life.Token));
            if (announce && updated.Count > 0) ShowToast("İndirme araçları güncellendi");
            return updated.Count > 0;
        }
        catch (OperationCanceledException) { return false; }
        finally { OnUi(() => IsUpdatingTools = false); }
    }

    public Task<bool> AllowCookiesAsync(Browser browser)
    {
        if (_settings.CookieNoticeShown) return Task.FromResult(true);
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        OnUi(() =>
        {
            _cookieAnswer?.TrySetResult(false);
            _cookieAnswer = answer;
            CookieNotice = browser;
        });
        return answer.Task;
    }

    public void AnswerCookieNotice(bool proceed)
    {
        if (proceed) Change(s => s with { CookieNoticeShown = true });
        CookieNotice = null;
        _cookieAnswer?.TrySetResult(proceed);
        _cookieAnswer = null;
    }

    /// Araç takası ile çakışmamak için her çalıştırma `BeginDownload`/`EndDownload` arasında;
    /// araç uyumsuz görünürse önce güncellenir, sonra bir kez daha denenir.
    private async Task<T> UsingToolsAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        try { return await GuardedAsync(operation); }
        catch (UserFacingException e) when (e.Error.Kind == ErrorKind.NeedsToolUpdate && !ct.IsCancellationRequested)
        {
            await _tools.UpdateAllAsync(_life.Token);
            return await GuardedAsync(operation);
        }
    }

    private async Task<T> GuardedAsync<T>(Func<Task<T>> operation)
    {
        await _tools.BeginDownloadAsync();
        try { return await operation(); }
        finally { _tools.EndDownload(); }
    }
}
