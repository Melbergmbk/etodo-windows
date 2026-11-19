namespace Etodo.Core.Tests;

public class UserFacingErrorTests
{
    private static UserFacingError Classify(string s, Browser b = Browser.Chrome) => UserFacingError.Classify(s, b);
    private static UserFacingError E(ErrorKind k, Browser? b = null) => new(k, b);

    [Fact]
    public void InstagramLogin()
    {
        const string s = "ERROR: [Instagram] C7x: Requested content is not available, rate-limit reached or login required. Use --cookies-from-browser or --cookies for the authentication.";
        Assert.Equal(E(ErrorKind.InstagramLoginRequired, Browser.Chrome), Classify(s, Browser.Chrome));
        Assert.Equal(E(ErrorKind.InstagramLoginRequired, Browser.Firefox),
            Classify("ERROR: [instagram] C7x: Instagram API is not granting access: login required", Browser.Firefox));
    }

    [Fact]
    public void InstagramMessageNamesBrowserWithSuffix()
    {
        Assert.Contains("Chrome'da", E(ErrorKind.InstagramLoginRequired, Browser.Chrome).Message);
        Assert.Contains("Firefox'ta", E(ErrorKind.InstagramLoginRequired, Browser.Firefox).Message);
        Assert.Contains("Brave'de", E(ErrorKind.InstagramLoginRequired, Browser.Brave).Message);
        Assert.Contains("Edge'de", E(ErrorKind.InstagramLoginRequired, Browser.Edge).Message);
    }

    [Fact]
    public void InstagramLoginWithChromeSuggestsFirefox()
    {
        var m = E(ErrorKind.InstagramLoginRequired, Browser.Chrome).Message;
        Assert.Contains("Chrome'da", m);
        Assert.Contains("Firefox'u seç", m);
        Assert.DoesNotContain("Firefox'u seç", E(ErrorKind.InstagramLoginRequired, Browser.Firefox).Message);
    }

    [Fact]
    public void PrivateOrDeleted()
    {
        Assert.Equal(E(ErrorKind.PrivateOrDeleted), Classify("ERROR: [youtube] abc: Private video. Sign in if you've been granted access to this video"));
        Assert.Equal(E(ErrorKind.PrivateOrDeleted), Classify("ERROR: Unable to download JSON metadata: HTTP Error 404: Not Found"));
    }

    [Fact]
    public void NeedsToolUpdate()
    {
        Assert.Equal(E(ErrorKind.NeedsToolUpdate), Classify("ERROR: unable to download video data: HTTP Error 403: Forbidden"));
        Assert.Equal(E(ErrorKind.YouTubeBotCheck, Browser.Chrome), Classify("ERROR: [youtube] abc: Sign in to confirm you're not a bot"));
        Assert.Equal(E(ErrorKind.NeedsToolUpdate), Classify("WARNING: [youtube] nsig extraction failed: Some formats may be missing"));
    }

    [Fact]
    public void BotCheckIsNotAToolProblem()
    {
        Assert.Equal(E(ErrorKind.YouTubeBotCheck, Browser.Brave), Classify("ERROR: [youtube] abc: Sign in to confirm you're not a bot", Browser.Brave));
        Assert.Equal(E(ErrorKind.YouTubeBotCheck, Browser.Chrome), Classify("ERROR: [youtube] abc: Sign in to confirm you’re not a bot"));
        Assert.Contains("VPN", E(ErrorKind.YouTubeBotCheck, Browser.Chrome).Message);
    }

    [Fact]
    public void NoInternet() =>
        Assert.Equal(E(ErrorKind.NoInternet), Classify("ERROR: [youtube] abc: Unable to download webpage: <urlopen error [Errno 8] nodename nor servname provided, or not known>"));

    [Fact]
    public void WindowsDnsFailureIsNoInternet() =>
        Assert.Equal(E(ErrorKind.NoInternet), Classify("ERROR: Unable to download webpage: <urlopen error [Errno 11001] getaddrinfo failed>"));

    [Fact]
    public void BrowserCookies() =>
        Assert.Equal(E(ErrorKind.BrowserCookiesUnavailable, Browser.Brave),
            Classify(@"ERROR: could not find brave cookies database in ""C:\Users\x\AppData\Local\BraveSoftware""", Browser.Brave));

    [Fact]
    public void GalleryDlCookieAndLoginErrors()
    {
        const string both = """
            [instagram][warning] cookies: Unable to find firefox cookies database in 'C:\Users\x\AppData\Roaming\Mozilla\Firefox'
            [instagram][error] HTTP redirect to login page (https://www.instagram.com/accounts/login/)
            """;
        Assert.Equal(E(ErrorKind.BrowserCookiesUnavailable, Browser.Firefox), Classify(both, Browser.Firefox));
        Assert.Equal(E(ErrorKind.InstagramLoginRequired, Browser.Firefox),
            Classify("[instagram][error] HTTP redirect to login page (https://www.instagram.com/accounts/login/)", Browser.Firefox));
    }

    [Fact]
    public void MissingFirefoxProfile()
    {
        var e = Classify("ERROR: could not find firefox cookies database", Browser.Firefox);
        Assert.Equal(E(ErrorKind.BrowserCookiesUnavailable, Browser.Firefox), e);
        Assert.Contains("bu bilgisayarda", e.Message);
        Assert.DoesNotContain("Mac", e.Message);
    }

