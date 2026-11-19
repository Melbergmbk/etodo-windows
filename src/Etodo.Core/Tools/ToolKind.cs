namespace Etodo.Core.Tools;

/// Sıra kurulum sırasıdır: pip araçları Python'dan sonra gelmeli.
public enum ToolKind { Python, YtDlp, GalleryDl, Ffmpeg, Deno }

public static class ToolKindExtensions
{
    public static string DisplayName(this ToolKind k) => k switch
    {
        ToolKind.Python => "Python",
        ToolKind.YtDlp => "yt-dlp",
        ToolKind.GalleryDl => "gallery-dl",
        ToolKind.Ffmpeg => "ffmpeg",
        _ => "deno",
    };

    /// Aracın indirildiği yer (kısa, kullanıcıya gösterilir).
    public static string Source(this ToolKind k) => k switch
    {
        ToolKind.Python => "github.com/astral-sh",
        ToolKind.YtDlp or ToolKind.GalleryDl => "PyPI (pip)",
        ToolKind.Ffmpeg => "github.com/BtbN",
        _ => "github.com/denoland",
    };

    /// Klasör adı Mac sürümüyle aynı.
    public static string FolderName(this ToolKind k) => k switch
    {
        ToolKind.Python => "python",
        ToolKind.YtDlp => "ytdlp",
        ToolKind.GalleryDl => "galleryDL",
        ToolKind.Ffmpeg => "ffmpeg",
        _ => "deno",
    };

    public static bool IsPip(this ToolKind k) => k is ToolKind.YtDlp or ToolKind.GalleryDl;
    public static string PipPackage(this ToolKind k) => k == ToolKind.YtDlp ? "yt-dlp" : "gallery-dl";
    /// Ek bileşenler: yt-dlp için şifre çözme, sıkıştırma, site korumalarını aşma vb.
    public static string PipRequirement(this ToolKind k) => k == ToolKind.YtDlp ? "yt-dlp[default,curl-cffi]" : k.PipPackage();
    public static string PythonModule(this ToolKind k) => k == ToolKind.YtDlp ? "yt_dlp" : "gallery_dl";

    /// Sağlık kontrolü yapılacak yürütülebilirler (sürüm klasörüne göre).
    public static IReadOnlyList<string> Executables(this ToolKind k) => k switch
    {
        ToolKind.Python => ["python.exe"],
        ToolKind.Ffmpeg => ["ffmpeg.exe", "ffprobe.exe"],
        ToolKind.Deno => ["deno.exe"],
        _ => [],
    };

    public static IReadOnlyList<string> HealthArguments(this ToolKind k) => k == ToolKind.Ffmpeg ? ["-version"] : ["--version"];
}

public enum ToolError { ChecksumMismatch, ChecksumMissing, AssetNotFound, HealthCheckFailed, UnpackFailed, UnsafeRelease }

public sealed class ToolException(ToolError error, string detail) : Exception($"{error}: {detail}")
{
    public ToolError Error { get; } = error;
}
