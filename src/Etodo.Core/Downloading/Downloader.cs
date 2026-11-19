using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using Etodo.Core.Processes;

namespace Etodo.Core.Downloading;

public abstract record FetchResult
{
    public sealed record Media(MediaInfo Info) : FetchResult;
    public sealed record Images : FetchResult;
}

public sealed class Downloader(IProcessRunner runner, ToolPaths tools, Func<Browser, Task<bool>>? beforeCookies = null) : IDownloader
{
    private static readonly Dictionary<string, string> NoEnv = [];

    /// Son çalıştırmanın ham hata çıktısı ("Ayrıntıları göster" için).
    public string LastErrorOutput { get; private set; } = "";

    public Task<FetchResult> FetchInfoAsync(DownloadRequest r, CancellationToken ct)
    {
        LastErrorOutput = "";
        return WithCookieFallback(r, x => FetchInfoOnce(x, ct));
    }

    public Task<IReadOnlyList<string>> DownloadAsync(DownloadRequest r, Action<DownloadProgress> progress, CancellationToken ct)
    {
        LastErrorOutput = "";
        EnsureDestination(FolderLayout.Root(r.Destination));
        return WithCookieFallback(r, x => DownloadOnce(x, progress, ct));
    }

    /// Önce çerezsiz dener; yalnız giriş gerektiren hatalarda bir kez de tarayıcı çerezleriyle dener.
    private async Task<T> WithCookieFallback<T>(DownloadRequest r, Func<DownloadRequest, Task<T>> op)
    {
        if (r.UseCookies) return await op(r);
        try
        {
            return await op(r);
        }
        catch (UserFacingException e) when (e.Error.Kind != ErrorKind.Cancelled && LoginMightHelp(LastErrorOutput))
        {
            if (beforeCookies is not null && !await beforeCookies(r.Browser)) throw;
            return await op(r with { UseCookies = true });
        }
    }

    internal static bool LoginMightHelp(string stderr)
    {
        var t = stderr.ToLowerInvariant();
        // Silinmiş videoda giriş işe yaramaz. (Gizli video bilerek dışarıda: YouTube "erişim izni verildiyse giriş yap" der.)
        if (new[] { "video unavailable", "http error 404", "has been removed", "no longer available" }.Any(t.Contains)) return false;
        return new[] { "login", "log in", "sign in", "authenticat", "cookies", "private", "rate-limit",
            "requested content is not available", "confirm your age", "age-restricted", "age restricted",
            "members-only", "members only" }.Any(t.Contains);
    }

    private async Task<FetchResult> FetchInfoOnce(DownloadRequest r, CancellationToken ct)
    {
        var result = await Execute(tools.YtDlp, CommandBuilder.InfoArguments(r, tools), _ => { }, ct);
        if (result.ExitCode != 0)
        {
            if (MayHaveImages(r) && HasNoVideo(result.Stderr)) return new FetchResult.Images();
            throw Fail(result.Stderr, r);
        }
        try
        {
            return new FetchResult.Media(MediaInfo.Parse(Encoding.UTF8.GetBytes(result.Stdout)));
        }
        catch (Exception e) when (e is not UserFacingException)
        {
            throw Fail(result.Stderr.Length == 0 ? $"Bilgi çözümlenemedi: {e.Message}" : result.Stderr, r);
        }
    }

    private async Task<IReadOnlyList<string>> DownloadOnce(DownloadRequest r, Action<DownloadProgress> progress, CancellationToken ct)
    {
        if (FolderLayout.UsesGalleryDl(r)) return await RunGalleryDl(r, [], ct);

        var paths = new List<string>();
        var started = DateTimeOffset.Now;
        ProcessResult result;
        try
        {
            result = await Execute(tools.YtDlp, CommandBuilder.YtDlpArguments(r, tools), line =>
            {
                if (ProgressParser.Parse(line) is { } p) progress(p);
                else if (IsExistingFile(line)) lock (paths) paths.Add(line);
            }, ct);
        }
        catch (UserFacingException e) when (e.Error.Kind == ErrorKind.Cancelled)
        {
            RemovePartials(FolderLayout.Root(r.Destination), started);
            throw;
        }
        List<string> found;
        lock (paths) found = [.. paths];
        if (result.ExitCode == 0)
        {
            if (found.Count == 0) throw Fail(result.Stderr.Length == 0 ? "Dosya yolu alınamadı" : result.Stderr, r);
            return found;
        }
        if (MayHaveImages(r) && HasNoVideo(result.Stderr))
            return await RunGalleryDl(r with { Format = new MediaFormat.Images() }, found, ct);
        throw Fail(result.Stderr, r);
    }

