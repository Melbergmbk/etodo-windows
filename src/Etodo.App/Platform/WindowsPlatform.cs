using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Etodo.Presentation.Platform;
using Microsoft.Win32;

namespace Etodo.App.Platform;

/// Pano, Dosya Gezgini, klasör seçici ve sistem bilgisi.
public sealed class WindowsPlatform : IPlatform, IDisposable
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

    private System.Windows.Forms.NotifyIcon? _tray;
    private Action? _onTrayClick;

    /// Uygulama arkadayken bildirim alanından "İndirme bitti" balonu; tıklanınca dosya Dosya Gezgini'nde gösterilir.
    public void NotifyDone(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return;
        ShowBalloon("İndirme bitti", files.Count == 1 ? Path.GetFileName(files[0]) : $"{files.Count} dosya", () => Reveal(files));
    }

    public void Notify(string title, string text) => ShowBalloon(title, text, () => Application.Current.MainWindow?.Activate());

    private void ShowBalloon(string title, string text, Action onClick)
    {
        _onTrayClick = onClick;
        if (_tray is null)
        {
            _tray = new System.Windows.Forms.NotifyIcon { Text = "Etodo" };
            using (var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Etodo.ico"))?.Stream)
                if (stream is not null) _tray.Icon = new System.Drawing.Icon(stream);
            _tray.BalloonTipClicked += (_, _) => { _onTrayClick?.Invoke(); _tray.Visible = false; };
            // Bildirim kapanınca simge bildirim alanından kalkar; çıkışa kadar orada durmaz.
            _tray.BalloonTipClosed += (_, _) => _tray.Visible = false;
            _tray.MouseClick += (_, _) => Application.Current.MainWindow?.Activate();
        }
        _tray.Visible = true;
        _tray.ShowBalloonTip(5000, title, text, System.Windows.Forms.ToolTipIcon.None);
    }

    /// Çıkışta simge bildirim alanında asılı kalmasın.
    public void Dispose() => _tray?.Dispose();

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

    /// "0.1.0 (7)"
    public string AppVersion { get; } = Etodo.Presentation.Updates.AppUpdate.Format(
        Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0");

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
