using System.Text.Json;
using System.Text.Json.Serialization;
using Etodo.Core;

namespace Etodo.Presentation.Settings;

/// Bozuk ya da eksik dosya varsayılanlara döner; uygulama ayar yüzünden açılmaz kalmaz.
public sealed class JsonSettingsStore(string folder) : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private string SettingsFile => Path.Combine(folder, "settings.json");
    private string HistoryFile => Path.Combine(folder, "history.json");

    public AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllBytes(SettingsFile), Options) ?? new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save(AppSettings settings) => WriteAtomic(SettingsFile, JsonSerializer.SerializeToUtf8Bytes(settings, Options));

    public IReadOnlyList<DownloadRecord> LoadHistory()
    {
        try { return DownloadHistory.Decode(File.ReadAllBytes(HistoryFile)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public void SaveHistory(IReadOnlyList<DownloadRecord> history) => WriteAtomic(HistoryFile, DownloadHistory.Encode(history));

    /// Yazılamazsa (disk dolu, izin yok) yalnız bu kayıt kaybolur; pencere çökmez.
    private void WriteAtomic(string file, byte[] data)
    {
        var tmp = Path.Combine(folder, $".{Path.GetFileName(file)}-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(tmp, data);
            File.Move(tmp, file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(tmp); } catch (Exception d) when (d is IOException or UnauthorizedAccessException) { }
        }
    }
}
