using System.Text.RegularExpressions;

namespace Etodo.Core;

public enum ErrorKind
{
    InstagramLoginRequired, PrivateOrDeleted, NeedsToolUpdate, NoInternet, DestinationNotWritable,
    BrowserCookiesUnavailable, ChromiumCookiesLocked, AgeRestricted, YouTubeBotCheck, ServerBusy,
    UnsupportedLink, Cancelled, NoPreviousVersion, Unknown,
}

public sealed record UserFacingError(ErrorKind Kind, Browser? Browser = null, string? Details = null)
{
    private const string App = AppIdentity.DisplayName;

    public string Message => Kind switch
    {
        ErrorKind.InstagramLoginRequired =>
            $"Instagram'dan indirmek için {B.Locative()} Instagram hesabına giriş yapmış olmalısın." + FirefoxHint,
        ErrorKind.PrivateOrDeleted => "Bu gönderi görünmüyor; özel hesap ya da silinmiş olabilir.",
        ErrorKind.NeedsToolUpdate => "İndirme aracı bu siteyle uyumsuz kalmış görünüyor. Araçları güncelleyip tekrar dene.",
        ErrorKind.NoInternet => "İnternet bağlantısı yok gibi görünüyor. Bağlantını kontrol edip tekrar dene.",
        ErrorKind.DestinationNotWritable =>
            "Seçtiğin klasöre kayıt yapılamıyor. Klasör silinmiş ya da yazma iznin yok; başka bir klasör seç.",
        ErrorKind.BrowserCookiesUnavailable =>
            $"Bu bağlantı için tarayıcındaki giriş gerekiyor, ama {B.DisplayName()} bu bilgisayarda bulunamadı. Ayarlar'dan giriş yaptığın tarayıcıyı seç. Opera ya da Arc kullanıyorsan Firefox'ta siteye bir kez giriş yapman gerekir.",
        ErrorKind.ChromiumCookiesLocked =>
            "Windows'ta Chrome, Edge ve Brave giriş bilgilerini kilitliyor; Etodo bunları okuyamadı. Giriş isteyen bağlantılar için Firefox'ta siteye giriş yapıp Ayarlar'da Firefox'u seç.",
        ErrorKind.AgeRestricted =>
            $"Bu video yaş sınırlı. İndirmek için {B.Locative()} YouTube'a Google hesabınla giriş yapmış olmalısın." + FirefoxHint,
        ErrorKind.YouTubeBotCheck =>
            $"YouTube bot olmadığını doğrulamanı istiyor. VPN açıksa kapatıp tekrar dene; olmazsa {B.Locative()} YouTube'a giriş yap, {App} o girişi kullanır." + FirefoxHint,
        ErrorKind.ServerBusy => "Araçların indirildiği sunucu şu an yanıt vermiyor. Birkaç dakika sonra tekrar dene.",
        ErrorKind.UnsupportedLink => "Bu bağlantı desteklenmiyor. Videonun ya da gönderinin doğrudan linkini yapıştırmayı dene.",
        ErrorKind.Cancelled => "İndirme iptal edildi.",
        ErrorKind.NoPreviousVersion =>
            "Bu aracın saklanmış önceki sürümü yok. Önceki sürüm, araç ilk kez güncellendiğinde saklanır.",
        _ => "Beklenmeyen bir sorun oluştu. \"Ayrıntıları göster\" ile hata metnini kopyalayıp iletebilirsin.",
    };

    private Browser B => Browser ?? BrowserExtensions.Default;

    private string FirefoxHint => B.IsChromium() ? " Windows'ta bunun için Firefox gerekir; Ayarlar'da Firefox'u seç." : "";

    public static UserFacingError Classify(string stderr, Browser browser)
    {
        var text = stderr.ToLowerInvariant();
        bool Has(params string[] needles) => needles.Any(text.Contains);
        UserFacingError With(ErrorKind k) => new(k, browser);

        if (browser.IsChromium() && (Has("could not copy chrome cookie database", "failed to decrypt with dpapi", "app-bound")
                                     || (Has("cookie") && Has("v20", "winerror 32", "permission denied", "unable to open database"))))
            return With(ErrorKind.ChromiumCookiesLocked);
        if (Regex.IsMatch(text, "(could not|unable to) find .* cookies database"))
            return With(ErrorKind.BrowserCookiesUnavailable);
        if (Has("unable to download") && Has("errno 8", "nodename nor servname", "errno 51", "network is unreachable",
                "errno 65", "no route to host", "timed out", "getaddrinfo failed", "errno 11001",
                "winerror 10060", "winerror 10061", "winerror 10065"))
            return new(ErrorKind.NoInternet);
        if (Has("unsupported url")) return new(ErrorKind.UnsupportedLink);
        if (Has("instagram") && Has("login required", "rate-limit reached", "requested content is not available", "redirect to login page"))
            return With(ErrorKind.InstagramLoginRequired);
        if (Has("confirm your age", "age-restricted", "age restricted")) return With(ErrorKind.AgeRestricted);
        // Araç güncellemesi bot kontrolünü çözmez; IP (VPN) ya da giriş çözer.
        if (Has("not a bot", "sign in to confirm")) return With(ErrorKind.YouTubeBotCheck);
        if (Has("http error 403", "nsig extraction failed")) return new(ErrorKind.NeedsToolUpdate);
        if (Has("private video", "http error 404", "video unavailable")) return new(ErrorKind.PrivateOrDeleted);
        return new(ErrorKind.Unknown, Details: stderr.Trim());
    }
}

/// Kullanıcıya gösterilecek hatalar Core'dan bununla fırlatılır.
public sealed class UserFacingException(UserFacingError error) : Exception(error.Message)
{
    public UserFacingError Error { get; } = error;
}
