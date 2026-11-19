using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Etodo.Core.Processes;

namespace Etodo.Core.Tests.Fakes;

/// Sahte araç yayınları (GitHub API yanıtı + arşiv + sağlama toplamı).
public static class ReleaseFixtures
{
    public const string DenoApi = "https://api.github.com/repos/denoland/deno/releases/latest";
    public const string PythonApi = "https://api.github.com/repos/astral-sh/python-build-standalone/releases/latest";
    public const string FfmpegApi = "https://api.github.com/repos/BtbN/FFmpeg-Builds/releases?per_page=10";
    public static string DenoUrl(string version) => $"https://dl.test/deno/{version}/deno.zip";

    public static string Sha(byte[] d) => Convert.ToHexStringLower(SHA256.HashData(d));

    public static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in entries)
            {
                using var w = new StreamWriter(zip.CreateEntry(name).Open());
                w.Write(content);
            }
        return ms.ToArray();
    }

    /// Dosyalar ve sembolik bağlantılar (ad, hedef) içeren .tar.gz.
    public static byte[] TarGz((string Name, string Content)[] files, (string Name, string Target)[]? links = null)
    {
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(gz))
        {
            foreach (var (name, content) in files)
                tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content)) });
            foreach (var (name, target) in links ?? [])
                tar.WriteEntry(new PaxTarEntry(TarEntryType.SymbolicLink, name) { LinkName = target });
        }
        return ms.ToArray();
    }

    public static void PublishDeno(FakeFetcher f, string version, string? sumOverride = null, params (string Name, string Content)[] extra)
    {
        var data = Zip([("deno.exe", $"binary-{version}"), .. extra]);
        f.Set(DenoApi, $$"""
        {"tag_name":"{{version}}","assets":[
         {"name":"deno-x86_64-pc-windows-msvc.zip","browser_download_url":"{{DenoUrl(version)}}"},
         {"name":"deno-x86_64-pc-windows-msvc.zip.sha256sum","browser_download_url":"{{DenoUrl(version)}}.sha256sum"},
         {"name":"deno-aarch64-apple-darwin.zip","browser_download_url":"https://dl.test/mac.zip"}]}
        """);
        f.Set(DenoUrl(version), data);
        f.Set(DenoUrl(version) + ".sha256sum", $"{sumOverride ?? Sha(data)}  deno-x86_64-pc-windows-msvc.zip\n");
    }

    public static void PublishPython(FakeFetcher f, string version, byte[] archive)
    {
        var win = $"cpython-{version}-x86_64-pc-windows-msvc-install_only.tar.gz";
        var mac = $"cpython-{version}-aarch64-apple-darwin-install_only.tar.gz";
        f.Set(PythonApi, $$"""
        {"tag_name":"20261110","assets":[
         {"name":"{{mac}}","browser_download_url":"https://dl.test/py/{{mac}}"},
         {"name":"{{win}}","browser_download_url":"https://dl.test/py/{{win}}"},
         {"name":"SHA256SUMS","browser_download_url":"https://dl.test/py/SHA256SUMS"}]}
        """);
        f.Set($"https://dl.test/py/{win}", archive);
        f.Set("https://dl.test/py/SHA256SUMS", $"{new string('b', 64)}  {mac}\n{Sha(archive)}  {win}\n");
    }

    /// `<exe> --version` (ffmpeg için `-version`) başarılı; yolunda `failingVersion` geçen sürümde başarısız.
    public static FakeRunner HealthRunner(string? failingVersion = null) => new(
        new FakeRunner.Script((exe, args) =>
                exe.EndsWith(".exe") && args.Count == 1 && args[0] is "--version" or "-version"
                && (failingVersion is null || !exe.Contains(Path.DirectorySeparatorChar + failingVersion + Path.DirectorySeparatorChar)),
            new ProcessResult(0, "ok\n", "")));
}
