using Etodo.Core.Tools;

namespace Etodo.Core.Tests.Tools;

public class ToolKindTests
{
    [Fact]
    public void InstallOrderPutsPipToolsAfterPython() =>
        Assert.Equal([ToolKind.Python, ToolKind.YtDlp, ToolKind.GalleryDl, ToolKind.Ffmpeg, ToolKind.Deno], Enum.GetValues<ToolKind>());

    [Theory]
    [InlineData(ToolKind.Python, "Python", "github.com/astral-sh", "python")]
    [InlineData(ToolKind.YtDlp, "yt-dlp", "PyPI (pip)", "ytdlp")]
    [InlineData(ToolKind.GalleryDl, "gallery-dl", "PyPI (pip)", "galleryDL")]
    [InlineData(ToolKind.Ffmpeg, "ffmpeg", "github.com/BtbN", "ffmpeg")]
    [InlineData(ToolKind.Deno, "deno", "github.com/denoland", "deno")]
    public void Names(ToolKind k, string display, string source, string folder)
    {
        Assert.Equal(display, k.DisplayName());
        Assert.Equal(source, k.Source());
        Assert.Equal(folder, k.FolderName());
    }

    [Fact]
    public void PipTools()
    {
        Assert.Equal([ToolKind.YtDlp, ToolKind.GalleryDl], Enum.GetValues<ToolKind>().Where(k => k.IsPip()));
        Assert.Equal("yt-dlp[default,curl-cffi]", ToolKind.YtDlp.PipRequirement());
        Assert.Equal("gallery-dl", ToolKind.GalleryDl.PipRequirement());
        Assert.Equal("yt-dlp", ToolKind.YtDlp.PipPackage());
        Assert.Equal("yt_dlp", ToolKind.YtDlp.PythonModule());
        Assert.Equal("gallery_dl", ToolKind.GalleryDl.PythonModule());
    }

    [Fact]
    public void ExecutablesAndHealth()
    {
        Assert.Equal(["python.exe"], ToolKind.Python.Executables());
        Assert.Equal(["ffmpeg.exe", "ffprobe.exe"], ToolKind.Ffmpeg.Executables());
        Assert.Equal(["deno.exe"], ToolKind.Deno.Executables());
        Assert.Empty(ToolKind.YtDlp.Executables());
        Assert.Equal(["-version"], ToolKind.Ffmpeg.HealthArguments());
        Assert.Equal(["--version"], ToolKind.Deno.HealthArguments());
    }

    [Theory]
    [InlineData("v2.5.1", true)]
    [InlineData("3.12.16+20261110", true)]
    [InlineData("..", false)]
    [InlineData("a/b", false)]
    [InlineData(@"a\b", false)]
    [InlineData("current", false)]
    [InlineData(".", false)]
    [InlineData(".hidden", false)]
    [InlineData("", false)]
    public void SafeVersion(string v, bool safe) => Assert.Equal(safe, ReleaseSources.IsSafeVersion(v));
}
