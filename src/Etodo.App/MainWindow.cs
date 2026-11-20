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
        var gear = new Button
        {
            Style = (Style)Application.Current.FindResource("Button.Icon"),
            Content = new TextBlock { Text = "\uE713", Style = (Style)Application.Current.FindResource("Icon") },
            ToolTip = "Ayarlar",
        };
        System.Windows.Automation.AutomationProperties.SetName(gear, "Ayarlar menüsü");
        gear.Click += (_, _) => OpenMenu(gear);
        CaptionContent = gear;
        // Ctrl+, Ayarlar'ı açar (Mac'teki ⌘, karşılığı).
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.OemComma && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                OpenSettings();
                e.Handled = true;
            }
        };
        Closing += OnClosing;
        // Yükseklik içeriğe göre ama ekranı aşmaz; sığmazsa içerik kayar. Elle boyutlandırma kapalı:
        // kenar sürüklenirse WPF içeriğe göre boyutlamayı bırakır ve yeni satırlar kırpılır.
        ResizeMode = ResizeMode.CanMinimize;
        MaxHeight = SystemParameters.WorkArea.Height;
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false, Content = new RootView(model, screenshot),
        };
    }

    /// İndirme sürerken kapatılırsa sorulur (Mac'teki çıkış uyarısı); evet denirse araçlar App.OnExit'te sonlandırılır.
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (ForceFallback || !Model.IsBusy) return;
        e.Cancel = !ConfirmDialog.Ask(this, "İndirme sürüyor", "Şimdi çıkarsan indirme yarım kalır.", "Çık", "Vazgeç");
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
