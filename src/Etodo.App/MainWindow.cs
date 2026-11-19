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

    public MainWindow(MainViewModel model, bool screenshot = false)
    {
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
}
