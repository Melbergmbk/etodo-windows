using Etodo.Presentation.Settings;
using static Etodo.Presentation.Tests.Samples;

namespace Etodo.Presentation.Tests;

public class MainDestinationTests
{
    private static string Dir(string name) => Path.Combine(Path.GetTempPath(), name);

    [Fact]
    public void DefaultIsDownloads()
    {
        var k = Make();
        Assert.Equal(k.Platform.DownloadsFolder, k.Model.Destination);
        Assert.Equal([k.Platform.DownloadsFolder], k.Model.RecentFolders);
        Assert.Equal("İndirilenler › Etodo", k.Model.DestinationDisplay);
    }

    [Fact]
    public void PickingEtodoFolderUsesParent()
    {
        var k = Make();
        k.Model.ChooseFolder(Path.Combine(Dir("Arşiv"), "Etodo"));
        Assert.Equal(Dir("Arşiv"), k.Model.Destination);
        Assert.Equal(Dir("Arşiv"), k.Store.Settings.Destination);
        Assert.Equal("Arşiv › Etodo", k.Model.DestinationDisplay);
    }

    [Fact]
    public void RecentKeepsThreeNewestFirstNoDuplicates()
    {
        var k = Make();
        foreach (var n in new[] { "A", "B", "C", "B" }) k.Model.ChooseFolder(Dir(n));
        Assert.Equal([Dir("B"), Dir("C"), Dir("A")], k.Model.RecentFolders);
        Assert.Equal(k.Model.RecentFolders, k.Store.Settings.RecentFolders);
    }

    [Fact]
    public void SavedRecentFoldersAreCleaned()
    {
        var k = Make(new AppSettings { RecentFolders = [Path.Combine(Dir("A"), "Etodo"), Dir("A"), Dir("B"), Dir("C"), Dir("D")] });
        Assert.Equal([Dir("A"), Dir("B"), Dir("C")], k.Model.RecentFolders);
    }

    [Fact]
    public void OtherFolderFromPicker()
    {
        var k = Make();
        k.Platform.NextPickedFolder = Dir("Seçilen");
        k.Model.ChooseOtherFolder();
        Assert.Equal(Dir("Seçilen"), k.Model.Destination);
    }

    [Fact]
    public void CancelledPickerChangesNothing()
    {
        var k = Make();
        k.Platform.NextPickedFolder = null;
        k.Model.ChooseOtherFolder();
        Assert.Equal(k.Platform.DownloadsFolder, k.Model.Destination);
    }

    [Fact]
    public void FolderNamesForMenu()
    {
        var k = Make();
        Assert.Equal("İndirilenler", k.Model.FolderName(k.Platform.DownloadsFolder));
        Assert.Equal("Arşiv", k.Model.FolderName(Dir("Arşiv")));
        Assert.Equal("Arşiv", k.Model.FolderName(Dir("Arşiv") + Path.DirectorySeparatorChar));
    }
}
