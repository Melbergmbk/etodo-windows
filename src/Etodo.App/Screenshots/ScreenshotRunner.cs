using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Etodo.App.Theme;
using Etodo.App.Views;
using Etodo.Presentation.Samples;

namespace Etodo.App.Screenshots;

/// `--screenshots <klasör>`: her örnek durumu açık ve koyu temada, ekran dışında açılan pencerede çizip PNG kaydeder.
public static class ScreenshotRunner
{
    private const double Scale = 1.5;

    public static async Task<int> RunAsync(string output)
    {
        Directory.CreateDirectory(output);
        var app = Application.Current;
        var data = Path.Combine(Path.GetTempPath(), "etodo-ornek-" + Guid.NewGuid().ToString("N"));
        var failures = new List<string>();
        foreach (var dark in new[] { false, true })
        {
            ThemeManager.Apply(app, dark);
            foreach (var name in SampleStates.Names)
            {
                try
                {
                    var scene = await SampleStates.BuildAsync(name, Path.Combine(data, name + (dark ? "-koyu" : "-acik")));
                    Window window = scene switch
                    {
                        { Settings: { } settings } => new SettingsWindow(settings, scene.SettingsTab, screenshot: true),
                        { Name: "Update-Dialog", Updates: { } u } => new UpdateWindow(u, "0.1.0 (6)", check: false, screenshot: true),
                        _ => new MainWindow(scene.Main, screenshot: true, updates: scene.Updates),
                    };
                    window.Left = -20000;
                    window.Top = 0;
                    window.ShowActivated = false;
                    window.ShowInTaskbar = false;
                    window.WindowStartupLocation = WindowStartupLocation.Manual;
                    window.Show();
                    await Settle();
                    Save(window, Path.Combine(output, $"{name}-{(dark ? "koyu" : "açık")}.png"));
                    window.Close();
                    scene.Main.Shutdown();
                }
                catch (Exception e)
                {
                    failures.Add($"{name} ({(dark ? "koyu" : "açık")}): {e}");
                }
            }
        }
        if (failures.Count > 0) await File.WriteAllLinesAsync(Path.Combine(output, "hata.txt"), failures);
        return failures.Count == 0 ? 0 : 1;
    }

    private static async Task Settle()
    {
        for (var i = 0; i < 3; i++)
        {
            await Task.Delay(60);
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }

    private static void Save(Window window, string path)
    {
        var w = (int)Math.Ceiling(window.ActualWidth * Scale);
        var h = (int)Math.Ceiling(window.ActualHeight * Scale);
        var bitmap = new RenderTargetBitmap(w, h, 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
