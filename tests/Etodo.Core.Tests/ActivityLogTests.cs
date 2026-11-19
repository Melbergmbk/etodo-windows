namespace Etodo.Core.Tests;

public class ActivityLogTests
{
    private static string TempFile() =>
        Path.Combine(Path.GetTempPath(), $"etodo-log-{Guid.NewGuid()}", "activity.json");

    [Fact]
    public async Task LogKeepsEntriesAndPersists()
    {
        var file = TempFile();
        var log = new ActivityLog(file);
        await log.AppendAsync("bir");
        await log.AppendAsync("iki");
        Assert.Equal(["bir", "iki"], log.Entries().Select(e => e.Message));
        Assert.Equal(["bir", "iki"], new ActivityLog(file).Entries().Select(e => e.Message));
    }

    [Fact]
    public async Task LogKeepsOnlyLast50()
    {
        var log = new ActivityLog(TempFile());
        for (var i = 1; i <= 60; i++) await log.AppendAsync($"kayıt {i}");
        var entries = log.Entries();
        Assert.Equal(50, entries.Count);
        Assert.Equal("kayıt 11", entries[0].Message);
        Assert.Equal("kayıt 60", entries[^1].Message);
    }

    [Fact]
    public async Task CorruptLogFileStartsEmpty()
    {
        var file = TempFile();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, "bozuk");
        var log = new ActivityLog(file);
        Assert.Empty(log.Entries());
        await log.AppendAsync("yeni");
        Assert.Equal(["yeni"], log.Entries().Select(e => e.Message));
    }
}
