using Etodo.Core;
using Etodo.Core.Tools;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class SettingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 15, 0, 0, TimeSpan.FromHours(3));

    private static async Task<(Kit, SettingsViewModel)> Settings(Action<Etodo.Presentation.Tests.Fakes.FakeToolManager>? tools = null)
    {
        var k = await Ready(tools: tools, now: () => Now);
        var s = new SettingsViewModel(k.Model, k.Tools, k.Platform, Path.Combine(Path.GetTempPath(), $"etodo-root-{Guid.NewGuid():N}")) { Now = () => Now };
        s.Refresh();
        return (k, s);
    }

    [Fact]
    public async Task DetachStopsFollowingMain()
    {
        var (k, s) = await Settings();
        var raised = new List<string?>();
        s.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        s.Detach();
        k.Model.Browser = Browser.Brave;
        Assert.Empty(raised);
    }

    [Fact]
    public async Task ChromiumShowsNote()
    {
        var (_, s) = await Settings();
        s.Browser = Browser.Edge;
        Assert.Equal("Windows'ta Chrome, Edge ve Brave giriş bilgilerini kilitliyor; Instagram gibi giriş isteyen bağlantılar çalışmayabilir. Instagram için Firefox'ta giriş yapıp burada Firefox'u seç.", s.BrowserNote);
    }

    [Fact]
    public async Task FirefoxHasNoNote()
    {
        var (_, s) = await Settings();
        Assert.Equal(Browser.Firefox, s.Browser);
        Assert.Null(s.BrowserNote);
        Assert.Equal([Browser.Firefox, Browser.Chrome, Browser.Edge, Browser.Brave], s.Browsers);
    }

    [Fact]
    public async Task BrowserSharedWithMain()
    {
        var (k, s) = await Settings();
        s.Browser = Browser.Brave;
        Assert.Equal(Browser.Brave, k.Model.Browser);
        Assert.Equal(Browser.Brave, k.Store.Settings.Browser);
    }

    [Fact]
    public async Task RowsShowVersionsAndSource()
    {
        var (_, s) = await Settings(t => t.Statuses =
        [
            new(ToolKind.Python, "3.12.16+20261110", true, "github.com/astral-sh", true, true),
            new(ToolKind.YtDlp, "2026.10.26", true, "PyPI (pip)", true, false),
            new(ToolKind.GalleryDl, null, false, "PyPI (pip)", false, false),
            new(ToolKind.Ffmpeg, "9.0.2", true, "github.com/BtbN", true, false),
            new(ToolKind.Deno, "v2.9.8", true, "github.com/denoland", false, false),
        ]);
        Assert.Equal([ToolKind.YtDlp, ToolKind.GalleryDl, ToolKind.Python, ToolKind.Ffmpeg, ToolKind.Deno], s.Tools.Select(t => t.Kind));
        var py = s.Tools[2];
        Assert.Equal("3.12.16", py.Version);
        Assert.Equal("yt-dlp ve gallery-dl'in çalışma ortamı", py.Purpose);
        Assert.Equal("Kaynak: github.com/astral-sh", py.SourceText);
        Assert.Equal([new ToolCheck("SHA-256 doğrulandı", true), new ToolCheck("Dosyalar yerinde", true)], py.Checks);
        Assert.Equal("ffmpeg / ffprobe", s.Tools[3].Title);
        Assert.Equal("2.9.8", s.Tools[4].Version);
        Assert.Equal([new ToolCheck("Doğrulama kaydı yok", false), new ToolCheck("Dosyalar yerinde", true)], s.Tools[4].Checks);
        Assert.Equal([new ToolCheck("Sağlık kontrolü", true)], s.Tools[0].Checks);
        Assert.Equal("—", s.Tools[1].Version);
        Assert.Equal([new ToolCheck("Kurulu değil", false)], s.Tools[1].Checks);
        Assert.Equal(new ToolSummary(SummaryTone.Warning, "Bazı araçlar kurulu değil.", "\"Şimdi güncelle\" ile kurulabilir."), s.Summary);
    }

    [Fact]
    public async Task SummaryWhenAllGood()
    {
        var (_, s) = await Settings(t => t.LastCheckValue = Now.AddHours(-1));
        Assert.Equal(new ToolSummary(SummaryTone.Good, "Her şey güncel ve doğrulanmış.", "Son kontrol: bugün 14:00"), s.Summary);
    }

    [Fact]
    public async Task SummaryWithoutCheckAndUnverified()
    {
        var (k, s) = await Settings(t => t.LastCheckValue = null);
        // Hiç kontrol yapılmamışsa açılışta arka planda güncelleme başlar; bitmesi beklenir.
        await WaitFor(() => !k.Model.IsUpdatingTools && k.Tools.UpdateCalls == 1);
        s.Refresh();
        Assert.Equal(new ToolSummary(SummaryTone.Good, "Her şey hazır ve doğrulanmış.", null), s.Summary);
        k.Tools.Statuses = [.. k.Tools.Statuses.Select(x => x.Kind == ToolKind.Deno ? x with { Verified = false } : x)];
        s.Refresh();
        Assert.Equal(new ToolSummary(SummaryTone.Warning, "Bazı araçların doğrulama kaydı yok.", "Araç bir sonraki sürümüne güncellendiğinde doğrulanır."), s.Summary);
    }

    [Fact]
    public void RelativeTimes()
    {
        Assert.Equal("bugün 14:20", SettingsViewModel.RelativeTime(Now.AddMinutes(-40), Now));
        Assert.Equal("dün 09:05", SettingsViewModel.RelativeTime(new DateTimeOffset(2026, 11, 19, 9, 5, 0, Now.Offset), Now));
        Assert.Equal("16 Kasım 14:20", SettingsViewModel.RelativeTime(new DateTimeOffset(2026, 11, 16, 14, 20, 0, Now.Offset), Now));
    }

    [Fact]
    public async Task UpdateNowBusyFlagAndRefresh()
    {
        var gate = new TaskCompletionSource<IReadOnlyList<ToolKind>>();
        var (k, s) = await Settings();
        k.Tools.Update = _ => gate.Task;
        var first = s.UpdateNowAsync();
        await WaitFor(() => s.IsBusy);
        Assert.Equal(new ToolSummary(SummaryTone.Busy, "Güncellemeler denetleniyor…", null), s.Summary);
        await s.UpdateNowAsync();
        await WaitFor(() => k.Tools.UpdateCalls == 1);
        await Task.Delay(50);
        Assert.Equal(1, k.Tools.UpdateCalls);
        k.Tools.Statuses = [.. k.Tools.Statuses.Select(x => x with { InstalledVersion = "2.0" })];
        gate.SetResult([ToolKind.YtDlp]);
        await first;
        Assert.False(s.IsBusy);
        Assert.Equal("2.0", s.Tools[0].Version);
        Assert.Null(k.Model.Toast);
    }

    [Fact]
    public async Task RollbackRunsAndRefreshes()
    {
        var gate = new TaskCompletionSource();
        var (k, s) = await Settings();
        var asked = new List<ToolKind>();
        k.Tools.Rollback = async (kind, _) => { asked.Add(kind); await gate.Task; };
        var run = s.RollbackAsync(ToolKind.YtDlp);
        await WaitFor(() => s.RollingBack == ToolKind.YtDlp);
        Assert.Equal(new ToolSummary(SummaryTone.Busy, "yt-dlp önceki sürüme dönülüyor…", "Süren bir indirme varsa bitmesi bekleniyor."), s.Summary);
        gate.SetResult();
        await run;
        Assert.Null(s.RollingBack);
        Assert.Equal([ToolKind.YtDlp], asked);
    }

    [Fact]
    public async Task RollbackWithoutPreviousShowsError()
    {
        var (k, s) = await Settings();
        k.Tools.Rollback = (_, _) => throw new UserFacingException(new UserFacingError(ErrorKind.NoPreviousVersion));
        await s.RollbackAsync(ToolKind.Deno);
        Assert.Equal(ErrorKind.NoPreviousVersion, s.ToolsError?.Error.Kind);
        Assert.Null(s.RollingBack);
    }

    [Fact]
    public void RollbackTexts()
    {
        Assert.Equal("ffmpeg / ffprobe önceki sürüme dönülsün mü?", SettingsViewModel.RollbackQuestion(ToolKind.Ffmpeg));
        Assert.Equal("Şu anki sürüm, daha yenisi çıkana kadar tekrar kurulmaz. Süren bir indirme varsa bitmesi beklenir.", SettingsViewModel.RollbackMessage(ToolKind.Deno));
        Assert.StartsWith("Önceki sürüm yeniden indirilir (internet gerekir). ", SettingsViewModel.RollbackMessage(ToolKind.YtDlp));
    }

    [Fact]
    public async Task ActivityFormatted()
    {
        var (k, s) = await Settings();
        await k.Tools.Log.AppendAsync("Araçlar güncel");
        s.Refresh();
        var line = Assert.Single(s.ActivityLines);
        Assert.Matches(@"^(\d\d:\d\d|\d\d\.\d\d \d\d:\d\d)  Araçlar güncel$", line);
    }

    [Fact]
    public async Task CopyActivityCopiesAllLines()
    {
        var (k, s) = await Settings();
        await k.Tools.Log.AppendAsync("bir");
        await k.Tools.Log.AppendAsync("iki");
        s.Refresh();
        s.CopyActivity();
        var text = Assert.Single(k.Platform.Copied);
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d  bir\n\d{4}-\d\d-\d\d \d\d:\d\d  iki$", text);
    }

    [Fact]
    public async Task RevealToolsFolderFallsBackToRoot()
    {
        var (k, s) = await Settings();
        s.RevealToolsFolder();
        Assert.Equal(s.Root, Assert.Single(k.Platform.Opened));
        Directory.CreateDirectory(Path.Combine(s.Root, "tools"));
        s.RevealToolsFolder();
        Assert.Equal(Path.Combine(s.Root, "tools"), k.Platform.Opened[1]);
    }

    [Fact]
    public void AboutTexts()
    {
        Assert.Equal("Kullanmadan önce", About.DisclaimerTitle);
        Assert.Equal(2, About.DisclaimerParagraphs.Count);
        Assert.StartsWith("Bu uygulama yalnızca kişisel ve ticari olmayan kullanım içindir.", About.DisclaimerParagraphs[0]);
        Assert.Contains(About.OpenSource, o => o.Name == "NetSparkle" && o.License == "MIT");
        Assert.DoesNotContain(About.OpenSource, o => o.Name == "Sparkle");
        Assert.All(About.PrivacyPlaces.Concat(About.PrivacyData), p => Assert.DoesNotContain("Mac", p.Text));
    }
}
