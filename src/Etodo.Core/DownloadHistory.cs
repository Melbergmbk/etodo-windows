using System.Text.Json;

namespace Etodo.Core;

/// Biten bir indirme. Yalnız bu bilgisayarda saklanır; "Tekrar indir" için link de tutulur.
public sealed record DownloadRecord(
    Guid Id, string Title, string Detail, string Link, Site Site, MediaFormat Format,
    bool Subtitles, IReadOnlyList<string> Files, DateTimeOffset FinishedAt)
{
    public bool Equals(DownloadRecord? other) =>
        other is not null && Id == other.Id && Title == other.Title && Detail == other.Detail && Link == other.Link
        && Site == other.Site && Format == other.Format && Subtitles == other.Subtitles
        && Files.SequenceEqual(other.Files) && FinishedAt == other.FinishedAt;

    public override int GetHashCode() => HashCode.Combine(Id, Link, Format);
}

public static class DownloadHistory
{
    public const int Limit = 20;

    /// Yenisi başa eklenir; aynı link aynı biçimle yeniden indirildiyse eski satır kalkar.
    public static IReadOnlyList<DownloadRecord> Adding(DownloadRecord record, IReadOnlyList<DownloadRecord> list) =>
        list.Where(r => r.Id != record.Id && !(r.Link == record.Link && r.Format == record.Format))
            .Prepend(record).Take(Limit).ToList();

    /// Bozuk ya da eski biçimli geçmiş sessizce boş sayılır.
    public static IReadOnlyList<DownloadRecord> Decode(byte[]? data)
    {
        if (data is null) return [];
        try { return (JsonSerializer.Deserialize<List<DownloadRecord>>(data) ?? []).Take(Limit).ToList(); }
        catch (JsonException) { return []; }
    }

    public static byte[] Encode(IReadOnlyList<DownloadRecord> list) => JsonSerializer.SerializeToUtf8Bytes(list);
}
