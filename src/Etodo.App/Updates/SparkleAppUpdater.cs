using System.IO;
using System.Windows;
using Etodo.Core;
using Etodo.Presentation.Updates;
using NetSparkleUpdater;
using NetSparkleUpdater.Enums;
using NetSparkleUpdater.SignatureVerifiers;

namespace Etodo.App.Updates;

/// NetSparkle: imzalı appcast'i okur, kurulum dosyasını indirip imzasını denetler ve sessiz kurulumu başlatır.
/// NetSparkle'ın kendi pencereleri kapalı; görünüm uygulamanın (UpdateWindow).
public sealed class SparkleAppUpdater : IAppUpdater
{
    private readonly SparkleUpdater _sparkle;
    private AppCastItem? _item;
    private (AppCastItem Item, string Path)? _downloaded;

    public SparkleAppUpdater()
    {
        // Strict: imzasız ya da imzası tutmayan appcast ve kurulum dosyası reddedilir.
        _sparkle = new SparkleUpdater(UpdateConfig.AppcastUrl, new Ed25519Checker(SecurityMode.Strict, UpdateConfig.PublicKey))
        {
            UIFactory = null,
            UserInteractionMode = UserInteractionMode.DownloadNoInstall,
            RelaunchAfterUpdate = false,
            TmpDownloadFilePath = Path.Combine(Path.GetTempPath(), "Etodo-guncelleme"),
        };
        RemoveOldInstallers(_sparkle.TmpDownloadFilePath);
        _sparkle.CloseApplication += () => Application.Current.Dispatcher.Invoke(() => Application.Current.Shutdown());
    }

    public async Task<AppUpdate?> CheckAsync(CancellationToken ct)
    {
        var info = await _sparkle.CheckForUpdatesQuietly(true);
        switch (info.Status)
        {
            case UpdateStatus.UpdateAvailable when info.Updates.Count > 0:
                _item = info.Updates[0];
                var notes = string.IsNullOrWhiteSpace(_item.Description) ? null : _item.Description.Trim();
                return new AppUpdate(_item.Version ?? "", notes);
            case UpdateStatus.UpdateNotAvailable:
                _item = null;
                return null;
            default:
                throw new UserFacingException(new UserFacingError(ErrorKind.NoInternet));
        }
    }

    public async Task DownloadAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct)
    {
        if (_item is not { } item || item.Version != update.Version) throw new InvalidOperationException("Önce güncelleme denetlenmeli.");
        var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnProgress(object sender, AppCastItem _, NetSparkleUpdater.Events.ItemDownloadProgressEventArgs e) =>
            progress.Report(e.ProgressPercentage / 100.0);
        // NetSparkle bu olayı imza doğrulandıktan sonra verir.
        void OnFinished(AppCastItem _, string path) => done.TrySetResult(path);
        void OnError(AppCastItem _, string? path, Exception e) => done.TrySetException(e);
        void OnCorrupt(AppCastItem _, string? path) => done.TrySetException(new InvalidDataException("İmza tutmuyor."));
        _sparkle.DownloadMadeProgress += OnProgress;
        _sparkle.DownloadFinished += OnFinished;
        _sparkle.DownloadHadError += OnError;
        _sparkle.DownloadedFileIsCorrupt += OnCorrupt;
        try
        {
            await _sparkle.InitAndBeginDownload(item);
            _downloaded = (item, await done.Task.WaitAsync(TimeSpan.FromMinutes(30), ct));
        }
        finally
        {
            _sparkle.DownloadMadeProgress -= OnProgress;
            _sparkle.DownloadFinished -= OnFinished;
            _sparkle.DownloadHadError -= OnError;
            _sparkle.DownloadedFileIsCorrupt -= OnCorrupt;
        }
    }

    public async Task InstallAsync(AppUpdate update, bool relaunch)
    {
        if (_downloaded is not { } ready || ready.Item.Version != update.Version) throw new InvalidOperationException("Önce indirilmeli.");
        // Inno Setup soru sormadan kurar. /NOLAUNCH: kullanıcı uygulamayı kapattıysa kurulumdan sonra açılmaz.
        _sparkle.CustomInstallerArguments = relaunch
            ? "/SILENT /SUPPRESSMSGBOXES /NORESTART"
            : "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOLAUNCH";
        InstallUpdateFailureReason? failure = null;
        InstallUpdateFailure onFailed = (reason, _) =>
        {
            failure = reason;
            // NetSparkle 3.x bu olayın dönüş değerini kullanmaz (kendi notu).
            return default!;
        };
        _sparkle.InstallUpdateFailed += onFailed;
        try { await _sparkle.InstallUpdate(ready.Item, ready.Path); }
        finally { _sparkle.InstallUpdateFailed -= onFailed; }
        if (failure is { } f) throw new InvalidOperationException(f.ToString());
    }

    /// Kurulumu bitmiş eski dosyalar (~54 MB) birikmesin.
    private static void RemoveOldInstallers(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (var file in new DirectoryInfo(dir).GetFiles().Where(f => f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-3)))
                file.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
