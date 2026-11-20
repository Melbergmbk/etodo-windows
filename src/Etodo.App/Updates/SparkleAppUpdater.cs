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

    public SparkleAppUpdater()
    {
        // Strict: imzasız ya da imzası tutmayan appcast ve kurulum dosyası reddedilir.
        _sparkle = new SparkleUpdater(UpdateConfig.AppcastUrl, new Ed25519Checker(SecurityMode.Strict, UpdateConfig.PublicKey))
        {
            UIFactory = null,
            UserInteractionMode = UserInteractionMode.DownloadNoInstall,
            RelaunchAfterUpdate = false,
            // Inno Setup: pencere göstermeden kurar ve sonunda uygulamayı yeniden açar.
            CustomInstallerArguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART",
            TmpDownloadFilePath = Path.Combine(Path.GetTempPath(), "Etodo-guncelleme"),
        };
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

    public async Task InstallAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct)
    {
        if (_item is not { } item) throw new InvalidOperationException("Önce güncelleme denetlenmeli.");
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnProgress(object sender, AppCastItem _, NetSparkleUpdater.Events.ItemDownloadProgressEventArgs e) =>
            progress.Report(e.ProgressPercentage / 100.0);
        void OnFinished(AppCastItem i, string path) =>
            Application.Current.Dispatcher.BeginInvoke(() => _sparkle.InstallUpdate(i, path));
        void OnError(AppCastItem _, string? path, Exception e) => done.TrySetException(e);
        // NetSparkle 3.x bu olayın dönüş değerini kullanmaz (kendi notu).
        InstallUpdateFailure onInstallFailed = (reason, _) =>
        {
            done.TrySetException(new InvalidOperationException(reason.ToString()));
            return default!;
        };
        _sparkle.DownloadMadeProgress += OnProgress;
        _sparkle.DownloadFinished += OnFinished;
        _sparkle.DownloadHadError += OnError;
        _sparkle.InstallUpdateFailed += onInstallFailed;
        try
        {
            await _sparkle.InitAndBeginDownload(item);
            // Başarıda uygulama kapanır; bu görev yalnız hata hâlinde biter.
            await done.Task;
        }
        finally
        {
            _sparkle.DownloadMadeProgress -= OnProgress;
            _sparkle.DownloadFinished -= OnFinished;
            _sparkle.DownloadHadError -= OnError;
            _sparkle.InstallUpdateFailed -= onInstallFailed;
        }
    }
}
