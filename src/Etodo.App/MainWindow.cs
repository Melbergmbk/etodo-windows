using System.Windows;
using System.Windows.Controls;
using Etodo.App.Shell;
using Etodo.App.Views;
using Etodo.Presentation;
using Etodo.Presentation.Updates;

namespace Etodo.App;

/// Ana pencere: içerik sütunu 520 px, yükseklik içeriğe göre.
public sealed class MainWindow : GlassWindow
{
    public MainViewModel Model { get; }

    private readonly Func<SettingsViewModel>? _settings;
    private SettingsWindow? _settingsWindow;
    private readonly UpdateViewModel? _updates;
    private readonly string _version;
    private UpdateWindow? _updateWindow;

    public MainWindow(MainViewModel model, bool screenshot = false, Func<SettingsViewModel>? settings = null,
        UpdateViewModel? updates = null, string version = "")
    {
        _settings = settings;
        _updates = updates;
        _version = version;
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
        var caption = new StackPanel { Orientation = Orientation.Horizontal };
        if (updates is not null) caption.Children.Add(new UpdateBadge(updates, () => OpenUpdates(check: updates.Available is null)));
        caption.Children.Add(gear);
        CaptionContent = caption;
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
        // Oturum kapanırken (çıkış/yeniden başlatma) WPF Closing'i çağırmaz; soru yalnız kullanıcı kapatınca çıkar.
        if (ForceFallback || !Model.IsBusy) return;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        e.Cancel = !ConfirmDialog.Ask(this, "İndirme sürüyor", "Şimdi çıkarsan indirme yarım kalır.", "Çık", "Vazgeç");
    }

    private void OpenMenu(Button anchor)
    {
        var open = new MenuItem { Header = "Ayarlar…", InputGestureText = "Ctrl+," };
        open.Click += (_, _) => OpenSettings();
        var updates = new MenuItem { Header = "Güncellemeleri Kontrol Et…", IsEnabled = _updates is not null };
        updates.Click += (_, _) => OpenUpdates(check: true);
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
        _settingsWindow = new SettingsWindow(model, openUpdates: _updates is null ? null : () => OpenUpdates(check: true)) { Owner = this };
        _settingsWindow.Closed += (_, _) => { model.Detach(); _settingsWindow = null; };
        _settingsWindow.Show();
    }

    /// Tek güncelleme penceresi; `check` ise açılırken yeniden denetler.
    public void OpenUpdates(bool check)
    {
        if (_updates is null) return;
        if (_updateWindow is { } existing)
        {
            existing.Activate();
            if (check) _ = _updates.CheckAsync(manual: true);
            return;
        }
        _updateWindow = new UpdateWindow(_updates, _version, check) { Owner = this };
        _updateWindow.Closed += (_, _) => _updateWindow = null;
        _updateWindow.Show();
    }
}
