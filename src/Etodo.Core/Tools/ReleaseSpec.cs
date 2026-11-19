using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Etodo.Core.Tools;

/// `Sums`: `<hash>  <ad>` satırlı toplu liste (`Entry` satırı aranır); `Single`: tek dosyanın sağlama toplamı.
public enum ChecksumKind { Sums, Single }

/// `TarGzPython`: tek üst klasörü `python\`; `ZipFfmpegBin`: tek üst klasördeki `bin\` dosyaları köke alınır.
public enum UnpackKind { TarGzPython, Zip, ZipFfmpegBin }

public sealed record Artifact(Uri Url, ChecksumKind Checksum, Uri ChecksumUrl, string? Entry, UnpackKind Unpack);

public sealed record ReleaseSpec(string Version, IReadOnlyList<Artifact> Artifacts);

public static class ReleaseSources
{
    private const string Api = "https://api.github.com/repos/";

    private sealed record Asset([property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("browser_download_url")] Uri Url);

    private sealed record Release([property: JsonPropertyName("tag_name")] string Tag,
        [property: JsonPropertyName("assets")] List<Asset> Assets);

    /// Sürüm adı klasör adı olarak kullanılır; yol kaçışına izin vermez.
    public static bool IsSafeVersion(string v) => Regex.IsMatch(v, "^[A-Za-z0-9][A-Za-z0-9._+-]*$") && v != "current";

    /// pip araçları için çağrılmaz.
    public static async Task<ReleaseSpec> ResolveAsync(this ToolKind k, IHttpFetcher f, CancellationToken ct)
    {
        var spec = k switch
        {
            ToolKind.Python => await Python(f, ct),
            ToolKind.Deno => await Deno(f, ct),
            ToolKind.Ffmpeg => await Ffmpeg(f, ct),
            _ => throw new InvalidOperationException($"{k.DisplayName()} pip ile kurulur"),
        };
        if (!IsSafeVersion(spec.Version)) throw new ToolException(ToolError.UnsafeRelease, spec.Version);
        foreach (var a in spec.Artifacts)
            if (a.Url.Scheme != Uri.UriSchemeHttps || a.ChecksumUrl.Scheme != Uri.UriSchemeHttps)
                throw new ToolException(ToolError.UnsafeRelease, a.Url.AbsoluteUri);
        return spec;
    }

    private static async Task<T> Json<T>(IHttpFetcher f, string url, CancellationToken ct) =>
        JsonSerializer.Deserialize<T>(await f.GetBytesAsync(new Uri(url), ct)) ?? throw new ToolException(ToolError.AssetNotFound, url);

    private static Asset Find(Release r, string name) =>
        r.Assets.FirstOrDefault(a => a.Name == name) ?? throw new ToolException(ToolError.AssetNotFound, name);

    private static async Task<ReleaseSpec> Python(IHttpFetcher f, CancellationToken ct)
    {
        var r = await Json<Release>(f, Api + "astral-sh/python-build-standalone/releases/latest", ct);
        var pattern = new Regex(@"^cpython-(3\.12\.\d+\+\d+)-x86_64-pc-windows-msvc-install_only\.tar\.gz$");
        var a = r.Assets.FirstOrDefault(x => pattern.IsMatch(x.Name)) ?? throw new ToolException(ToolError.AssetNotFound, "cpython-3.12 windows");
        var sums = Find(r, "SHA256SUMS");
        return new(pattern.Match(a.Name).Groups[1].Value, [new(a.Url, ChecksumKind.Sums, sums.Url, a.Name, UnpackKind.TarGzPython)]);
    }

    private static async Task<ReleaseSpec> Deno(IHttpFetcher f, CancellationToken ct)
    {
        var r = await Json<Release>(f, Api + "denoland/deno/releases/latest", ct);
        const string name = "deno-x86_64-pc-windows-msvc.zip";
        var zip = Find(r, name);
        var sum = Find(r, name + ".sha256sum");
        return new(r.Tag, [new(zip.Url, ChecksumKind.Single, sum.Url, null, UnpackKind.Zip)]);
    }

    /// BtbN her gün yeni derleme çıkarır; sürüm yalnız ffmpeg'in kendi sürümüdür, böylece her gün yeniden kurulmaz.
    private static async Task<ReleaseSpec> Ffmpeg(IHttpFetcher f, CancellationToken ct)
    {
        var releases = await Json<List<Release>>(f, Api + "BtbN/FFmpeg-Builds/releases?per_page=10", ct);
        var r = releases.FirstOrDefault(x => x.Tag.StartsWith("autobuild-")) ?? throw new ToolException(ToolError.AssetNotFound, "autobuild");
        var pattern = new Regex(@"^ffmpeg-n(\d+\.\d+(?:\.\d+)?)(?:-\d+-g[0-9a-f]+)?-win64-gpl-\d+\.\d+\.zip$");
        var best = r.Assets
            .Select(a => (Asset: a, Match: pattern.Match(a.Name)))
            .Where(x => x.Match.Success)
            .OrderByDescending(x => Version.Parse(x.Match.Groups[1].Value))
            .FirstOrDefault();
        if (best.Asset is null) throw new ToolException(ToolError.AssetNotFound, "ffmpeg win64-gpl");
        var sums = Find(r, "checksums.sha256");
        return new(best.Match.Groups[1].Value, [new(best.Asset.Url, ChecksumKind.Sums, sums.Url, best.Asset.Name, UnpackKind.ZipFfmpegBin)]);
    }
}
