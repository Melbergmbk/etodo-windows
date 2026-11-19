using System.Net;
using Etodo.Core.Processes;
using Etodo.Core.Tests.Fakes;
using Etodo.Core.Tools;
using static Etodo.Core.Tests.Fakes.ReleaseFixtures;

namespace Etodo.Core.Tests.Tools;

public class ToolInstallerTests
{
    private static string TempRoot()
    {
        var d = Path.Combine(Path.GetTempPath(), $"etodo-tools-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return d;
    }

    private static List<string> VersionDirs(ToolInstaller i, ToolKind k) =>
        Directory.Exists(i.KindDir(k)) ? [.. Directory.GetDirectories(i.KindDir(k)).Select(d => Path.GetFileName(d)).Order()] : [];

    /// Yöneticinin yapacağı gibi: çöz, hazırla, gerekiyorsa etkinleştir.
    private static async Task<bool> Install(ToolInstaller i, ToolKind k, IHttpFetcher f, Func<string, Task>? extra = null)
    {
        var spec = await k.ResolveAsync(f, default);
        if (!await i.PrepareAsync(k, spec, _ => { }, extra, default)) return false;
        i.Commit(k, spec.Version);
        return true;
    }

    private static async Task<ToolError> ErrorOf(Func<Task> act) => (await Assert.ThrowsAsync<ToolException>(act)).Error;

    [Fact]
    public async Task ChecksumMismatchInstallsNothing()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1", sumOverride: new string('a', 64));
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.Equal(ToolError.ChecksumMismatch, await ErrorOf(() => Install(i, ToolKind.Deno, f)));
        Assert.Empty(VersionDirs(i, ToolKind.Deno));
        Assert.Null(i.CurrentVersion(ToolKind.Deno));
    }

