namespace Etodo.Presentation.Updates;

/// Yayımlanmış yeni sürüm (dört parçalı dosya sürümü, ör. "0.1.0.5") ve varsa notları.
public sealed record AppUpdate(string Version, string? Notes);

/// Uygulamanın kendi güncellemesi; Windows'ta NetSparkle ile uygulanır.
public interface IAppUpdater
{
    /// Yeni sürüm yoksa `null`; ağ ya da imza sorununda hata fırlatır.
    Task<AppUpdate?> CheckAsync(CancellationToken ct);

    /// İndirir, doğrular ve kurulumu başlatır (uygulama kapanır).
    Task InstallAsync(AppUpdate update, IProgress<double> progress, CancellationToken ct);
}
