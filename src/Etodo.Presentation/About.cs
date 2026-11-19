namespace Etodo.Presentation;

public sealed record AboutItem(string Title, string Text);
public sealed record OpenSourceItem(string Name, string License, string Url);

/// Hakkında ve Gizlilik sekmelerinin sabit metinleri (Mac'teki metinlerin Windows karşılığı).
public static class About
{
    public const string DisclaimerTitle = "Kullanmadan önce";
    public const string DisclaimerButton = "Anladım";

    public static readonly IReadOnlyList<string> DisclaimerParagraphs =
    [
        "Bu uygulama yalnızca kişisel ve ticari olmayan kullanım içindir. İndirdiğin içeriklerin hakları, onları üretenlere aittir. İçerikleri yalnızca hak sahibinin izin verdiği ya da kanunun kişisel kullanıma imkân tanıdığı ölçüde kullan; başkalarıyla paylaşmak, yeniden yayımlamak veya ticari amaçla kullanmak senin sorumluluğundadır. İndirme yaptığın platformların kullanım koşullarına uymak da sana aittir.",
        "Uygulama hiçbir veriyi bilgisayarından dışarı göndermez; tarayıcı çerezlerin yalnızca senin bilgisayarında, indirme için kullanılır.",
    ];

    public const string Developer = "Geliştiren: Melih Buğra Karaşın";

    public static readonly IReadOnlyList<OpenSourceItem> OpenSource =
    [
        new("yt-dlp", "Unlicense", "https://github.com/yt-dlp/yt-dlp"),
        new("gallery-dl", "GPL-2.0", "https://github.com/mikf/gallery-dl"),
        new("FFmpeg", "GPL", "https://ffmpeg.org"),
        new("Deno", "MIT", "https://deno.com"),
        new("Python", "PSF", "https://www.python.org"),
        new("NetSparkle", "MIT", "https://github.com/NetSparkleUpdater/NetSparkle"),
        new("CommunityToolkit.Mvvm", "MIT", "https://github.com/CommunityToolkit/dotnet"),
    ];

    public const string OpenSourceNote =
        "NetSparkle ve CommunityToolkit dışındakiler kurulum dosyasında yer almaz; ilk açılışta kendi kaynaklarından indirilir. Etodo'nun kendi kodu MIT lisansıyla açıktır.";

    public const string CookieInfo =
        "Instagram gibi giriş isteyen bağlantılarda bu tarayıcıdaki oturumun kullanılır. Çerezler yalnızca gerektiğinde, bu bilgisayarda okunur.";

    public static readonly IReadOnlyList<AboutItem> PrivacyPlaces =
    [
        new("GitHub", "Uygulama güncellemeleri ve Python, ffmpeg, deno indirmeleri"),
        new("PyPI (pypi.org)", "yt-dlp ve gallery-dl kurulumu ve güncellemesi"),
        new("İndirdiğin siteler", "YouTube, Instagram ve yapıştırdığın diğer bağlantılar"),
    ];

    public static readonly IReadOnlyList<AboutItem> PrivacyData =
    [
        new("Çerezler bilgisayarından çıkmaz", "Giriş gereken bağlantılarda tarayıcı çerezlerin yalnızca bu bilgisayarda, indirme için okunur."),
        new("Analitik ve takip yok", "Hesap, sunucu ya da kullanım istatistiği yok."),
        new("İndirme geçmişi yalnız bu bilgisayarda",
            "Son 20 indirmenin adı ve linki \"Tekrar indir\" için saklanır; \"Bitenleri temizle\" ile silinir. Hiçbir yere gönderilmez."),
    ];
}
