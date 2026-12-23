using Etodo.Presentation.Platform;

namespace Etodo.Presentation.Tests.Fakes;

public sealed class FakePlatform : IPlatform
{
    public string DownloadsFolder { get; set; } = Path.Combine(Path.GetTempPath(), "Downloads");
    public string? Clipboard { get; set; }
    public string? NextPickedFolder { get; set; }
    public List<IReadOnlyList<string>> Revealed { get; } = [];
    public List<string> Opened { get; } = [];
    public List<IReadOnlyList<string>> Notified { get; } = [];
    public List<(string Title, string Text)> Announced { get; } = [];
    public List<string> Copied { get; } = [];
    public bool IsAppActive { get; set; } = true;
    public string OsDescription => "Windows 11 (26100)";
    public string CpuName => "Test CPU";
    public string AppVersion => "0.1.0 (1)";

    public string? ClipboardText() => Clipboard;
    public void Reveal(IReadOnlyList<string> files) => Revealed.Add(files);
    public void OpenFolder(string path) => Opened.Add(path);
    public string? PickFolder(string initial) => NextPickedFolder;
    public void NotifyDone(IReadOnlyList<string> files) => Notified.Add(files);
    public void Notify(string title, string text) => Announced.Add((title, text));
    public void CopyText(string text) => Copied.Add(text);
}