    [Fact]
    public void ChromeLockedCookiesAreExplained()
    {
        var e = Classify("ERROR: Could not copy Chrome cookie database. See https://github.com/yt-dlp/yt-dlp/issues/7271 for more info", Browser.Chrome);
        Assert.Equal(ErrorKind.ChromiumCookiesLocked, e.Kind);
        Assert.Contains("Firefox", e.Message);
    }

    [Fact]
    public void DpapiFailureOnEdgeIsLocked() =>
        Assert.Equal(ErrorKind.ChromiumCookiesLocked, Classify("ERROR: Failed to decrypt with DPAPI. See https://github.com/yt-dlp/yt-dlp/issues/10927", Browser.Edge).Kind);

    /// gallery-dl (Instagram /p/ gönderileri) kilitli Chromium çerez dosyasını kendi sözleriyle bildirir.
    [Theory]
    [InlineData(@"[gallery-dl][error] PermissionError: [WinError 32] The process cannot access the file because it is being used by another process: 'C:\Users\Ali\AppData\Local\Google\Chrome\User Data\Default\Network\Cookies'")]
    [InlineData(@"[gallery-dl][error] PermissionError: [Errno 13] Permission denied: 'C:\Users\Ali\AppData\Local\Microsoft\Edge\User Data\Default\Network\Cookies'")]
    [InlineData("[gallery-dl][error] OperationalError: unable to open database file (cookies)")]
    public void GalleryDlChromiumCookieLockIsExplained(string stderr)
    {
        Assert.Equal(ErrorKind.ChromiumCookiesLocked, Classify(stderr, Browser.Chrome).Kind);
        Assert.NotEqual(ErrorKind.ChromiumCookiesLocked, Classify(stderr, Browser.Firefox).Kind);
    }

    [Fact]
    public void AgeRestricted()
    {
        Assert.Equal(E(ErrorKind.AgeRestricted, Browser.Firefox),
            Classify("ERROR: [youtube] abc: Sign in to confirm your age. This video may be inappropriate for some users.", Browser.Firefox));
        Assert.Equal(E(ErrorKind.YouTubeBotCheck, Browser.Chrome), Classify("ERROR: [youtube] abc: Sign in to confirm you're not a bot"));
    }

    [Fact]
    public void UnsupportedLink() => Assert.Equal(E(ErrorKind.UnsupportedLink), Classify("ERROR: Unsupported URL: https://example.com/foo"));

    [Fact]
    public void UnknownKeepsDetails()
    {
        var e = Classify("  something odd happened \n");
        Assert.Equal(new UserFacingError(ErrorKind.Unknown, Details: "something odd happened"), e);
        Assert.Equal("something odd happened", e.Details);
        Assert.Null(E(ErrorKind.NoInternet).Details);
    }

    [Fact]
    public void PrivatePathsAnd404SubstringsAreNotPrivateErrors()
    {
        Assert.Equal(ErrorKind.Unknown, Classify(@"ERROR: something broke in C:\Users\x\AppData\Local\Temp\private").Kind);
        Assert.Equal(ErrorKind.Unknown, Classify("ERROR: bad item 14040 of list").Kind);
        Assert.Equal(E(ErrorKind.PrivateOrDeleted), Classify("ERROR: [youtube] abc: Video unavailable"));
    }

    [Fact]
    public void LoginRequiredOnlyForInstagram()
    {
        Assert.NotEqual(ErrorKind.InstagramLoginRequired, Classify("ERROR: [twitter] 123: login required").Kind);
        Assert.NotEqual(ErrorKind.InstagramLoginRequired, Classify("ERROR: [twitter] 123: rate-limit reached").Kind);
    }

    [Theory]
    [InlineData("Unable to download JSON metadata: [Errno 51] Network is unreachable")]
    [InlineData("Unable to download video data: <urlopen error [Errno 65] No route to host>")]
    [InlineData("ERROR: Unable to download webpage: The read operation timed out")]
    [InlineData("ERROR: unable to download video data: <urlopen error [WinError 10060] A connection attempt failed>")]
    [InlineData("ERROR: Unable to download webpage: <urlopen error [WinError 10061] No connection could be made>")]
    public void NoInternetVariants(string s) => Assert.Equal(ErrorKind.NoInternet, Classify(s).Kind);

    [Fact]
    public void CaseInsensitive() => Assert.Equal(ErrorKind.UnsupportedLink, Classify("UNSUPPORTED url: x").Kind);

    [Fact]
    public void MessagesAreTurkishAndNonEmpty()
    {
        foreach (var k in Enum.GetValues<ErrorKind>())
            Assert.False(string.IsNullOrWhiteSpace(new UserFacingError(k, Browser.Chrome, "x").Message));
        Assert.Equal("Bu gönderi görünmüyor; özel hesap ya da silinmiş olabilir.", E(ErrorKind.PrivateOrDeleted).Message);
        Assert.Equal("İndirme iptal edildi.", E(ErrorKind.Cancelled).Message);
    }

    [Fact]
    public void ExceptionCarriesError()
    {
        var ex = new UserFacingException(E(ErrorKind.NoInternet));
        Assert.Equal(ErrorKind.NoInternet, ex.Error.Kind);
        Assert.Equal(ex.Error.Message, ex.Message);
    }
}
