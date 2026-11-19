using Etodo.Core;

namespace Etodo.Presentation.Settings;

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
    IReadOnlyList<DownloadRecord> LoadHistory();
    void SaveHistory(IReadOnlyList<DownloadRecord> history);
}
