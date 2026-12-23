namespace Etodo.Presentation.Platform;

/// Windows'a özgü işler (pano, Dosya Gezgini, klasör seçici, bildirim); testlerde sahtesi verilir.
public interface IPlatform
{
    string DownloadsFolder { get; }
    string? ClipboardText();
    void Reveal(IReadOnlyList<string> files);
    void OpenFolder(string path);
    string? PickFolder(string initial);
    void NotifyDone(IReadOnlyList<string> files);
    void Notify(string title, string text);
    bool IsAppActive { get; }
    void CopyText(string text);
    string OsDescription { get; }
    string CpuName { get; }
    string AppVersion { get; }
}
