using System.Text.Json;

namespace Etodo.Core;

public sealed record ActivityEntry(DateTimeOffset Date, string Message);

/// Kurulum, güncelleme, geri dönme ve indirme bitişlerinin kısa kaydı (son 50). Link yazılmaz.
public sealed class ActivityLog
{
    public const int Limit = 50;
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };
    private readonly string _file;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<ActivityEntry> _items;

    public ActivityLog(string file)
    {
        _file = file;
        try { _items = JsonSerializer.Deserialize<List<ActivityEntry>>(File.ReadAllBytes(file)) ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { _items = []; }
    }

    public async Task AppendAsync(string message)
    {
        await _gate.WaitAsync();
        try
        {
            _items.Add(new ActivityEntry(DateTimeOffset.Now, message));
            if (_items.Count > Limit) _items.RemoveRange(0, _items.Count - Limit);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var tmp = _file + $".{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(tmp, JsonSerializer.SerializeToUtf8Bytes(_items, Pretty));
            File.Move(tmp, _file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally { _gate.Release(); }
    }

    /// Eskiden yeniye.
    public IReadOnlyList<ActivityEntry> Entries()
    {
        _gate.Wait();
        try { return _items.ToList(); }
        finally { _gate.Release(); }
    }
}