    private async Task<IReadOnlyList<string>> RunGalleryDl(DownloadRequest r, List<string> prior, CancellationToken ct)
    {
        var paths = new List<string>();
        var result = await Execute(tools.GalleryDl, CommandBuilder.GalleryDlArguments(r), line =>
        {
            var path = line.StartsWith("# ") ? line[2..] : line;
            if (IsExistingFile(path)) lock (paths) paths.Add(path);
        }, ct);
        if (result.ExitCode != 0) throw Fail(result.Stderr, r);
        List<string> files;
        lock (paths) files = [.. prior.Concat(paths).Distinct(StringComparer.OrdinalIgnoreCase)];
        if (files.Count == 0) throw Fail(result.Stderr.Length == 0 ? "gallery-dl dosya üretmedi" : result.Stderr, r);
        return files;
    }

    private static bool IsExistingFile(string line) => Path.IsPathFullyQualified(line) && File.Exists(line);

    private async Task<ProcessResult> Execute(ToolCommand tool, IReadOnlyList<string> args, Action<string> onLine, CancellationToken ct)
    {
        try
        {
            return await runner.RunAsync(tool.Executable, [.. tool.PrefixArguments, .. args], NoEnv, onLine, ct);
        }
        catch (OperationCanceledException)
        {
            throw new UserFacingException(new UserFacingError(ErrorKind.Cancelled));
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            // Araç dosyası yok ya da çalıştırılamıyor: kullanıcıya "araçları güncelle" yolu gösterilir.
            LastErrorOutput = e.Message;
            throw new UserFacingException(new UserFacingError(ErrorKind.NeedsToolUpdate));
        }
    }

    private static void EnsureDestination(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".etodo-yazma-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new UserFacingException(new UserFacingError(ErrorKind.DestinationNotWritable));
        }
    }

    private UserFacingException Fail(string stderr, DownloadRequest r)
    {
        LastErrorOutput = stderr;
        return new UserFacingException(UserFacingError.Classify(stderr, r.Browser));
    }

    /// İptalden sonra yarım kalan dosyaları siler: Etodo klasöründe, indirme başladıktan sonra değişmiş ve
    /// yarım dosya kalıbına uyanlar.
    public static void RemovePartials(string root, DateTimeOffset since)
    {
        if (!Directory.Exists(root)) return;
        var limit = since.UtcDateTime.AddSeconds(-2);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (!IsPartial(Path.GetFileName(file))) continue;
            try { if (File.GetLastWriteTimeUtc(file) >= limit) File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// `.part`, `.part-Frag3`, `.ytdl` ya da birleştirilmeyi bekleyen tek akış (`… [id].f137.mp4`).
    internal static bool IsPartial(string name) =>
        Regex.IsMatch(name, @"(\.part(-Frag\d+)?|\.ytdl|\.f\d+(-\d+)?\.\w+(\.part)?)$");

    /// Görsel gönderisi olabilen siteler: Instagram ve X.
    private static bool MayHaveImages(DownloadRequest r) => Platform.From(r.Url, r.Site) is Platform.Instagram or Platform.X;

    private static bool HasNoVideo(string stderr)
    {
        var t = stderr.ToLowerInvariant();
        return t.Contains("there is no video in this post") || t.Contains("no video formats found")
            || t.Contains("no video could be found in this tweet");
    }
}
