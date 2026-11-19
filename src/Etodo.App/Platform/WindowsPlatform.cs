using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Etodo.Presentation.Platform;
using Microsoft.Win32;

namespace Etodo.App.Platform;

/// Pano, Dosya Gezgini, klasör seçici ve sistem bilgisi.
public sealed class WindowsPlatform : IPlatform
{
    public string DownloadsFolder { get; } = KnownDownloads()
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public string? ClipboardText()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
        catch (COMException) { return null; }
        catch (ExternalException) { return null; }
    }

    public void CopyText(string text)
    {
        try { Clipboard.SetText(text); }
        catch (ExternalException) { }
    }

    /// Dosya Gezgini'nde ilk dosyayı seçili gösterir.
    public void Reveal(IReadOnlyList<string> files)
    {
        var file = files.FirstOrDefault(File.Exists);
        if (file is null) return;
        Start("explorer.exe", $"/select,\"{file}\"");
    }

    public void OpenFolder(string path)
    {
        if (Directory.Exists(path)) Start("explorer.exe", $"\"{path}\"");
    }

    public string? PickFolder(string initial)
    {
        var dialog = new OpenFolderDialog { Title = "İndirilenlerin kaydedileceği klasörü seç", InitialDirectory = initial };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }

    public void NotifyDone(IReadOnlyList<string> files) { }

    public bool IsAppActive => Application.Current.Windows.OfType<Window>().Any(w => w.IsActive);

    public string OsDescription => RuntimeInformation.OSDescription;

    public string CpuName
    {
        get
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? RuntimeInformation.ProcessArchitecture.ToString();
            }
            catch (Exception) { return RuntimeInformation.ProcessArchitecture.ToString(); }
        }
    }

    public string AppVersion { get; } =
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    private static void Start(string exe, string args)
    {
        try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    private static string? KnownDownloads()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var p) != 0) return null;
        try { return Marshal.PtrToStringUni(p); }
        finally { Marshal.FreeCoTaskMem(p); }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
