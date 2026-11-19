using System.ComponentModel;
using Etodo.Core;

namespace Etodo.Presentation;

public sealed partial class MainViewModel
{
    public static readonly IReadOnlyList<int> AudioRates = [320, 192, 128];
    public const string PlayerWarningText =
        "Bu kalite Windows'un oynatıcısında açılmayabilir; VLC ile açılır. Her yerde açılması için 1080p seç.";

    private static readonly string[] FormatInputs =
        [nameof(Preview), nameof(Site), nameof(Link), nameof(ToolsState), nameof(FormatKind), nameof(VideoHeight), nameof(AudioKbps)];
    private static readonly string[] FormatOutputs =
        [nameof(VideoChips), nameof(AudioChips), nameof(EstimateText), nameof(PlayerWarning), nameof(OffersSubtitles),
         nameof(QualityIsOriginal), nameof(CanDownload), nameof(DownloadButtonText)];

    private void InitFormat()
    {
        FormatKind = _settings.FormatKind == "audio" ? FormatKind.Audio : FormatKind.Video;
        AudioKbps = AudioRates.Contains(_settings.AudioKbps) ? _settings.AudioKbps : 192;
        Subtitles = _settings.Subtitles;
    }

    /// Biçim ve kalite seçimleri hatırlanır; haftada bir MP3 indiren her seferinde yeniden seçmesin.
    public FormatKind FormatKind
    {
        get;
        set { if (SetProperty(ref field, value)) Change(s => s with { FormatKind = value == FormatKind.Audio ? "audio" : "video" }); }
    }

    public int AudioKbps
    {
        get;
        set { if (SetProperty(ref field, value)) Change(s => s with { AudioKbps = value }); }
    }

    public bool Subtitles
    {
        get;
        set { if (SetProperty(ref field, value)) Change(s => s with { Subtitles = value }); }
    }

    /// Görünür kalite çiplerinden birine basılınca: video yüksekliği ya da MP3 kbps.
    public void SelectQuality(int value)
    {
        if (FormatKind == FormatKind.Audio) AudioKbps = value;
        else VideoHeight = value;
    }

    private MediaInfo? Info => Preview is PreviewState.Media(var info) ? info : null;

    public IReadOnlyList<QualityChip> VideoChips => Info is not { } info ? [] :
        [.. info.AvailableHeights.Select((h, i) => new QualityChip(h,
            (i == 0 ? "En iyi · " : "") + Formatting.QualityLabel(info.QualityName(h)),
            Formatting.Size(info.EstimatedVideoBytes(h)), h == VideoHeight))];

    public IReadOnlyList<QualityChip> AudioChips =>
        [.. AudioRates.Select(k => new QualityChip(k, $"{k} kbps", Formatting.Size(Info?.EstimatedAudioBytes(k)), k == AudioKbps))];

    /// İndir düğmesinin yanındaki "Tahmini boyut: ~1,2 GB · 12:48"; bilinmeyen kısım yazılmaz.
    public string? EstimateText
    {
        get
        {
            if (Info is not { } info || QualityIsOriginal) return null;
            var size = Formatting.Size(FormatKind == FormatKind.Audio ? info.EstimatedAudioBytes(AudioKbps) : info.EstimatedVideoBytes(VideoHeight));
            var duration = Formatting.Duration(info.DurationSeconds);
            return (size, duration) switch
            {
                ({ } s, { } d) => $"Tahmini boyut: {s} · {d}",
                ({ } s, null) => $"Tahmini boyut: {s}",
                (null, { } d) => d,
                _ => null,
            };
        }
    }

    public string? PlayerWarning =>
        FormatKind == FormatKind.Video && Info is { } info && !info.OpensInDefaultPlayer(VideoHeight) ? PlayerWarningText : null;

    /// Instagram gönderileri (/p/) gallery-dl ile orijinal kalitede iner; kalite seçimi işlemez.
    public bool QualityIsOriginal =>
        Site == Core.Site.Instagram && FormatKind == FormatKind.Video
        && SiteDetector.NormalizedUrl(Link) is { } url
        && url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant() == "p";

    /// Altyazı seçeneği yalnız YouTube videolarında gösterilir.
    public bool OffersSubtitles => Site == Core.Site.YouTube && FormatKind == FormatKind.Video && Preview is PreviewState.Media;

    public bool CanDownload => ToolsState == ToolsState.Ready && Preview is PreviewState.Media or PreviewState.GalleryState;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is { } name && FormatInputs.Contains(name))
            foreach (var output in FormatOutputs) base.OnPropertyChanged(new PropertyChangedEventArgs(output));
        if (e.PropertyName is nameof(SetupKinds) or nameof(SetupProgress) or nameof(ToolsState))
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(SetupRows)));
    }
}
