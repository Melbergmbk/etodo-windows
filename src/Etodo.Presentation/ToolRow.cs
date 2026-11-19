using Etodo.Core.Tools;

namespace Etodo.Presentation;

public sealed record ToolCheck(string Text, bool Ok);

public sealed record ToolRow(ToolKind Kind, string Title, string Purpose, string Version, string SourceText,
    IReadOnlyList<ToolCheck> Checks, bool HasPrevious);

public enum SummaryTone { Good, Warning, Busy }

public sealed record ToolSummary(SummaryTone Tone, string Title, string? Detail);

public static class ToolDisplay
{
    /// Ayarlar ve kurulum ekranındaki sıra.
    public static readonly IReadOnlyList<ToolKind> Order = [ToolKind.YtDlp, ToolKind.GalleryDl, ToolKind.Python, ToolKind.Ffmpeg, ToolKind.Deno];

    public static string Title(this ToolKind k) => k == ToolKind.Ffmpeg ? "ffmpeg / ffprobe" : k.DisplayName();

    public static string Purpose(this ToolKind k) => k switch
    {
        ToolKind.YtDlp => "video ve ses indirici",
        ToolKind.GalleryDl => "Instagram fotoğraf/galeri",
        ToolKind.Python => "yt-dlp ve gallery-dl'in çalışma ortamı",
        ToolKind.Ffmpeg => "görüntü + ses birleştirme",
        _ => "YouTube doğrulama testleri",
    };

    /// Klasör adı olarak saklanan sürümü okunur hâle getirir ("3.12.16+20261110" → "3.12.16", "v2.9.8" → "2.9.8").
    public static string ReadableVersion(this ToolKind k, string raw) => k switch
    {
        ToolKind.Python => raw.Split('+')[0],
        ToolKind.Deno when raw.StartsWith('v') => raw[1..],
        _ => raw,
    };
}
