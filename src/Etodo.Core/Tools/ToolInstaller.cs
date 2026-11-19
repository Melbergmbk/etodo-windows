using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Etodo.Core.Processes;

namespace Etodo.Core.Tools;

/// Bir aracın tek sürümünü indirir, doğrular, açar, sağlık kontrolünden geçirir ve etkinleştirir.
/// `current`: içinde etkin sürümün adı yazan düz metin dosyası (Windows'ta sembolik bağlantı izin ister).
public sealed class ToolInstaller(string root, IHttpFetcher fetcher, IProcessRunner runner)
{
    /// SHA-256 doğrulamasından geçen sürüm klasörüne bırakılan işaret.
    public const string VerifiedMarker = ".sha256-verified";
    private static readonly Dictionary<string, string> NoEnv = [];

    public string ToolsDir => Path.Combine(root, "tools");
    public string KindDir(ToolKind k) => Path.Combine(ToolsDir, k.FolderName());
    private string CurrentFile(ToolKind k) => Path.Combine(KindDir(k), "current");

    public string? CurrentVersion(ToolKind k)
    {
        try
        {
            var v = File.ReadAllText(CurrentFile(k)).Trim();
            return ReleaseSources.IsSafeVersion(v) ? v : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// `current` dışında saklanan sürüm (en fazla bir tane kalır).
    public string? KeptVersion(ToolKind k)
    {
        if (!Directory.Exists(KindDir(k))) return null;
        var current = CurrentVersion(k);
        return Directory.GetDirectories(KindDir(k)).Select(Path.GetFileName)
            .Where(n => n is not null && !n.StartsWith('.') && n != current).Order(StringComparer.Ordinal).LastOrDefault();
    }

    public bool IsVerified(ToolKind k, string version) => File.Exists(Path.Combine(KindDir(k), version, VerifiedMarker));

    /// Sürümü hazırlar ama etkinleştirmez. `true`: `Commit` ile etkinleştirilmeli; `false`: zaten güncel.
    /// `extraCheck` hata fırlatırsa kurulum iptal olur.
    public async Task<bool> PrepareAsync(ToolKind kind, ReleaseSpec spec, Action<double> progress,
        Func<string, Task>? extraCheck, CancellationToken ct)
    {
        if (!ReleaseSources.IsSafeVersion(spec.Version)) throw new ToolException(ToolError.UnsafeRelease, spec.Version);
        if (CurrentVersion(kind) == spec.Version) return false;
        var versionDir = Path.Combine(KindDir(kind), spec.Version);

        // Saklanan önceki sürüme dönülüyorsa klasörü silmeden sağlığına bak.
        if (Directory.Exists(versionDir))
        {
            try { await CheckAsync(kind, versionDir, extraCheck, ct); return true; }
            catch (Exception e) when (e is not OperationCanceledException) { TryDelete(versionDir); }
        }

        var staging = Path.Combine(ToolsDir, $".staging-{Guid.NewGuid():N}");
        var output = Path.Combine(staging, "out");
        Directory.CreateDirectory(output);
        try
        {
            for (var i = 0; i < spec.Artifacts.Count; i++)
            {
                var a = spec.Artifacts[i];
                var file = Path.Combine(staging, $"dl{i}");
                var index = i;
                await fetcher.DownloadAsync(a.Url, file, p => progress((index + p) / spec.Artifacts.Count), ct);
                await VerifyAsync(file, a, ct);
                Unpack(a.Unpack, file, output);
            }
            var content = spec.Artifacts[0].Unpack == UnpackKind.TarGzPython ? Path.Combine(output, "python") : output;
            if (!Directory.Exists(content)) throw new ToolException(ToolError.UnpackFailed, "python klasörü yok");
            File.WriteAllBytes(Path.Combine(content, VerifiedMarker), []);
            Directory.CreateDirectory(KindDir(kind));
            Directory.Move(content, versionDir);
        }
        finally { TryDelete(staging); }

        try { await CheckAsync(kind, versionDir, extraCheck, ct); }
        catch { TryDelete(versionDir); throw; }
        return true;
    }

    public async Task CheckAsync(ToolKind kind, string versionDir, Func<string, Task>? extra, CancellationToken ct)
    {
        foreach (var rel in kind.Executables())
        {
            var exe = Path.Combine(versionDir, rel);
            if (!File.Exists(exe) || !await HealthyAsync(exe, kind.HealthArguments(), ct))
                throw new ToolException(ToolError.HealthCheckFailed, rel);
        }
        if (extra is not null) await extra(versionDir);
    }

    /// Eşzamanlı: `current`'ı çevirir, eskileri budar.
    public void Commit(ToolKind kind, string version)
    {
        var previous = CurrentVersion(kind);
        var tmp = Path.Combine(KindDir(kind), $".current-{Guid.NewGuid():N}");
        File.WriteAllText(tmp, version);
        File.Move(tmp, CurrentFile(kind), overwrite: true);
        Prune(kind, previous is null ? [version] : [version, previous]);
    }

    public void Prune(ToolKind kind, IEnumerable<string> keep)
    {
        if (!Directory.Exists(KindDir(kind))) return;
        var keepSet = keep.ToHashSet();
        foreach (var path in Directory.EnumerateFileSystemEntries(KindDir(kind)).ToList())
        {
            var name = Path.GetFileName(path);
            if (name == "current" || keepSet.Contains(name)) continue;
            TryDelete(path);
        }
    }

    /// `<araç> --version` 30 sn içinde 0 ile çıkmalı.
    private async Task<bool> HealthyAsync(string exe, IReadOnlyList<string> args, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try { return (await runner.RunAsync(exe, args, NoEnv, _ => { }, timeout.Token)).ExitCode == 0; }
        catch (Exception) when (!ct.IsCancellationRequested) { return false; }
    }

    private async Task VerifyAsync(string file, Artifact a, CancellationToken ct)
    {
        var text = Encoding.UTF8.GetString(await fetcher.GetBytesAsync(a.ChecksumUrl, ct));
        var lines = text.Split('\n').Select(l => l.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(p => p.Length > 0);
        // Tek dosyalık sağlama: deno Windows'ta PowerShell biçimi kullanıyor ("Hash : ABC…"); ilk 64 haneli özet alınır.
        var expected = a.Entry is null
            ? lines.SelectMany(p => p).FirstOrDefault(t => Regex.IsMatch(t, "^[0-9A-Fa-f]{64}$"))?.ToLowerInvariant()
            : lines.FirstOrDefault(p => p.Length >= 2 && p[1].TrimStart('*') == a.Entry)?[0].ToLowerInvariant();
        if (expected is null || !Regex.IsMatch(expected, "^[0-9a-f]{64}$"))
            throw new ToolException(ToolError.ChecksumMissing, a.Entry ?? a.ChecksumUrl.AbsoluteUri);
        string actual;
        await using (var s = File.OpenRead(file)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(s, ct));
        if (actual != expected) throw new ToolException(ToolError.ChecksumMismatch, Path.GetFileName(a.Url.LocalPath));
    }

    private static void Unpack(UnpackKind kind, string file, string output)
    {
        try
        {
            if (kind == UnpackKind.TarGzPython) UnpackTarGz(file, output);
            else UnpackZip(file, output, flattenFfmpegBin: kind == UnpackKind.ZipFfmpegBin);
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            throw new ToolException(ToolError.UnpackFailed, e.Message);
        }
    }

    /// Açılan her girişin hedefi çıkış klasörü içinde olmalı.
    private static string Inside(string output, string relative)
    {
        var baseDir = Path.GetFullPath(output) + Path.DirectorySeparatorChar;
        if (Path.IsPathRooted(relative)) throw new ToolException(ToolError.UnsafeRelease, relative);
        var full = Path.GetFullPath(Path.Combine(baseDir, relative));
        if (!full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) && full + Path.DirectorySeparatorChar != baseDir)
            throw new ToolException(ToolError.UnsafeRelease, relative);
        return full;
    }

    private static readonly Regex FfmpegBin = new(@"^[^/\\]+[/\\]bin[/\\]([^/\\]+)$");

    private static void UnpackZip(string file, string output, bool flattenFfmpegBin)
    {
        using var zip = ZipFile.OpenRead(file);
        // Önce hepsi denetlenir: dışarı kaçan tek giriş varsa hiçbir şey açılmaz.
        foreach (var e in zip.Entries) Inside(output, e.FullName);
        foreach (var e in zip.Entries)
        {
            string dest;
            if (flattenFfmpegBin)
            {
                var m = FfmpegBin.Match(e.FullName);
                if (!m.Success) continue;
                dest = Inside(output, m.Groups[1].Value);
            }
            else dest = Inside(output, e.FullName);
            if (e.FullName.EndsWith('/') || e.FullName.EndsWith('\\')) { Directory.CreateDirectory(dest); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            e.ExtractToFile(dest, overwrite: true);
        }
    }

    private static void UnpackTarGz(string file, string output)
    {
        using (var fs = File.OpenRead(file))
        using (var gz = new GZipStream(fs, CompressionMode.Decompress))
        using (var tar = new TarReader(gz))
        {
            while (tar.GetNextEntry() is { } e)
            {
                var dest = Inside(output, e.Name);
                if (e.EntryType == TarEntryType.SymbolicLink)
                {
                    if (Path.IsPathRooted(e.LinkName)) throw new ToolException(ToolError.UnsafeRelease, e.LinkName);
                    Inside(output, Path.GetRelativePath(output, Path.Combine(Path.GetDirectoryName(dest)!, e.LinkName)));
                }
                else if (e.EntryType == TarEntryType.HardLink)
                    Inside(output, e.LinkName);
            }
        }
        using var again = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
        TarFile.ExtractToDirectory(again, output, overwriteFiles: true);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
            else File.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
