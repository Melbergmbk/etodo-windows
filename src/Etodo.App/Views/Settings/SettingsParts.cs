using System.Windows;
using System.Windows.Controls;

namespace Etodo.App.Views.Settings;

/// Ayarlar sekmelerinde ortak parçalar: başlıklı bölüm kartı ve simgeli satır.
internal static class SettingsParts
{
    public static StackPanel Section(string title, params UIElement[] rows)
    {
        var card = new StackPanel();
        for (var i = 0; i < rows.Length; i++)
        {
            if (i > 0) card.Children.Add(new Border { Margin = new Thickness(14, 0, 0, 0) }.Styled("Divider"));
            card.Children.Add(rows[i]);
        }
        var heading = Ui.Text(title, "Text.Section");
        heading.Margin = new Thickness(2, 0, 0, 6);
        return new StackPanel { Children = { heading, new Border { Child = card }.Styled("Card") } };
    }

    /// Simge + başlık + açıklama (Gizlilik'teki yerler, Genel'deki not).
    public static FrameworkElement Item(string glyph, string title, string text, string iconBrush = "Brush.AccentText", UIElement? accessory = null)
    {
        var icon = Ui.Icon(glyph, 15, iconBrush);
        icon.Width = 22;
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 1, 10, 0);
        var body = new StackPanel { Children = { Ui.Text(title, "Text.Base", 13) } };
        body.Children.Add(Paragraph(text, new Thickness(0, 2, 0, 0)));
        if (accessory is not null) body.Children.Add(accessory);
        var dock = new DockPanel { Margin = new Thickness(14, 10, 14, 10), Children = { icon, body } };
        DockPanel.SetDock(icon, Dock.Left);
        return dock;
    }

    public static TextBlock Paragraph(string text, Thickness margin)
    {
        var t = Ui.Text(text, "Text.Small");
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = 17;
        t.Margin = margin;
        return t;
    }

    public static Grid Labeled(string label, UIElement content)
    {
        var grid = new Grid { Margin = new Thickness(14, 10, 14, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(Ui.Text(label, "Text.Base", 13));
        Grid.SetColumn(content, 1);
        grid.Children.Add(content);
        return grid;
    }
}
