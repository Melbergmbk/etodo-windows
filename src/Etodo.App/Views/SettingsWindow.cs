using System.Windows;
using System.Windows.Controls;
using Etodo.App.Shell;
using Etodo.App.Views.Settings;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// "Etodo Ayarları": üstte dört simgeli sekme (Genel · Araçlar · Gizlilik · Hakkında); yalnız küçült ve kapat.
public sealed class SettingsWindow : GlassWindow
{
    private static readonly (string Glyph, string Name)[] Tabs =
        [("", "Genel"), ("", "Araçlar"), ("", "Gizlilik"), ("", "Hakkında")];

    private readonly SettingsViewModel _model;
    private readonly Action? _openUpdates;
    private readonly ContentControl _page = new() { Focusable = false };
    private readonly List<RadioButton> _buttons = [];
    private readonly string _group = "Ayar" + Guid.NewGuid().ToString("N");

    public SettingsWindow(SettingsViewModel model, int tab = 0, bool screenshot = false, Action? openUpdates = null)
    {
        _model = model;
        _openUpdates = openUpdates;
        ForceFallback = screenshot;
        Title = "Etodo Ayarları";
        Width = 600;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 8) };
        for (var i = 0; i < Tabs.Length; i++)
        {
            var index = i;
            var icon = Ui.Icon(Tabs[i].Glyph, 18);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.SetBinding(System.Windows.Controls.TextBlock.ForegroundProperty,
                new System.Windows.Data.Binding(nameof(Foreground)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(RadioButton), 1) });
            var label = new TextBlock { Text = Tabs[i].Name, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            var button = new RadioButton { GroupName = _group, Content = new StackPanel { Children = { icon, label } } }.Styled("SettingsTab");
            Ui.AutomationName(button, Tabs[i].Name);
            button.Checked += (_, _) => Show(index);
            _buttons.Add(button);
            bar.Children.Add(button);
        }
        var divider = new Border().Styled("Divider");
        _page.Margin = new Thickness(22, 16, 22, 20);
        Content = new StackPanel { Children = { bar, divider, _page } };
        _buttons[Math.Clamp(tab, 0, Tabs.Length - 1)].IsChecked = true;
        Activated += (_, _) => _model.Refresh();
    }

    private void Show(int index) => _page.Content = index switch
    {
        0 => new GeneralTab(_model),
        1 => new ToolsTab(_model),
        2 => new PrivacyTab(),
        _ => new AboutTab(_model, _openUpdates),
    };
}
