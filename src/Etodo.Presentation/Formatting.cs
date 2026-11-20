using System.Globalization;

namespace Etodo.Presentation;

/// Ekrandaki sayı biçimleri; Mac sürümündeki metinlerle aynı.
public static class Formatting
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// Tahmini dosya boyutu (1000 tabanı); bilinmiyorsa `null`, ekranda o kısım boş kalır.
    public static string? Size(long? bytes) => bytes switch
    {
        null or <= 0 => null,
        < 1_000_000 => "<1 MB",
        < 1_000_000_000 => $"~{Math.Round(bytes.Value / 1e6).ToString("0", Tr)} MB",
        _ => $"~{(bytes.Value / 1e9).ToString("0.0", Tr)} GB",
    };

    public static string? Duration(double? seconds) =>
        seconds is { } s && s > 0 ? Clock(s) : null;

    public static string QualityLabel(int qualityName) => qualityName switch
    {
        >= 2160 => "4K",
        >= 1440 => "2K",
        _ => $"{qualityName}p",
    };

    public static string Speed(double bytesPerSecond) => bytesPerSecond >= 1_000_000
        ? (bytesPerSecond / 1e6).ToString("0.0", Tr) + " MB/sn"
        : (bytesPerSecond / 1e3).ToString("0", Tr) + " KB/sn";

    public static string Eta(double seconds) => Clock(seconds) + " kaldı";

    /// İndirmeler listesindeki bitiş zamanı: "5 dakika önce", "dün", "3 Kasım".
    public static string Ago(DateTimeOffset time, DateTimeOffset now)
    {
        var elapsed = now - time;
        if (elapsed.TotalMinutes < 1) return "az önce";
        if (elapsed.TotalHours < 1) return $"{(int)elapsed.TotalMinutes} dakika önce";
        if (elapsed.TotalDays < 1) return $"{(int)elapsed.TotalHours} saat önce";
        var days = (now.Date - time.ToOffset(now.Offset).Date).Days;
        if (days <= 1) return "dün";
        if (days < 7) return $"{days} gün önce";
        return time.ToString("d MMMM", Tr);
    }

    private static string Clock(double seconds)
    {
        var total = (int)Math.Round(seconds);
        int h = total / 3600, m = total % 3600 / 60, s = total % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
    }
}
