using Etodo.Core;

namespace Etodo.Presentation.Settings;

/// Bu bilgisayarda saklanan tercihler (`%LOCALAPPDATA%\Etodo\settings.json`).
public sealed record AppSettings
{
    public Browser Browser { get; init; } = BrowserExtensions.Default;
    public bool DisclaimerAccepted { get; init; }
    public bool CookieNoticeShown { get; init; }
    public string FormatKind { get; init; } = "video";
    public int? VideoHeight { get; init; }
    public int AudioKbps { get; init; } = 192;
    public bool Subtitles { get; init; }
    public string? Destination { get; init; }
    public IReadOnlyList<string> RecentFolders { get; init; } = [];
    /// Uygulama güncellemesinin son başarılı kontrolü (rozetin "gecikti" hâli için).
    public DateTimeOffset? LastAppUpdateCheck { get; init; }
    /// En son açılan sürüm; değişmişse "güncellendi" haberi verilir.
    public string? LastRunVersion { get; init; }
}