    [Fact]
    public async Task MissingChecksumEntryInstallsNothing()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1");
        f.Set(DenoUrl("v1") + ".sha256sum", "\n");
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.Equal(ToolError.ChecksumMissing, await ErrorOf(() => Install(i, ToolKind.Deno, f)));
        Assert.Empty(VersionDirs(i, ToolKind.Deno));
    }

    /// deno'nun Windows sağlama dosyası PowerShell `Get-FileHash` çıktısı: CRLF, büyük harfli özet, "Hash :" satırı.
    [Fact]
    public async Task DenoPowerShellChecksumFormatIsAccepted()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var data = await f.GetBytesAsync(new Uri(DenoUrl("v1")), default);
        f.Set(DenoUrl("v1") + ".sha256sum",
            $"\r\nAlgorithm : SHA256\r\nHash      : {Sha(data).ToUpperInvariant()}\r\nPath      : C:\\a\\deno\\deno\\target\\release\\deno-x86_64-pc-windows-msvc.zip\r\n\r\n");
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Deno, f));
        Assert.Equal("v1", i.CurrentVersion(ToolKind.Deno));
    }

    [Fact]
    public async Task InstallsVerifiesAndPointsCurrent()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Deno, f));
        Assert.Equal("v1", i.CurrentVersion(ToolKind.Deno));
        Assert.True(i.IsVerified(ToolKind.Deno, "v1"));
        Assert.Equal("binary-v1", File.ReadAllText(Path.Combine(i.KindDir(ToolKind.Deno), "v1", "deno.exe")));
        Assert.EndsWith(Path.Combine("tools", "deno"), i.KindDir(ToolKind.Deno));
    }

    [Fact]
    public async Task CurrentPointerIsAPlainFile()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        await Install(i, ToolKind.Deno, f);
        var current = Path.Combine(i.KindDir(ToolKind.Deno), "current");
        Assert.True(File.Exists(current));
        Assert.Null(new FileInfo(current).LinkTarget);
        Assert.Equal("v1", File.ReadAllText(current).Trim());
        Assert.Equal(["current"], Directory.GetFiles(i.KindDir(ToolKind.Deno)).Select(Path.GetFileName));
    }

    [Fact]
    public async Task FailedHealthCheckKeepsOldVersion()
    {
        var f = new FakeFetcher();
        var i = new ToolInstaller(TempRoot(), f, HealthRunner(failingVersion: "v2"));
        PublishDeno(f, "v1");
        Assert.True(await Install(i, ToolKind.Deno, f));
        PublishDeno(f, "v2");
        Assert.Equal(ToolError.HealthCheckFailed, await ErrorOf(() => Install(i, ToolKind.Deno, f)));
        Assert.Equal("v1", i.CurrentVersion(ToolKind.Deno));
        Assert.Equal(["v1"], VersionDirs(i, ToolKind.Deno));
    }

    [Fact]
    public async Task FailedExtraCheckKeepsOldVersion()
    {
        var f = new FakeFetcher();
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        PublishDeno(f, "v1");
        await Install(i, ToolKind.Deno, f);
        PublishDeno(f, "v2");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Install(i, ToolKind.Deno, f, _ => throw new InvalidOperationException("pip")));
        Assert.Equal("v1", i.CurrentVersion(ToolKind.Deno));
        Assert.Equal(["v1"], VersionDirs(i, ToolKind.Deno));
    }

    [Fact]
    public async Task OnlyTwoVersionFoldersRemain()
    {
        var f = new FakeFetcher();
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        foreach (var v in new[] { "v1", "v2", "v3" })
        {
            PublishDeno(f, v);
            Assert.True(await Install(i, ToolKind.Deno, f));
        }
        Assert.Equal(["v2", "v3"], VersionDirs(i, ToolKind.Deno));
        Assert.Equal("v3", i.CurrentVersion(ToolKind.Deno));
        Assert.Equal("v2", i.KeptVersion(ToolKind.Deno));
    }

    [Fact]
    public async Task SameVersionIsNotReinstalled()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1");
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Deno, f));
        Assert.False(await Install(i, ToolKind.Deno, f));
    }

    [Fact]
    public async Task StagingIsCleanedUp()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1", sumOverride: new string('a', 64));
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        await Assert.ThrowsAsync<ToolException>(() => Install(i, ToolKind.Deno, f));
        Assert.Empty(Directory.GetDirectories(i.ToolsDir, ".staging-*"));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("current")]
    [InlineData(".")]
    [InlineData(".hidden")]
    public async Task UnsafeVersionIsRejected(string tag)
    {
        var f = new FakeFetcher();
        f.Set(DenoApi, $$"""
        {"tag_name":"{{tag}}","assets":[
         {"name":"deno-x86_64-pc-windows-msvc.zip","browser_download_url":"https://dl.test/x/deno.zip"},
         {"name":"deno-x86_64-pc-windows-msvc.zip.sha256sum","browser_download_url":"https://dl.test/x/deno.zip.sha256sum"}]}
        """);
        Assert.Equal(ToolError.UnsafeRelease, await ErrorOf(() => ToolKind.Deno.ResolveAsync(f, default)));
    }

    [Fact]
    public async Task NonHttpsDownloadIsRejected()
    {
        var f = new FakeFetcher();
        f.Set(DenoApi, """
        {"tag_name":"v1","assets":[
         {"name":"deno-x86_64-pc-windows-msvc.zip","browser_download_url":"http://dl.test/x/deno.zip"},
         {"name":"deno-x86_64-pc-windows-msvc.zip.sha256sum","browser_download_url":"https://dl.test/x/deno.zip.sha256sum"}]}
        """);
        Assert.Equal(ToolError.UnsafeRelease, await ErrorOf(() => ToolKind.Deno.ResolveAsync(f, default)));
    }

    [Fact]
    public async Task MissingAssetIsReported()
    {
        var f = new FakeFetcher();
        f.Set(DenoApi, """{"tag_name":"v1","assets":[]}""");
        Assert.Equal(ToolError.AssetNotFound, await ErrorOf(() => ToolKind.Deno.ResolveAsync(f, default)));
    }

    [Fact]
    public async Task PipToolsHaveNoRelease() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => ToolKind.YtDlp.ResolveAsync(new FakeFetcher(), default));

    [Fact]
    public async Task EscapingZipEntryIsRejected()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1", null, ("../../evil.exe", "x"));
        var root = TempRoot();
        var i = new ToolInstaller(root, f, HealthRunner());
        Assert.Equal(ToolError.UnsafeRelease, await ErrorOf(() => Install(i, ToolKind.Deno, f)));
        Assert.Empty(VersionDirs(i, ToolKind.Deno));
        Assert.Empty(Directory.GetFiles(root, "evil.exe", SearchOption.AllDirectories));
        Assert.False(File.Exists(Path.Combine(i.ToolsDir, "evil.exe")));
    }

    [Fact]
    public async Task NestedZipEntryInsideIsAccepted()
    {
        var f = new FakeFetcher();
        PublishDeno(f, "v1", null, ("lib/readme.txt", "ok"));
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Deno, f));
        Assert.True(File.Exists(Path.Combine(i.KindDir(ToolKind.Deno), "v1", "lib", "readme.txt")));
    }

    [Fact]
    public async Task PythonAssetForWindowsIsChosen()
    {
        var f = new FakeFetcher();
        PublishPython(f, "3.12.16+20261110", TarGz([("python/python.exe", "py")]));
        var spec = await ToolKind.Python.ResolveAsync(f, default);
        Assert.Equal("3.12.16+20261110", spec.Version);
        var a = Assert.Single(spec.Artifacts);
        Assert.Contains("x86_64-pc-windows-msvc", a.Url.AbsoluteUri);
        Assert.Equal(ChecksumKind.Sums, a.Checksum);
        Assert.Equal(UnpackKind.TarGzPython, a.Unpack);

        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Python, f));
        Assert.Equal("py", File.ReadAllText(Path.Combine(i.KindDir(ToolKind.Python), "3.12.16+20261110", "python.exe")));
    }

    [Fact]
    public async Task EscapingSymlinkInTarIsRejected()
    {
        var f = new FakeFetcher();
        PublishPython(f, "3.12.16+1", TarGz([("python/python.exe", "py")], [("python/evil", "../../../../etc"), ("python/abs", "/etc")]));
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.Equal(ToolError.UnsafeRelease, await ErrorOf(() => Install(i, ToolKind.Python, f)));
        Assert.Empty(VersionDirs(i, ToolKind.Python));
    }

    [Fact]
    public async Task EscapingTarEntryIsRejected()
    {
        var f = new FakeFetcher();
        PublishPython(f, "3.12.16+1", TarGz([("python/python.exe", "py"), ("../evil.exe", "x")]));
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.Equal(ToolError.UnsafeRelease, await ErrorOf(() => Install(i, ToolKind.Python, f)));
        Assert.False(File.Exists(Path.Combine(i.ToolsDir, "evil.exe")));
    }

    // Windows'ta sembolik bağlantı açmak yönetici izni ister; içeride kalan bağlantı Python arşivinde de yok.
    [UnixFact]
    public async Task InternalSymlinkInTarIsAccepted()
    {
        var f = new FakeFetcher();
        PublishPython(f, "3.12.16+1", TarGz([("python/python.exe", "py")], [("python/alias", "python.exe")]));
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Python, f));
    }

    [Fact]
    public async Task RollingBackToKeptPreviousVersionSurvives()
    {
        var f = new FakeFetcher();
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        PublishDeno(f, "v1"); await Install(i, ToolKind.Deno, f);
        PublishDeno(f, "v2"); await Install(i, ToolKind.Deno, f);
        var marker = Path.Combine(i.KindDir(ToolKind.Deno), "v1", "marker");
        File.WriteAllText(marker, "m");
        PublishDeno(f, "v1");
        Assert.True(await Install(i, ToolKind.Deno, f));
        Assert.Equal("v1", i.CurrentVersion(ToolKind.Deno));
        Assert.True(File.Exists(marker));
        Assert.Equal(["v1", "v2"], VersionDirs(i, ToolKind.Deno));
    }

    [Fact]
    public async Task CorruptCurrentPointerIsIgnored()
    {
        var i = new ToolInstaller(TempRoot(), new FakeFetcher(), HealthRunner());
        Directory.CreateDirectory(i.KindDir(ToolKind.Deno));
        File.WriteAllText(Path.Combine(i.KindDir(ToolKind.Deno), "current"), "..\\..\\x");
        Assert.Null(i.CurrentVersion(ToolKind.Deno));
        await Task.CompletedTask;
    }

    private static void PublishFfmpegList(FakeFetcher f, params (string Tag, string[] Assets)[] releases)
    {
        var json = string.Join(",", releases.Select(r =>
            $$"""{"tag_name":"{{r.Tag}}","assets":[{{string.Join(",", r.Assets.Select(a => $$"""{"name":"{{a}}","browser_download_url":"https://dl.test/ff/{{r.Tag}}/{{a}}"}"""))}}]}"""));
        f.Set(FfmpegApi, $"[{json}]");
    }

    [Fact]
    public async Task FfmpegVersionIgnoresDailyBuildSuffix()
    {
        var f = new FakeFetcher();
        PublishFfmpegList(f, ("autobuild-2026-11-18-12-58",
            ["ffmpeg-n8.1.3-36-ge22a4510c9-win64-gpl-8.1.zip", "ffmpeg-n9.0.2-58-g8c7ef49002-win64-gpl-9.0.zip", "checksums.sha256"]));
        var spec = await ToolKind.Ffmpeg.ResolveAsync(f, default);
        Assert.Equal("9.0.2", spec.Version);
        var a = Assert.Single(spec.Artifacts);
        Assert.EndsWith("ffmpeg-n9.0.2-58-g8c7ef49002-win64-gpl-9.0.zip", a.Url.AbsoluteUri);
        Assert.Equal("ffmpeg-n9.0.2-58-g8c7ef49002-win64-gpl-9.0.zip", a.Entry);
        Assert.EndsWith("autobuild-2026-11-18-12-58/checksums.sha256", a.ChecksumUrl.AbsoluteUri);
        Assert.Equal(UnpackKind.ZipFfmpegBin, a.Unpack);
    }

    [Fact]
    public async Task FfmpegSkipsSharedAndNonAutobuild()
    {
        var f = new FakeFetcher();
        PublishFfmpegList(f,
            ("latest", ["ffmpeg-n9.1-win64-gpl-9.1.zip", "checksums.sha256"]),
            ("autobuild-2026-11-18-12-58", ["ffmpeg-n9.0.2-win64-gpl-shared-9.0.zip", "ffmpeg-n9.0-win64-gpl-9.0.zip", "checksums.sha256"]),
            ("autobuild-2026-11-17-12-58", ["ffmpeg-n9.0.5-win64-gpl-9.0.zip", "checksums.sha256"]));
        var spec = await ToolKind.Ffmpeg.ResolveAsync(f, default);
        Assert.Equal("9.0", spec.Version);
        Assert.Contains("autobuild-2026-11-18-12-58", spec.Artifacts[0].Url.AbsoluteUri);
    }

    [Fact]
    public async Task FfmpegZipBinIsFlattened()
    {
        var f = new FakeFetcher();
        const string name = "ffmpeg-n9.0.2-58-g8c7ef49002-win64-gpl-9.0.zip";
        PublishFfmpegList(f, ("autobuild-1", [name, "checksums.sha256"]));
        var zip = Zip(("ffmpeg-n9.0.2-win64-gpl-9.0/bin/ffmpeg.exe", "ff"), ("ffmpeg-n9.0.2-win64-gpl-9.0/bin/ffprobe.exe", "fp"),
            ("ffmpeg-n9.0.2-win64-gpl-9.0/doc/readme.txt", "doc"));
        f.Set($"https://dl.test/ff/autobuild-1/{name}", zip);
        f.Set("https://dl.test/ff/autobuild-1/checksums.sha256", $"{new string('c', 64)}  other.zip\n{Sha(zip)}  {name}\n");
        var i = new ToolInstaller(TempRoot(), f, HealthRunner());
        Assert.True(await Install(i, ToolKind.Ffmpeg, f));
        var dir = Path.Combine(i.KindDir(ToolKind.Ffmpeg), "9.0.2");
        Assert.Equal("ff", File.ReadAllText(Path.Combine(dir, "ffmpeg.exe")));
        Assert.Equal("fp", File.ReadAllText(Path.Combine(dir, "ffprobe.exe")));
        Assert.Empty(Directory.GetDirectories(dir));
    }

    [Fact]
    public async Task HttpFetcherReportsStatus()
    {
        var fetcher = new HttpFetcher(new StatusHandler(HttpStatusCode.TooManyRequests));
        var e = await Assert.ThrowsAsync<FetchException>(() => fetcher.GetBytesAsync(new Uri("https://api.github.com/x"), default));
        Assert.Equal(429, e.Status);
    }

    private sealed class StatusHandler(HttpStatusCode code) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(code));
    }
}
