using System.Text;
using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Core.Tools;
using Etodo.Presentation.Settings;
using Etodo.Presentation.Updates;

namespace Etodo.Presentation.Samples;

/// Ekran görüntüsü kipinde çizilen bir durum: ana pencere ya da Ayarlar'ın bir sekmesi.
public sealed record SampleScene(string Name, MainViewModel Main, SettingsViewModel? Settings, int SettingsTab, UpdateViewModel? Updates = null);

/// Her ekran ve durum örnek veriyle; görünüm modeli gerçek akışla (sahte servislerle) o duruma getirilir.
public static class SampleStates
{
    public static readonly IReadOnlyList<string> Names =
    [
        "Disclaimer", "Setup", "SetupFailed", "Empty", "Loading", "Preview", "PreviewAudio", "ManyQualities", "LongTitle",
        "Gallery", "Downloading", "Queued", "Error", "History", "CookieNotice",
        "Settings-General", "Settings-Tools", "Settings-Privacy", "Settings-About", "Update-Badge", "Update-Dialog",
    ];

    public const string YouTube = "https://www.youtube.com/watch?v=k2Ln8sQ4pXo";

    public static MediaInfo Info(string title = "İstanbul'da Bir Gün — Şehir Turu", string heights = "2160,1080,720,480") =>
        MediaInfo.Parse(Encoding.UTF8.GetBytes($$"""
            {"title":"{{title}}","uploader":"Gezgin Kamera","duration":768,"formats":[{{string.Join(",", heights.Split(',').Select(Format))}},
             {"vcodec":"none","acodec":"mp4a.40.2","filesize":10000000}]}
            """));

    private static string Format(string h)
    {
        var height = int.Parse(h);
        var codec = height >= 1440 ? "av01.0.12M.08" : "avc1.640028";
        var bytes = (long)height * height * 270;
        return $$"""{"height":{{height}},"width":{{height * 16 / 9}},"vcodec":"{{codec}}","acodec":"none","filesize":{{bytes}}}""";
    }

