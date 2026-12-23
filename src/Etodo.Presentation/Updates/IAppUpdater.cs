namespace Etodo.Presentation.Updates;

/// Yayımlanmış yeni sürüm (dört parçalı dosya sürümü, ör. "0.1.0.5") ve varsa notları.
public sealed record AppUpdate(string Version, string? Notes)
{
    /// "0.1.0.7" → "0.1.0 (7)" (Hakkında'daki biçim).
    public string DisplayVersion => Format(Version);

    public static string Format(string version)
    {
        var parts = version.Split('.');
        return parts.Length == 4 ? $"{parts[0]}.{parts[1]}.{parts[2]} ({parts[3]})" : version;
    }
}

/// Uygulamanın kendi güncellemesi; Windows'ta NetSparkle ile uygulanır.
public interface IAppUpdater
{
    /// Yeni sürüm yoksa `null`; ağ ya da imza sorununda hata fırlatır.
    Task<AppUpdate?> CheckAsync(CancellationToken ct);

    /// İndirir ve imzasını doğrular; kurmaz.
    Task DownloadAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct);

    /// İndirilmiş kurulumu başlatır (uygulama kapanır). `relaunch`: kurulum bitince uygulama yeniden açılsın mı.
    Task InstallAsync(AppUpdate update, bool relaunch);
}
