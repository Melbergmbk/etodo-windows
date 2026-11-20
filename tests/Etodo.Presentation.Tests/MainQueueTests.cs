using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Presentation.Tests.Fakes;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class MainQueueTests
{
    private static string TempFile(string name = "video.mp4")
    {
        var dir = Path.Combine(Path.GetTempPath(), $"etodo-q-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var f = Path.Combine(dir, name);
        File.WriteAllText(f, "x");
        return f;
    }

    /// Her indirme bir kapıda bekler; test kapıyı açınca biter.
    private sealed class Gates
    {
        private readonly List<TaskCompletionSource<IReadOnlyList<string>>> _gates = [];
        public int Count { get { lock (_gates) return _gates.Count; } }
        public TaskCompletionSource<IReadOnlyList<string>> this[int i] { get { lock (_gates) return _gates[i]; } }

        public Task<IReadOnlyList<string>> Next(CancellationToken ct)
        {
            var g = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gates) _gates.Add(g);
            ct.Register(() => g.TrySetException(new UserFacingException(new UserFacingError(ErrorKind.Cancelled))));
            return g.Task;
        }
    }

    private static async Task<(Kit, Gates)> Downloading()
    {
        var k = await Previewing(SizedInfo());
        var gates = new Gates();
        k.Downloader.Download = (_, _, ct) => gates.Next(ct);
        k.Model.StartDownload();
        await WaitFor(() => gates.Count == 1);
        return (k, gates);
    }

    private static async Task Preview(Kit k, string link = YouTube)
    {
        k.Model.Link = link;
        await WaitFor(() => k.Model.Preview is PreviewState.Media);
    }

    [Fact]
    public async Task StartDownloadQueuesAndClearsForm()
    {
        var (k, _) = await Downloading();
        var item = Assert.Single(k.Model.Queue);
        Assert.Equal("İstanbul'da Bir Gün", item.Title);
        Assert.Equal("2160p · 4K", item.Detail);
        Assert.Equal(QueueState.Running, item.State);
        Assert.Equal("", k.Model.Link);
        Assert.Equal(PreviewState.Empty, k.Model.Preview);
        Assert.True(k.Model.IsBusy);
        Assert.Equal(new MediaFormat.Video(2160), k.Downloader.Downloaded[0].Format);
    }

    [Fact]
    public async Task DetailTexts()
    {
        Assert.Equal("Fotoğraflar", MainViewModel.Detail(new MediaFormat.Images(), false));
        Assert.Equal("MP3 · 192 kbps", MainViewModel.Detail(new MediaFormat.Audio(192), false));
        Assert.Equal("Orijinal kalite", MainViewModel.Detail(new MediaFormat.Video(1080), true));
        Assert.Equal("1440p · 2K", MainViewModel.Detail(new MediaFormat.Video(1440), false));
        Assert.Equal("En iyi kalite", MainViewModel.Detail(new MediaFormat.Video(null), false));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task RunsOneAtATimeInOrder()
    {
        var (k, gates) = await Downloading();
        await Preview(k, Instagram);
        k.Model.StartDownload();
        Assert.Equal(QueueState.Queued, k.Model.Queue[1].State);
        Assert.Equal(1, gates.Count);
        gates[0].SetResult([TempFile()]);
        await WaitFor(() => gates.Count == 2);
        Assert.Equal(QueueState.Running, Assert.Single(k.Model.Queue).State);
        Assert.Equal(Site.Instagram, k.Downloader.Downloaded[1].Site);
    }

    [Fact]
    public async Task PasteWhileDownloadingQueues()
    {
        var (k, gates) = await Downloading();
        await Preview(k);
        Assert.True(k.Model.CanDownload);
        Assert.Equal("Sıraya ekle", k.Model.DownloadButtonText);
        k.Model.StartDownload();
        Assert.Equal(2, k.Model.Queue.Count);
        Assert.Equal(QueueState.Queued, k.Model.Queue[1].State);
        Assert.Equal(1, gates.Count);
    }

    [Fact]
    public async Task ButtonTexts()
    {
        var k = await Previewing(SizedInfo());
        Assert.Equal("İndir", k.Model.DownloadButtonText);
        k.Downloader.Fetch = (_, _) => Task.FromResult<FetchResult>(new FetchResult.Images());
        k.Model.Link = "https://www.instagram.com/p/XYZ/";
        await WaitFor(() => k.Model.Preview == PreviewState.Gallery);
        Assert.Equal("Fotoğrafları indir", k.Model.DownloadButtonText);
    }

    [Fact]
    public async Task ProgressPhases()
    {
        var k = await Previewing(SizedInfo());
        var steps = new List<DownloadProgress>();
        var step = new SemaphoreSlim(0);
        var done = new TaskCompletionSource<IReadOnlyList<string>>();
        Action<DownloadProgress>? report = null;
        k.Downloader.Download = (_, progress, _) => { report = progress; return done.Task; };
        k.Model.StartDownload();
        await WaitFor(() => report is not null);
        Assert.Equal(DownloadPhase.Starting, k.Model.Phase);
        Assert.Equal("Başlıyor…", k.Model.ProgressText);
        report!(new DownloadProgress(null, 1000, null));
        Assert.Equal(DownloadPhase.Starting, k.Model.Phase);
        report(new DownloadProgress(0.3, 3_400_000, 150));
        Assert.Equal(new DownloadPhase.Downloading(0.3, 3_400_000, 150), k.Model.Phase);
        Assert.Equal("%30 · 3,4 MB/sn · 2:30 kaldı", k.Model.ProgressText);
        report(new DownloadProgress(0.2, null, null));
        Assert.Equal(DownloadPhase.Finishing, k.Model.Phase);
        Assert.Equal("Tamamlanıyor…", k.Model.ProgressText);
        report(new DownloadProgress(0.5, null, null));
        Assert.Equal(DownloadPhase.Finishing, k.Model.Phase);
        done.SetResult([TempFile()]);
        await WaitFor(() => k.Model.Phase == DownloadPhase.Idle);
    }

    [Fact]
    public async Task ZeroEtaIsNotShown()
    {
        var k = await Previewing(SizedInfo());
        Action<DownloadProgress>? report = null;
        k.Downloader.Download = (_, progress, _) => { report = progress; return new TaskCompletionSource<IReadOnlyList<string>>().Task; };
        k.Model.StartDownload();
        await WaitFor(() => report is not null);
        report!(new DownloadProgress(0.97, 2_000_000, 0));
        Assert.Equal("%97 · 2,0 MB/sn", k.Model.ProgressText);
    }

    [Fact]
    public async Task LateProgressOfPreviousDownloadIsIgnored()
    {
        var k = await Previewing(SizedInfo());
        var reports = new List<Action<DownloadProgress>>();
        var gates = new List<TaskCompletionSource<IReadOnlyList<string>>>();
        k.Downloader.Download = (_, progress, _) =>
        {
            var g = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (gates) { reports.Add(progress); gates.Add(g); }
            return g.Task;
        };
        k.Model.StartDownload();
        await WaitFor(() => gates.Count == 1);
        await Preview(k, Instagram);
        k.Model.StartDownload();
        gates[0].SetResult([TempFile()]);
        await WaitFor(() => gates.Count == 2);
        Assert.Equal(DownloadPhase.Starting, k.Model.Phase);
        reports[0](new DownloadProgress(0.6, 1_000_000, 10));
        Assert.Equal(DownloadPhase.Starting, k.Model.Phase);
    }

    [Fact]
    public async Task SpeedKeptWhenFractionMissing()
    {
        var k = await Previewing(SizedInfo());
        Action<DownloadProgress>? report = null;
        k.Downloader.Download = (_, progress, _) => { report = progress; return new TaskCompletionSource<IReadOnlyList<string>>().Task; };
        k.Model.StartDownload();
        await WaitFor(() => report is not null);
        report!(new DownloadProgress(0.4, 1_000_000, 30));
        report(new DownloadProgress(null, null, 20));
        Assert.Equal(new DownloadPhase.Downloading(0.4, 1_000_000, 20), k.Model.Phase);
    }

    [Fact]
    public async Task AudioFinishingText()
    {
        var k = await Previewing(SizedInfo());
        k.Model.FormatKind = FormatKind.Audio;
        Action<DownloadProgress>? report = null;
        k.Downloader.Download = (_, progress, _) => { report = progress; return new TaskCompletionSource<IReadOnlyList<string>>().Task; };
        k.Model.StartDownload();
        await WaitFor(() => report is not null);
        report!(new DownloadProgress(1, null, null));
        Assert.Equal("MP3'e dönüştürülüyor…", k.Model.ProgressText);
    }

    [Fact]
    public async Task CancelRunningRemovesWithoutError()
    {
        var (k, _) = await Downloading();
        k.Model.Cancel(k.Model.Queue[0].Id);
        await WaitFor(() => k.Model.Queue.Count == 0);
        Assert.Null(k.Model.Error);
        Assert.Empty(k.Model.History);
        Assert.False(k.Model.IsBusy);
    }

    [Fact]
    public async Task CancelQueuedRemoves()
    {
        var (k, gates) = await Downloading();
        await Preview(k);
        k.Model.StartDownload();
        k.Model.Cancel(k.Model.Queue[1].Id);
        Assert.Single(k.Model.Queue);
        Assert.Equal(1, gates.Count);
    }

    [Fact]
    public async Task FailureMarksItemAndShowsError()
    {
        var (k, gates) = await Downloading();
        k.Downloader.LastErrorOutput = "ERROR: HTTP Error 404";
        gates[0].SetException(new UserFacingException(new UserFacingError(ErrorKind.PrivateOrDeleted)));
        await WaitFor(() => k.Model.Queue[0].State == QueueState.Failed);
        Assert.Equal(ErrorKind.PrivateOrDeleted, k.Model.Error?.Error.Kind);
        Assert.Equal("ERROR: HTTP Error 404", k.Model.Queue[0].Failure?.Details);
        Assert.True(k.Model.HasFinished);
        Assert.False(k.Model.IsBusy);
        k.Model.DismissError();
        k.Model.ShowError(k.Model.Queue[0].Id);
        Assert.Equal(k.Model.Queue[0].Failure, k.Model.Error);
    }

    [Fact]
    public async Task RetryRequeues()
    {
        var (k, gates) = await Downloading();
        gates[0].SetException(new UserFacingException(new UserFacingError(ErrorKind.ServerBusy)));
        await WaitFor(() => k.Model.Queue[0].State == QueueState.Failed);
        k.Model.Retry(k.Model.Queue[0].Id);
        Assert.Null(k.Model.Error);
        await WaitFor(() => gates.Count == 2);
        gates[1].SetResult([TempFile()]);
        await WaitFor(() => k.Model.Queue.Count == 0);
        Assert.Single(k.Model.History);
    }

    [Fact]
    public async Task UnwritableDestinationShowsErrorAndRetryWorks()
    {
        var (k, gates) = await Downloading();
        gates[0].SetException(new UserFacingException(new UserFacingError(ErrorKind.DestinationNotWritable)));
        await WaitFor(() => k.Model.Error is not null);
        Assert.StartsWith("Seçtiğin klasöre kayıt yapılamıyor", k.Model.Error!.Error.Message);
        var other = Path.Combine(Path.GetTempPath(), "Başka");
        k.Model.ChooseFolder(other);
        k.Model.Retry(k.Model.Queue[0].Id);
        await WaitFor(() => gates.Count == 2);
        Assert.Equal(other, k.Downloader.Downloaded[1].Destination);
        gates[1].SetResult([TempFile()]);
        await WaitFor(() => k.Model.Queue.Count == 0);
    }

    [Fact]
    public async Task FinishedGoesToHistoryAndPersists()
    {
        var (k, gates) = await Downloading();
        var file = TempFile("İstanbul [abc].mp4");
        gates[0].SetResult([file]);
        await WaitFor(() => k.Model.History.Count == 1);
        var r = k.Model.History[0];
        Assert.Equal("İstanbul'da Bir Gün", r.Title);
        Assert.Equal("2160p · 4K", r.Detail);
        Assert.Equal(YouTube, r.Link);
        Assert.Equal([file], r.Files);
        Assert.Equal(k.Model.History, k.Store.History);
        Assert.Equal(k.Model.Destination, k.Model.RecentFolders[0]);
        await WaitFor(() => k.Tools.Log.Entries().Any());
        Assert.Equal("İndirildi: İstanbul [abc].mp4", k.Tools.Log.Entries()[^1].Message);
    }

    [Fact]
    public async Task NotifiesOnlyWhenInactive()
    {
        var (k, gates) = await Downloading();
        gates[0].SetResult([TempFile()]);
        await WaitFor(() => k.Model.History.Count == 1);
        Assert.Empty(k.Platform.Notified);
        k.Platform.IsAppActive = false;
        await Preview(k);
        k.Model.StartDownload();
        await WaitFor(() => gates.Count == 2);
        gates[1].SetResult([TempFile()]);
        await WaitFor(() => k.Platform.Notified.Count == 1);
    }

    [Fact]
    public async Task RevealMissingFileToasts()
    {
        var k = await Ready();
        var gone = new DownloadRecord(Guid.NewGuid(), "a", "1080p", YouTube, Site.YouTube, new MediaFormat.Video(1080), false,
            [Path.Combine(Path.GetTempPath(), "yok.mp4")], DateTimeOffset.Now);
        k.Model.Reveal(gone);
        Assert.Equal("Dosya taşınmış ya da silinmiş.", k.Model.Toast);
        var file = TempFile();
        k.Model.Reveal(gone with { Files = [file] });
        Assert.Equal([file], Assert.Single(k.Platform.Revealed));
    }

    [Fact]
    public async Task ClearFinishedKeepsFiles()
    {
        var (k, gates) = await Downloading();
        var file = TempFile();
        gates[0].SetResult([file]);
        await WaitFor(() => k.Model.History.Count == 1);
        k.Model.ClearFinished();
        Assert.Empty(k.Model.History);
        Assert.Empty(k.Store.History);
        Assert.False(k.Model.HasFinished);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task DownloadAgainUsesTodaysDestination()
    {
        var k = await Ready();
        var record = new DownloadRecord(Guid.NewGuid(), "Eski", "MP3 · 128 kbps", YouTube, Site.YouTube, new MediaFormat.Audio(128), false,
            [], DateTimeOffset.Now);
        var today = Path.Combine(Path.GetTempPath(), "Bugün");
        k.Model.ChooseFolder(today);
        k.Model.DownloadAgain(record);
        await WaitFor(() => k.Downloader.Downloaded.Count == 1);
        Assert.Equal(today, k.Downloader.Downloaded[0].Destination);
        Assert.Equal(new MediaFormat.Audio(128), k.Downloader.Downloaded[0].Format);
        await WaitFor(() => k.Model.History.Count == 1);
        Assert.Equal("Eski", k.Model.History[0].Title);
    }

    [Fact]
    public async Task TabsLockedWhileBusy()
    {
        var (k, _) = await Downloading();
        k.Model.SelectSite(Site.Instagram);
        Assert.Equal(Site.YouTube, k.Model.Site);
    }

    [Fact]
    public async Task SubtitlesSentOnlyForYouTubeVideo()
    {
        var k = await Previewing(SizedInfo());
        k.Model.Subtitles = true;
        k.Model.StartDownload();
        await WaitFor(() => k.Downloader.Downloaded.Count == 1);
        Assert.True(k.Downloader.Downloaded[0].Subtitles);
    }

    [Fact]
    public async Task DiagnosticsHasNoLinkOrFileName()
    {
        var (k, gates) = await Downloading();
        gates[0].SetResult([TempFile("gizli-dosya.mp4")]);
        await WaitFor(() => k.Model.History.Count == 1);
        var text = k.Model.Diagnostics;
        Assert.StartsWith("Etodo 0.1.0 (1) · Windows 11 (26100) · Test CPU", text);
        Assert.Contains("Tarayıcı: Firefox", text);
        Assert.Contains("Araçlar: Python 1.0, yt-dlp 1.0", text);
        Assert.DoesNotContain("youtube", text);
        Assert.DoesNotContain("gizli-dosya", text);
    }

    [Fact]
    public async Task PreviewDoesNotOverwriteDownloadErrorDetails()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var m = new MainViewModel(new MemorySettingsStore { Settings = new() { DisclaimerAccepted = true } }, new FakePlatform(), new FakeToolManager(),
            (_, _) =>
            {
                var d = new FakeDownloader();
                // Gerçek indirici gibi: her çalıştırma kendi çıktısını sıfırdan yazar.
                d.Fetch = (_, _) => { d.LastErrorOutput = ""; return Task.FromResult<FetchResult>(new FetchResult.Media(Info())); };
                d.Download = async (_, _, _) =>
                {
                    d.LastErrorOutput = "ERROR: indirme";
                    await gate.Task;
                    throw new UserFacingException(new UserFacingError(ErrorKind.Unknown));
                };
                return d;
            }) { FetchDelay = TimeSpan.Zero };
        await m.PrepareToolsAsync();
        m.Link = YouTube;
        await WaitFor(() => m.Preview is PreviewState.Media);
        m.StartDownload();
        await WaitFor(() => m.IsDownloading);
        m.Link = "https://youtu.be/Kp4dB2xQ9aZ";
        await WaitFor(() => m.Preview is PreviewState.Media);
        gate.SetResult();
        await WaitFor(() => m.Error is not null);
        Assert.Equal("ERROR: indirme", m.Error!.Details);
    }

    [Fact]
    public async Task UnexpectedErrorFailsJobAndQueueMoves()
    {
        var k = await Previewing(SizedInfo());
        k.Downloader.Download = (_, _, _) => throw new IOException("disk dolu");
        k.Model.StartDownload();
        await WaitFor(() => k.Model.Queue.FirstOrDefault()?.State == QueueState.Failed);
        Assert.False(k.Model.IsBusy);
        Assert.Equal(ErrorKind.Unknown, k.Model.Error!.Error.Kind);
    }
}
