using Etodo.Core;
using Etodo.Presentation.Settings;

namespace Etodo.Presentation.Tests.Fakes;

public sealed class MemorySettingsStore : ISettingsStore
{
    public AppSettings Settings { get; set; } = new();
    public IReadOnlyList<DownloadRecord> History { get; set; } = [];
    public AppSettings Load() => Settings;
    public void Save(AppSettings settings) => Settings = settings;
    public IReadOnlyList<DownloadRecord> LoadHistory() => History;
    public void SaveHistory(IReadOnlyList<DownloadRecord> history) => History = history;
}
