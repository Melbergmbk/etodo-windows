namespace Etodo.Core;

public enum Site { YouTube, Instagram, Other }

public static class SiteDetector
{
    public static Site? Detect(string raw)
    {
        var url = NormalizedUrl(raw);
        if (url is null) return null;
        var host = url.Host.ToLowerInvariant();
        if (Matches(host, "youtube.com") || host == "youtu.be") return Site.YouTube;
        if (Matches(host, "instagram.com")) return Site.Instagram;
        return Site.Other;
    }

    public static Uri? NormalizedUrl(string raw)
    {
        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (string.IsNullOrEmpty(uri.Host)) return null;
        if (uri.Query.Length <= 1) return uri;

        var items = uri.Query[1..].Split('&');
        var kept = items.Where(i => !IsTracking(Uri.UnescapeDataString(i.Split('=')[0]))).ToArray();
        if (kept.Length == items.Length) return uri;
        return new UriBuilder(uri) { Query = string.Join("&", kept) }.Uri;
    }

    public static bool IsInstagramPost(Uri url)
    {
        var first = url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant();
        return first is "p" or "reel" or "reels" or "tv";
    }

    private static bool Matches(string host, string domain) => host == domain || host.EndsWith("." + domain);

    private static bool IsTracking(string name)
    {
        var n = name.ToLowerInvariant();
        return n is "igsh" or "si" || n.StartsWith("utm_");
    }
}
