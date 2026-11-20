using System.Collections.ObjectModel;
using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Core.Tools;

namespace Etodo.Presentation;

public sealed partial class MainViewModel
{
    private CancellationTokenSource? _download;
    private QueueItem? _running;

    public ObservableCollection<QueueItem> Queue { get; } = [];
    public IReadOnlyList<DownloadRecord> History { get; private set => SetProperty(ref field, value); } = [];
    public DownloadPhase Phase { get; private set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(ProgressText)); } } = DownloadPhase.Idle;

    private void InitQueue()
    {
        History = _store.LoadHistory();
        Queue.CollectionChanged += (_, _) => RaiseQueue();
    }

    /// Süren ya da sırada bekleyen indirme var mı (çıkışta uyarı için).
    public bool IsBusy => Queue.Any(q => q.State is QueueState.Queued or QueueState.Running);
    public bool IsDownloading => Queue.Any(q => q.State == QueueState.Running);
    public bool HasFinished => History.Count > 0 || Queue.Any(q => q.State == QueueState.Failed);

    public string DownloadButtonText =>
        IsBusy ? "Sıraya ekle" : Preview == PreviewState.Gallery ? "Fotoğrafları indir" : "İndir";

    /// Süren satırın alt yazısı.
    public string ProgressText => Phase switch
    {
        DownloadPhase.Downloading(var f, var speed, var eta) => string.Join(" · ",
            new[] { $"%{(int)Math.Round(f * 100)}", speed is { } s ? Formatting.Speed(s) : null, eta is { } e && e >= 1 ? Formatting.Eta(e) : null }
                .OfType<string>()),
        DownloadPhase.FinishingPhase => _running?.Request.Format is MediaFormat.Audio ? "MP3'e dönüştürülüyor…" : "Tamamlanıyor…",
        _ => "Başlıyor…",
    };

    private void RaiseQueue()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsDownloading));
        OnPropertyChanged(nameof(HasFinished));
        OnPropertyChanged(nameof(DownloadButtonText));
    }

    private MediaFormat SelectedFormat =>
        Preview == PreviewState.Gallery ? new MediaFormat.Images()
        : FormatKind == FormatKind.Audio ? new MediaFormat.Audio(AudioKbps)
        : new MediaFormat.Video(VideoHeight);

    public static string Detail(MediaFormat format, bool original) => format switch
    {
        MediaFormat.Images => "Fotoğraflar",
        MediaFormat.Audio(var kbps) => $"MP3 · {kbps} kbps",
        MediaFormat.Video(_) when original => "Orijinal kalite",
        MediaFormat.Video({ } h) => h switch { >= 2160 => $"{h}p · 4K", >= 1440 => $"{h}p · 2K", _ => $"{h}p" },
        _ => "En iyi kalite",
    };

    /// Seçili linki sıraya ekler ve formu boşaltır; yenisi hemen yapıştırılabilir.
    public void StartDownload()
    {
        if (!CanDownload || Site is not { } site || SiteDetector.NormalizedUrl(Link) is not { } url) return;
        var request = MakeRequest(url, site, SelectedFormat) with { Subtitles = Subtitles && OffersSubtitles };
        var title = Info is { Title.Length: > 0 } info ? info.Title : url.Host;
        Queue.Add(new QueueItem(title, Detail(request.Format, QualityIsOriginal), url.AbsoluteUri, request));
        Error = null;
        Link = "";
        StartNext();
    }

    public void Cancel(Guid id)
    {
        if (Queue.FirstOrDefault(q => q.Id == id) is not { } item) return;
        if (item.State == QueueState.Running) _download?.Cancel();
        else Queue.Remove(item);
    }

    /// Yeniden denemede kayıt yeri ve tarayıcı bugünkü ayarlardan alınır (klasör değiştirildiyse yenisine iner).
    public void Retry(Guid id)
    {
        if (Queue.FirstOrDefault(q => q.Id == id) is not { State: QueueState.Failed } item) return;
        if (Error == item.Failure) Error = null;
        item.Request = item.Request with { Destination = Destination, Browser = Browser };
        item.Failure = null;
        item.State = QueueState.Queued;
        RaiseQueue();
        StartNext();
    }

    public void ShowError(Guid id)
    {
        if (Queue.FirstOrDefault(q => q.Id == id)?.Failure is { } shown) Error = shown;
    }

    /// Geçmişteki bir indirmeyi aynı biçimle yeniden sıraya ekler (tarayıcı ve kayıt yeri bugünkü ayarlardan).
    public void DownloadAgain(DownloadRecord record)
    {
        if (ToolsState != ToolsState.Ready || !Uri.TryCreate(record.Link, UriKind.Absolute, out var url)) return;
        var request = MakeRequest(url, record.Site, record.Format) with { Subtitles = record.Subtitles };
        Queue.Add(new QueueItem(record.Title, record.Detail, record.Link, request));
        StartNext();
    }

    public void Reveal(DownloadRecord record)
    {
        var existing = record.Files.Where(File.Exists).ToList();
        if (existing.Count == 0) ShowToast("Dosya taşınmış ya da silinmiş.");
        else _platform.Reveal(existing);
    }

    /// Bitenleri ve olmayanları listeden kaldırır; dosyalara dokunmaz.
    public void ClearFinished()
    {
        foreach (var failed in Queue.Where(q => q.State == QueueState.Failed).ToList()) Queue.Remove(failed);
        History = [];
        _store.SaveHistory([]);
        RaiseQueue();
    }

    private void StartNext()
    {
        if (IsDownloading || _downloader is not { } downloader || Queue.FirstOrDefault(q => q.State == QueueState.Queued) is not { } item) return;
        item.State = QueueState.Running;
        _running = item;
        Phase = DownloadPhase.Starting;
        RaiseQueue();
        var cts = _download = new CancellationTokenSource();
        _ = PerformAsync(item, downloader, cts.Token);
    }

    private async Task PerformAsync(QueueItem item, IDownloader downloader, CancellationToken ct)
    {
        IReadOnlyList<string>? files = null;
        UserFacingError? failure = null;
        try
        {
            files = await UsingToolsAsync(() => downloader.DownloadAsync(item.Request, p => OnUi(() => { if (_running == item) Apply(p); }), ct), ct);
        }
        catch (UserFacingException e) { failure = e.Error; }
        catch (OperationCanceledException) { failure = new UserFacingError(ErrorKind.Cancelled); }
        // Beklenmeyen hata (disk dolu, izin) işi "sürüyor"da bırakmasın; sıra ilerlesin.
        catch (Exception e) { failure = new UserFacingError(ErrorKind.Unknown, Details: e.Message); }
        var details = downloader.LastErrorOutput;
        OnUi(() => Finish(item, files, failure, details));
    }

    private void Finish(QueueItem item, IReadOnlyList<string>? files, UserFacingError? failure, string details)
    {
        if (files is not null)
        {
            History = DownloadHistory.Adding(new DownloadRecord(Guid.NewGuid(), item.Title, item.Detail, item.Link, item.Request.Site,
                item.Request.Format, item.Request.Subtitles, files, DateTimeOffset.Now), History);
            _store.SaveHistory(History);
            if (!_platform.IsAppActive) _platform.NotifyDone(files);
            Remember(item.Request.Destination);
            _ = LogDownloadAsync(files);
            Queue.Remove(item);
        }
        else if (failure is { Kind: ErrorKind.Cancelled } or null)
        {
            Queue.Remove(item);
        }
        else
        {
            var shown = new ShownError(failure, details);
            Show(failure, details);
            item.Failure = shown;
            item.State = QueueState.Failed;
        }
        _running = null;
        Phase = DownloadPhase.Idle;
        RaiseQueue();
        StartNext();
    }

    private void Apply(DownloadProgress p)
    {
        switch (Phase)
        {
            case DownloadPhase.StartingPhase:
                if (p.Fraction is not { } f) return;
                Phase = f >= 0.999 ? DownloadPhase.Finishing : new DownloadPhase.Downloading(f, p.BytesPerSecond, p.EtaSeconds);
                break;
            case DownloadPhase.Downloading(var previous, var speed, var eta):
                if (p.Fraction is not { } g)
                {
                    Phase = new DownloadPhase.Downloading(previous, p.BytesPerSecond ?? speed, p.EtaSeconds ?? eta);
                    return;
                }
                // Akış bitti ya da yeni akış (ses) sıfırdan başladı
                Phase = g >= 0.999 || g + 0.05 < previous
                    ? DownloadPhase.Finishing
                    : new DownloadPhase.Downloading(Math.Max(previous, g), p.BytesPerSecond, p.EtaSeconds);
                break;
        }
    }

    /// Yalnız dosya adı yazılır; link ya da tam yol kaydedilmez.
    private async Task LogDownloadAsync(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;
        var text = files.Count == 1
            ? $"İndirildi: {Path.GetFileName(files[0])}"
            : $"İndirildi: {files.Count} dosya ({Path.GetFileName(Path.GetDirectoryName(files[0]))})";
        await _tools.Log.AppendAsync(text);
    }

    /// Hata metninin başına eklenen sürüm bilgileri; kişisel veri (link, dosya adı) içermez.
    /// Kopyalanan metin ekranda gösterilenle aynıdır; kullanıcı ne gönderdiğini görür.
    public string ReportText(ShownError shown) =>
        shown.DetailText.Length == 0 ? Diagnostics : Diagnostics + "\n\n" + shown.DetailText;

    public void CopyReport(ShownError shown) => _platform.CopyText(ReportText(shown));

    public string Diagnostics
    {
        get
        {
            var tools = string.Join(", ", _tools.Status().Select(s => $"{s.Kind.DisplayName()} {s.InstalledVersion ?? "yok"}"));
            return $"""
                {AppIdentity.DisplayName} {_platform.AppVersion} · {_platform.OsDescription} · {_platform.CpuName}
                Tarayıcı: {Browser.DisplayName()}
                Araçlar: {(tools.Length == 0 ? "bilinmiyor" : tools)}
                """;
        }
    }
}
