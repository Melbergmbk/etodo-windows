using System.IO;
using System.Windows;
using Etodo.App.Platform;
using Etodo.App.Screenshots;
using Etodo.App.Shell;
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
    private MainViewModel? _main;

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

        ThemeManager.Follow(this);
        var root = AppIdentity.SupportFolder;
        Directory.CreateDirectory(root);
        var runner = new SystemProcessRunner(ProcessRegistry.Shared);
        var tools = new ToolManager(root, new HttpFetcher(), runner);
        var platform = new WindowsPlatform();
        _main = new MainViewModel(new JsonSettingsStore(root), platform, tools,
            (paths, before) => new Downloader(runner, paths, before));
        var main = _main;
        var window = new MainWindow(_main, settings: () => new SettingsViewModel(main, tools, platform, root));
        window.Closed += (_, _) => Shutdown();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _main?.Shutdown();
        base.OnExit(e);
    }
}