    public static async Task<SampleScene> BuildAsync(string name, string root)
    {
        Directory.CreateDirectory(root);
        var settings = new AppSettings { DisclaimerAccepted = name != "Disclaimer" };
        var history = name is "History" or "Downloading" or "Queued" ? SampleHistory(root) : [];
        if (name == "Settings-General") settings = settings with { Browser = Browser.Chrome };
        var tools = new SampleTools(root);
        var downloader = new SampleDownloader();
        var platform = new SamplePlatform(root);
        var main = new MainViewModel(new SampleStore(settings, history), platform, tools, (_, _) => downloader)
        {
            FetchDelay = TimeSpan.Zero,
            ToastDuration = TimeSpan.FromHours(1),
        };

        switch (name)
        {
            case "Disclaimer":
                break;
            case "Setup":
                tools.Statuses = [.. tools.Statuses.Select(s => s with { IsReady = false, InstalledVersion = null })];
                tools.Install = async (progress, ct) =>
                {
                    progress(ToolKind.Python, 1);
                    progress(ToolKind.YtDlp, 0.45);
                    await Task.Delay(Timeout.Infinite, ct);
                };
                _ = main.PrepareToolsAsync();
                await WaitFor(() => main.SetupProgress.Count == 2);
                break;
            case "SetupFailed":
                tools.Statuses = [.. tools.Statuses.Select(s => s with { IsReady = false, InstalledVersion = null })];
                tools.Install = (progress, _) =>
                {
                    progress(ToolKind.Python, 1);
                    throw new UserFacingException(new UserFacingError(ErrorKind.NoInternet));
                };
                await main.PrepareToolsAsync();
                break;
            default:
                await main.PrepareToolsAsync();
                break;
        }

        switch (name)
        {
            case "Empty":
            case "History":
                break;
            case "Loading":
                downloader.Fetch = (_, ct) => SampleDownloader.Never<FetchResult>(ct);
                main.Link = YouTube;
                break;
            case "Preview":
                await Preview(main, downloader, Info());
                break;
            case "PreviewAudio":
                await Preview(main, downloader, Info());
                main.FormatKind = FormatKind.Audio;
                break;
            case "ManyQualities":
                await Preview(main, downloader, Info(heights: "2160,1440,1080,720,480,360,240,144"));
                break;
            case "LongTitle":
                await Preview(main, downloader, Info(
                    "Çağrı'nın Şık Videosu: İstanbul Boğazı'nda Gün Doğumundan Gün Batımına Kadar Süren, Şehrin Bütün Semtlerini Gezen Uzun Bir Yolculuk ve Yolda Karşılaşılan İnsanların Hikâyeleri"));
                break;
            case "Gallery":
                downloader.Fetch = (_, _) => Task.FromResult<FetchResult>(new FetchResult.Images());
                main.Link = "https://www.instagram.com/p/DQx7aB1kLmN/";
                await WaitFor(() => main.Preview == PreviewState.Gallery);
                break;
            case "Downloading":
            case "Queued":
                downloader.Download = (_, progress, ct) =>
                {
                    progress(new DownloadProgress(0.62, 3_400_000, 75));
                    return SampleDownloader.Never<IReadOnlyList<string>>(ct);
                };
                await Preview(main, downloader, Info());
                main.SelectQuality(1080);
                main.StartDownload();
                await WaitFor(() => main.Phase is DownloadPhase.Downloading);
                if (name == "Queued")
                {
                    await Preview(main, downloader, Info("Kapadokya Balonları — Sabah Uçuşu"), "https://youtu.be/Kp4dB2xQ9aZ");
                    main.StartDownload();
                    await Preview(main, downloader, Info("Ege Kıyıları Belgeseli"), "https://youtu.be/Eg3K1yLr8sT");
                }
                break;
            case "Error":
                downloader.LastErrorOutput = "ERROR: [youtube] k2Ln8sQ4pXo: Private video. Sign in if you've been granted access to this video";
                downloader.Fetch = (_, _) => throw new UserFacingException(new UserFacingError(ErrorKind.PrivateOrDeleted));
                main.Link = YouTube;
                await WaitFor(() => main.Error is not null);
                break;
            case "CookieNotice":
                _ = main.AllowCookiesAsync(Browser.Firefox);
                break;
        }

        SettingsViewModel? s = null;
        var tab = 0;
        if (name.StartsWith("Settings-"))
        {
            await tools.Log.AppendAsync("deno v2.9.7 → v2.9.8 (doğrulandı, eski sürüm saklandı)");
            await tools.Log.AppendAsync("yt-dlp 2026.10.19 → 2026.10.26 (sağlık kontrolü geçti)");
            await tools.Log.AppendAsync("İndirildi: İstanbul'da Bir Gün — Şehir Turu [k2Ln8sQ4pXo].mp4");
            s = new SettingsViewModel(main, tools, platform, root);
            s.Refresh();
            tab = name switch { "Settings-Tools" => 1, "Settings-Privacy" => 2, "Settings-About" => 3, _ => 0 };
        }
        UpdateViewModel? updates = null;
        if (name.StartsWith("Update-"))
        {
            updates = new UpdateViewModel(main, new SampleAppUpdater());
            await updates.CheckAsync(manual: false);
        }
        return new SampleScene(name, main, s, tab, updates);
    }

    private static async Task Preview(MainViewModel main, SampleDownloader downloader, MediaInfo info, string link = YouTube)
    {
        downloader.Fetch = (_, _) => Task.FromResult<FetchResult>(new FetchResult.Media(info));
        main.Link = link;
        await WaitFor(() => main.Preview is PreviewState.Media(var shown) && shown == info);
    }

    private static IReadOnlyList<DownloadRecord> SampleHistory(string root)
    {
        var folder = Path.Combine(root, "İndirilenler", "Etodo", "YouTube");
        DownloadRecord R(string title, string detail, MediaFormat format, int minutesAgo) =>
            new(Guid.NewGuid(), title, detail, YouTube, Site.YouTube, format, false, [Path.Combine(folder, title + ".mp4")],
                DateTimeOffset.Now.AddMinutes(-minutesAgo));
        return
        [
            R("Ege Kıyıları Belgeseli", "720p", new MediaFormat.Video(720), 5),
            R("Kapadokya Balonları — Sabah Uçuşu", "1080p", new MediaFormat.Video(1080), 90),
            R("Boğaz'da Akşam Konseri", "MP3 · 192 kbps", new MediaFormat.Audio(192), 60 * 26),
        ];
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var waited = 0; !condition(); waited += 10)
        {
            if (waited > 5000) throw new TimeoutException("Örnek durum kurulamadı");
            await Task.Delay(10);
        }
    }
}
