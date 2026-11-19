namespace Etodo.Core;

/// `Destination`: Etodo klasörünün üst klasörü (varsayılan İndirilenler).
/// Tarayıcı çerezleri yalnız gerektiğinde okunur (`UseCookies`).
public sealed record DownloadRequest(
    Uri Url, Site Site, MediaFormat Format, string Destination, Browser Browser,
    bool UseCookies = false, bool Subtitles = false);

/// Bir aracı çalıştırma biçimi: yt-dlp ve gallery-dl Python modülü olarak çalışır (`python.exe -I -m yt_dlp`).
public sealed record ToolCommand(string Executable, IReadOnlyList<string> PrefixArguments);

public sealed record ToolPaths(ToolCommand YtDlp, ToolCommand GalleryDl, string FfmpegDir, string Deno);
