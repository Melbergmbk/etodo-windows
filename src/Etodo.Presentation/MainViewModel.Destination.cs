using Etodo.Core;

namespace Etodo.Presentation;

public sealed partial class MainViewModel
{
    /// Kayıt yeri menüsündeki son klasörler (en çok 3, en yenisi başta).
    public IReadOnlyList<string> RecentFolders { get; private set => SetProperty(ref field, value); } = [];

    public string DestinationDisplay => $"{FolderName(Destination)} › {AppIdentity.FolderName}";

    private void InitDestination()
    {
        var saved = _settings.RecentFolders.Select(f => FolderLayout.ParentFolder(f, _platform.DownloadsFolder))
            .DistinctBy(Normalize, StringComparer.OrdinalIgnoreCase).Take(3).ToList();
        RecentFolders = saved.Count == 0 ? [_platform.DownloadsFolder] : saved;
        Change(s => s with { Destination = Destination, RecentFolders = RecentFolders });
    }

    /// Etodo klasörünün kendisi seçildiyse iç içe Etodo\Etodo oluşmasın.
    public void ChooseFolder(string picked)
    {
        var folder = FolderLayout.ParentFolder(picked, Destination);
        Destination = folder;
        OnPropertyChanged(nameof(DestinationDisplay));
        Change(s => s with { Destination = folder });
        Remember(folder);
    }

    public void ChooseOtherFolder()
    {
        if (_platform.PickFolder(Destination) is { } picked) ChooseFolder(picked);
    }

    public string FolderName(string folder)
    {
        if (Same(folder, _platform.DownloadsFolder)) return "İndirilenler";
        var trimmed = Normalize(folder);
        return Path.GetFileName(trimmed) is { Length: > 0 } name ? name : trimmed;
    }

    private void Remember(string folder)
    {
        RecentFolders = [folder, .. RecentFolders.Where(f => !Same(f, folder)).Take(2)];
        Change(s => s with { RecentFolders = RecentFolders });
    }

    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(folder);

    private static bool Same(string a, string b) => string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
}
