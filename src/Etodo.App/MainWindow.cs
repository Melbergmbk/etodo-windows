using System.Windows;
using System.Windows.Controls;
using Etodo.App.Shell;
using Etodo.App.Views;
using Etodo.Presentation;

namespace Etodo.App;

/// Ana pencere: içerik sütunu 520 px, yükseklik içeriğe göre.
public sealed class MainWindow : GlassWindow
{
    public MainViewModel Model { get; }

    private readonly Func<SettingsViewModel>? _settings;
    private SettingsWindow? _settingsWindow;

    public MainWindow(MainViewModel model, bool screenshot = false, Func<SettingsViewModel>? settings = null)
    {
        _settings = settings;
        Model = model;
        ForceFallback = screenshot;
        Title = "Etodo";
        Width = 564;
        MinWidth = 564;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        CaptionContent = new Button
        {
            Style = (Style)Application.Current.FindResource("Button.Icon"),
            Content = new TextBlock { Text = "", Style = (Style)Application.Current.FindResource("Icon") },
            ToolTip = "Ayarlar (Ctrl+,)",
        };
        System.Windows.Automation.AutomationProperties.SetName((Button)CaptionContent, "Ayarlar");
        Content = new RootView(model, screenshot);
    }

    private void OpenMenu(Button anchor)
    {
        var open = new MenuItem { Header = "Ayarlar…", InputGestureText = "Ctrl+," };
        open.Click += (_, _) => OpenSettings();
        // Uygulama güncellemesi kurulum aşamasında bağlanır.
        var updates = new MenuItem { Header = "Güncellemeleri Kontrol Et…", IsEnabled = false };
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, Items = { open, updates } };
        menu.IsOpen = true;
    }

    /// Tek Ayarlar penceresi; ikinci açışta öne gelir.
    public void OpenSettings()
    {
        if (_settings is null) return;
        if (_settingsWindow is { } existing)
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }
        var model = _settings();
        model.Refresh();
        _settingsWindow = new SettingsWindow(model) { Owner = this };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }
}
