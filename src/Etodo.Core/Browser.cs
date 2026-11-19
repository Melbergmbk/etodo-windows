namespace Etodo.Core;

/// Windows'ta Instagram girişi için güvenilir yol Firefox; Chromium tabanlılar çerezlerini kilitler.
public enum Browser { Firefox, Chrome, Edge, Brave }

public static class BrowserExtensions
{
    public const Browser Default = Browser.Firefox;

    public static string DisplayName(this Browser b) => b switch
    {
        Browser.Firefox => "Firefox",
        Browser.Chrome => "Chrome",
        Browser.Edge => "Edge",
        _ => "Brave",
    };

    /// Türkçe bulunma eki; ünlü uyumu okunuşa göre elle verilir.
    public static string Locative(this Browser b) => b switch
    {
        Browser.Firefox => "Firefox'ta",
        Browser.Chrome => "Chrome'da",
        Browser.Edge => "Edge'de",
        _ => "Brave'de",
    };

    public static string CookieArg(this Browser b) => b.ToString().ToLowerInvariant();

    public static bool IsChromium(this Browser b) => b != Browser.Firefox;
}
