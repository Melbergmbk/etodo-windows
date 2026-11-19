using System.Text.Encodings.Web;
using System.Text.Json;

namespace Etodo.Core;

public abstract record Platform
{
    public sealed record YouTube : Platform;
    public sealed record Instagram : Platform;
    public sealed record X : Platform;
    public sealed record TikTok : Platform;
    public sealed record Other(string Host) : Platform;

    public static Platform From(Uri url, Site site)
    {
        var host = url.Host.ToLowerInvariant();
        bool Matches(string domain) => host == domain || host.EndsWith("." + domain);
        return site switch
        {
            Site.YouTube => new YouTube(),
            Site.Instagram => new Instagram(),
            _ when Matches("x.com") || Matches("twitter.com") => new X(),
            _ when Matches("tiktok.com") => new TikTok(),
            _ => new Other(host.StartsWith("www.") ? host[4..] : host),
        };
    }

    /// Etodo kökünün altındaki ilk klasör(ler); yt-dlp şablonunda "/" ile ayrılır.
    public string Folder => this switch
    {
        YouTube => "YouTube",
        Instagram => "Instagram",
        X => "X (Twitter)",
        TikTok => "TikTok",
        Other o => $"Diğer/{o.Host}",
        _ => throw new InvalidOperationException(),
    };
}

/// <kök>\Etodo\<Platform>\<kanal>\<tür>\dosya
public static class FolderLayout
{
    public const string Unknown = "Bilinmeyen";
    /// Windows'un 260 karakterlik yol sınırına takılmamak için başlık 100 baytla sınırlı (Mac'te 150).
    public const string FileTemplate = "%(title).100B [%(id)s].%(ext)s";

    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Root(string parent) => Path.Combine(parent, AppIdentity.FolderName);

    /// Kayıt yeri ayarı Etodo klasörünün üst klasörüdür; Etodo (ya da eski MedyaIndirici) klasörünün kendisi seçildiyse bir üstü.
    public static string ParentFolder(string? stored, string fallback)
    {
        if (string.IsNullOrEmpty(stored)) return fallback;
        var trimmed = Path.TrimEndingDirectorySeparator(stored);
        var name = Path.GetFileName(trimmed);
        return name is "MedyaIndirici" or AppIdentity.FolderName ? Path.GetDirectoryName(trimmed) ?? fallback : trimmed;
    }

    public static string KindFolder(Uri url, Platform platform, MediaFormat format)
    {
        if (format is MediaFormat.Audio) return "Sesler";
        var first = FirstPathSegment(url);
        return platform switch
        {
            Platform.YouTube => first == "shorts" ? "Shorts" : "Videolar",
            Platform.Instagram => first switch
            {
                "reel" or "reels" => "Reels",
                "stories" => "Hikâyeler",
                _ => "Gönderiler",
            },
            Platform.X => "Gönderiler",
            _ => "Videolar",
        };
    }

    /// `&@{}` yalnız değer varsa "@" ekler; yoksa `|Bilinmeyen` düz kalır.
    /// Kanal adı 50 baytla sınırlı: başlık sınırıyla birlikte Windows'un 260 karakterlik yol sınırının altında kalır.
    private static string ChannelTemplate(Platform p) => p switch
    {
        Platform.YouTube => $"%(channel,uploader|{Unknown}).50B",
        Platform.Instagram => $"%(channel&@{{}}|{Unknown}).50B",
        Platform.X => $"%(uploader_id&@{{}}|{Unknown}).50B",
        Platform.TikTok => $"%(uploader&@{{}}|{Unknown}).50B",
        _ => $"%(uploader,channel|{Unknown}).50B",
    };

    public static string YtDlpOutputTemplate(DownloadRequest r)
    {
        var platform = Platform.From(r.Url, r.Site);
        return string.Join("/", platform.Folder, ChannelTemplate(platform), KindFolder(r.Url, platform, r.Format), FileTemplate);
    }

    /// Instagram gönderileri (/p/) karışık galeri olabilir: doğrudan gallery-dl; MP3 isteği yt-dlp'de kalır.
    public static bool UsesGalleryDl(DownloadRequest r) => r.Format switch
    {
        MediaFormat.Images => true,
        MediaFormat.Audio => false,
        _ => r.Site == Site.Instagram && FirstPathSegment(r.Url) == "p",
    };

    /// gallery-dl `directory` seçeneği (koşullu biçim, JSON). Koşullar sırayla denenir; "" varsayılandır.
    public static string GalleryDlDirectory(DownloadRequest r)
    {
        var platform = Platform.From(r.Url, r.Site);
        string[] Path(params string[] rest) => [.. platform.Folder.Split('/'), .. rest];
        var kind = KindFolder(r.Url, platform, r.Format);
        const string dated = "{post_date:%Y-%m-%d} · {post_shortcode}";
        (string, string[])[] entries = platform switch
        {
            Platform.Instagram =>
            [
                ("username and count > 1", Path("@{username}", kind, dated)),
                ("username", Path("@{username}", kind)),
                ("count > 1", Path(Unknown, kind, dated)),
                ("", Path(Unknown, kind)),
            ],
            Platform.X =>
            [
                ("author['name']", Path("@{author[name]}", "Gönderiler")),
                ("", Path(Unknown, "Gönderiler")),
            ],
            _ => [("", Path(Unknown, "Gönderiler"))],
        };
        return "{" + string.Join(",", entries.Select(e =>
            JsonSerializer.Serialize(e.Item1, Json) + ":" + JsonSerializer.Serialize(e.Item2, Json))) + "}";
    }

    private static string FirstPathSegment(Uri url) =>
        url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() ?? "";
}
