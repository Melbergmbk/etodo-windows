using System.Text.Json;
using System.Text.Json.Serialization;

namespace Etodo.Core;

public sealed class MediaInfo
{
    internal sealed record Stream(int? Height, int? Width, string? Vcodec, string? Acodec, long? Bytes, bool IsHls);

    public string Title { get; }
    public string? Uploader { get; }
    public double? DurationSeconds { get; }
    public Uri? ThumbnailUrl { get; }
    public IReadOnlyList<int> AvailableHeights { get; }
    internal IReadOnlyList<Stream> Streams { get; }

    public MediaInfo(string title, string? uploader, double? durationSeconds, Uri? thumbnailUrl, IReadOnlyList<int> availableHeights)
        : this(title, uploader, durationSeconds, thumbnailUrl, availableHeights, []) { }

    internal MediaInfo(string title, string? uploader, double? durationSeconds, Uri? thumbnailUrl,
                       IReadOnlyList<int> availableHeights, IReadOnlyList<Stream> streams)
    {
        Title = title;
        Uploader = uploader;
        DurationSeconds = durationSeconds;
        ThumbnailUrl = thumbnailUrl;
        AvailableHeights = availableHeights;
        Streams = streams;
    }

    /// İndirilecek dosyanın yaklaşık boyutu. CommandBuilder'daki seçimi taklit eder:
    /// sınırın altındaki en yüksek çözünürlük, mümkünse H.264 görüntü + M4A ses.
    public long? EstimatedVideoBytes(int? maxHeight)
    {
        if (PickVideo(maxHeight) is not { Bytes: { } videoBytes } video) return null;
        if (video.Acodec is { } a && a != "none") return videoBytes;
        var audios = Streams.Where(s => s.Vcodec == "none" && s.Acodec is not null && s.Acodec != "none").ToList();
        var audio = Pick(audios, s => s.Acodec?.StartsWith("mp4a") == true);
        return videoBytes + (audio?.Bytes ?? 0);
    }

    /// Seçilecek görüntü akışı Windows'un kendi oynatıcısının ek uzantısız açtığı H.264/HEVC mi?
    /// 1440p ve 4K YouTube genelde VP9/AV1'dir. Kodek bilinmiyorsa uyarı gösterilmesin diye true.
    public bool OpensInDefaultPlayer(int? maxHeight)
    {
        if (PickVideo(maxHeight)?.Vcodec?.ToLowerInvariant() is not { } codec) return true;
        return new[] { "avc", "h264", "hvc", "hev", "h265" }.Any(codec.StartsWith);
    }

    /// Kalite adı kısa kenara göre: dikey 1080×1920 bir Short "1920p" değil "1080p" görünür.
    public int QualityName(int height)
    {
        var w = Streams.Where(s => s.Height == height).Select(s => s.Width ?? 0).DefaultIfEmpty(0).Max();
        return w > 0 ? Math.Min(w, height) : height;
    }

    /// MP3 sabit bit hızıyla kodlanır: kbit/sn × süre.
    public long? EstimatedAudioBytes(int kbps) => DurationSeconds is { } d ? (long)(kbps * 125 * d) : null;

    /// Son seçilen kaliteye en yakını: onu aşmayan en yüksek, yoksa en düşük; tercih yoksa en iyisi.
    public int? HeightClosestTo(int? preferred)
    {
        if (AvailableHeights.Count == 0) return null;
        if (preferred is not { } p) return AvailableHeights.Max();
        var below = AvailableHeights.Where(h => h <= p).ToList();
        return below.Count > 0 ? below.Max() : AvailableHeights.Min();
    }

    private Stream? PickVideo(int? maxHeight)
    {
        var videos = Streams.Where(s => s.Height > 0 && s.Vcodec != "none" && s.Height <= (maxHeight ?? int.MaxValue)).ToList();
        if (videos.Count == 0) return null;
        var top = videos.Max(s => s.Height!.Value);
        return Pick(videos.Where(s => s.Height == top).ToList(), s => s.Vcodec?.StartsWith("avc1") == true);
    }

    private static Stream? Pick(List<Stream> candidates, Func<Stream, bool> preferring)
    {
        // yt-dlp doğrudan indirmeyi (https) akış parçalarına (m3u8) tercih eder.
        var direct = candidates.Where(s => !s.IsHls).ToList();
        var pool = direct.Count > 0 ? direct : candidates;
        var preferred = pool.Where(preferring).ToList();
        return (preferred.Count > 0 ? preferred : pool).MaxBy(s => s.Bytes ?? 0);
    }

    private sealed record RawFormat(
        int? Height, int? Width, string? Vcodec, string? Acodec, double? Filesize,
        [property: JsonPropertyName("filesize_approx")] double? FilesizeApprox, double? Tbr,
        string? Protocol, string? Ext, [property: JsonPropertyName("format_note")] string? FormatNote);

    private sealed record Raw(string? Id, string? Title, string? Uploader, double? Duration, string? Thumbnail, List<RawFormat>? Formats);

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static MediaInfo Parse(byte[] json)
    {
        var raw = JsonSerializer.Deserialize<Raw>(json, Options) ?? throw new JsonException("boş");
        static bool IsStoryboard(RawFormat f) => f.Ext == "mhtml" || f.FormatNote?.Contains("storyboard", StringComparison.OrdinalIgnoreCase) == true;
        var formats = raw.Formats ?? [];
        // vcodec "none" ses akışlarını ve storyboard (önizleme şeridi) kayıtlarını eler.
        var heights = formats.Where(f => f.Height > 0 && f.Vcodec != "none" && !IsStoryboard(f))
            .Select(f => f.Height!.Value).Distinct().OrderDescending().ToList();
        var streams = formats.Where(f => !IsStoryboard(f)).Select(f =>
        {
            // Boyut bilinmiyorsa ortalama bit hızı (kbit/sn) × süre
            var bytes = f.Filesize ?? f.FilesizeApprox ?? (f.Tbr is { } t && raw.Duration is { } d ? t * 125 * d : null);
            return new Stream(f.Height, f.Width, f.Vcodec, f.Acodec, bytes is { } b ? (long)b : null, f.Protocol?.Contains("m3u8") == true);
        }).ToList();
        Uri.TryCreate(raw.Thumbnail, UriKind.Absolute, out var thumb);
        return new MediaInfo(raw.Title ?? raw.Id ?? "", raw.Uploader, raw.Duration, thumb, heights, streams);
    }
}
