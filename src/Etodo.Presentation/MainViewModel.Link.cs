using Etodo.Core;
using Etodo.Core.Downloading;

namespace Etodo.Presentation;

public sealed partial class MainViewModel
{
    private CancellationTokenSource? _fetch;
    private bool _applyingPreferredHeight;

    public Site? Site { get; private set => SetProperty(ref field, value); }

    public string Link
    {
        get;
        set { if (SetProperty(ref field, value)) LinkChanged(); }
    } = "";

    public PreviewState Preview { get; private set => SetProperty(ref field, value); } = PreviewState.Empty;

    public bool ClipboardHasLink { get; private set => SetProperty(ref field, value); }

    /// Seçilen kalite (en yüksek: `null` değil, videonun en yüksek yüksekliği). Videoya göre yapılan seçim tercihi değiştirmez.
    public int? VideoHeight
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;
            if (!_applyingPreferredHeight && value is { } h) Change(s => s with { VideoHeight = h });
            OnFormatChanged();
        }
    }

    public void SelectSite(Site site)
    {
        if (site == Site || IsBusy) return;
        Site = site;
        Link = "";
    }

    public void RefreshClipboard() =>
        ClipboardHasLink = SiteDetector.NormalizedUrl(_platform.ClipboardText() ?? "") is not null;

    public void PasteFromClipboard()
    {
        if (_platform.ClipboardText() is { } text) Link = text.Trim();
    }

    private void LinkChanged()
    {
        _fetch?.Cancel();
        Error = null;
        var url = SiteDetector.NormalizedUrl(Link);
        var detected = SiteDetector.Detect(Link);
        if (url is null || detected is not { } site)
        {
            Preview = PreviewState.Empty;
            return;
        }
        if (Site != site) Site = site;
        Preview = PreviewState.Loading;
        var cts = _fetch = new CancellationTokenSource();
        _ = FetchAsync(url, site, cts.Token);
    }

    private async Task FetchAsync(Uri url, Site site, CancellationToken ct)
    {
        try { await Task.Delay(FetchDelay, ct); }
        catch (OperationCanceledException) { return; }
        if (_downloader is not { } downloader) return;
        var request = MakeRequest(url, site, new MediaFormat.Video(null));
        FetchResult result;
        try
        {
            result = await UsingToolsAsync(() => downloader.FetchInfoAsync(request, ct), ct);
        }
        catch (UserFacingException e)
        {
            if (ct.IsCancellationRequested) return;
            OnUi(() =>
            {
                Preview = PreviewState.Empty;
                Show(e.Error, downloader.LastErrorOutput);
            });
            return;
        }
        if (ct.IsCancellationRequested) return;
        OnUi(() =>
        {
            if (ct.IsCancellationRequested) return;
            switch (result)
            {
                case FetchResult.Media(var info):
                    _applyingPreferredHeight = true;
                    VideoHeight = info.HeightClosestTo(_settings.VideoHeight);
                    _applyingPreferredHeight = false;
                    Preview = new PreviewState.Media(info);
                    break;
                default:
                    Preview = PreviewState.Gallery;
                    break;
            }
        });
    }
}
