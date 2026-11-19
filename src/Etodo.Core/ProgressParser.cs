using System.Globalization;

namespace Etodo.Core;

public sealed record DownloadProgress(double? Fraction, double? BytesPerSecond, double? EtaSeconds);

public static class ProgressParser
{
    /// Biçim: `MI|indirilen|toplam|tahmini_toplam|hız|kalan_süre`
    public static DownloadProgress? Parse(string line)
    {
        var trimmed = line.Trim();
        if (!trimmed.StartsWith("MI|")) return null;
        var parts = trimmed.Split('|');
        if (parts.Length < 6) return null;

        double? fraction = null;
        if (Number(parts[1]) is { } done && (Number(parts[2]) ?? Number(parts[3])) is { } total && total > 0)
            fraction = Math.Clamp(done / total, 0, 1);
        return new DownloadProgress(fraction, Number(parts[4]), Number(parts[5]));
    }

    private static double? Number(string s) =>
        s != "NA" && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
}
