using System.IO;
using System.Threading;
using System.Windows;
using Etodo.App.Platform;
using Etodo.App.Screenshots;
using Etodo.App.Theme;
using Etodo.Core;
using Etodo.Core.Downloading;
using Etodo.Core.Processes;
using Etodo.Core.Tools;
using Etodo.Presentation;
using Etodo.Presentation.Settings;

namespace Etodo.App;

public partial class App : Application
{
    private const string InstanceName = @"Local\Etodo";
    private const string ShowSignalName = @"Local\Etodo.Goster";

    private MainViewModel? _main;
    private WindowsPlatform? _platform;
    private Mutex? _instance;
    private EventWaitHandle? _showSignal;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        var shots = Array.IndexOf(args, "--screenshots");
        if (shots >= 0 && shots + 1 < args.Length)
        {
            Shutdown(await ScreenshotRunner.RunAsync(args[shots + 1]));
            return;
        }
        var smoke = args.Contains("--smoke");

        // Tek örnek: ikinci açılış ilk pencereyi öne getirir ve kapanır.
        _instance = new Mutex(true, InstanceName, out var first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        if (!first)
        {
            _showSignal.Set();
            Shutdown(0);
            return;
        }
        ListenForSecondLaunch(_showSignal);

        ThemeManager.Follow(this);
        var root = AppIdentity.SupportFolder;
        Directory.CreateDirectory(root);
        var runner = new SystemProcessRunner(ProcessRegistry.Shared);
        var tools = new ToolManager(root, new HttpFetcher(), runner);
        var platform = _platform = new WindowsPlatform();
        var main = _main = new MainViewModel(new JsonSettingsStore(root), platform, tools,
            (paths, before) => new Downloader(runner, paths, before));
        var window = new MainWindow(main, settings: () => new SettingsViewModel(main, tools, platform, root));
        window.Closed += (_, _) => Shutdown();
        MainWindow = window;
        window.Show();

        // CI duman testi: pencere açılıp çizildiyse kendini kapatır.
        if (smoke)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
            Shutdown(window.IsLoaded ? 0 : 1);
        }
    }

    private void ListenForSecondLaunch(EventWaitHandle signal)
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try { signal.WaitOne(); }
                catch (ObjectDisposedException) { return; }
                Dispatcher.BeginInvoke(() =>
                {
                    if (MainWindow is not { } w) return;
                    if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                    w.Activate();
                    // Activate odak çalma kısıtına takılırsa kısa süre en üste alınır.
                    w.Topmost = true;
                    w.Topmost = false;
                });
            }
        }) { IsBackground = true, Name = "Etodo ikinci açılış" };
        thread.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _main?.Shutdown();
        // İndirme, kurulum ya da güncelleme sürerken kapanırsa araçlar arkada çalışmaya devam etmesin.
        ProcessRegistry.Shared.TerminateAll();
        _platform?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
