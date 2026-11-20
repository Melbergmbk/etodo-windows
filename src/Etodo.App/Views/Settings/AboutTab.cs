using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using Etodo.Core;
using Etodo.Presentation;
using static Etodo.App.Views.Settings.SettingsParts;

namespace Etodo.App.Views.Settings;

/// Hakkında: simge, sürüm, geliştiren, kullanım uyarısı ve açık kaynak listesi.
public sealed class AboutTab : StackPanel
{
    public AboutTab(SettingsViewModel model, Action? openUpdates = null)
    {
        var icon = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Etodo.png")), Width = 64, Height = 64,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        Children.Add(icon);
        Children.Add(Centered(Ui.Text(AppIdentity.DisplayName, "Text.Strong", 15), 8));
        Children.Add(Centered(Ui.Text(model.Version, "Text.Sub"), 2));

        var badge = new Border
        {
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.Text("MBK", "Text.Small", 9.5),
        }.Brush(Border.BorderBrushProperty, "Brush.Tertiary");
        ((TextBlock)badge.Child).FontWeight = FontWeights.Bold;
        var by = new StackPanel { Orientation = Orientation.Horizontal, Children = { badge, Ui.Text(About.Developer, "Text.Sub") } };
        Children.Add(Centered(by, 10));

        var updates = new Button { Content = "Güncellemeleri Kontrol Et…", IsEnabled = openUpdates is not null }.Styled("Button.Subtle");
        if (openUpdates is not null) updates.Click += (_, _) => openUpdates();
        Ui.AutomationName(updates, "Güncellemeleri Kontrol Et");
        Children.Add(Centered(updates, 12));

        var disclaimer = new StackPanel { Children = { Ui.Text(About.DisclaimerTitle, "Text.Strong") } };
        foreach (var p in About.DisclaimerParagraphs) disclaimer.Children.Add(Paragraph(p, new Thickness(0, 8, 0, 0)));
        Children.Add(new Border { Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(0, 18, 0, 0), Child = disclaimer }.Styled("Card"));

        var credits = new StackPanel { Margin = new Thickness(2, 14, 0, 0), Children = { Ui.Text("Kullanılan açık kaynak yazılımlar", "Text.Strong") } };
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var item in About.OpenSource)
        {
            var link = Ui.Button(item.Name, "Button.Link", () => Open(item.Url), $"{item.Name} sitesini aç");
            link.ToolTip = item.Url;
            var license = Ui.Text(item.License, "Text.Small");
            license.Margin = new Thickness(6, 0, 0, 0);
            grid.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2), Children = { link, license } });
        }
        credits.Children.Add(grid);
        credits.Children.Add(Paragraph(About.OpenSourceNote, new Thickness(0, 8, 0, 0)));
        Children.Add(credits);
    }

    private static FrameworkElement Centered(FrameworkElement e, double top)
    {
        e.HorizontalAlignment = HorizontalAlignment.Center;
        e.Margin = new Thickness(e.Margin.Left, top, e.Margin.Right, 0);
        return e;
    }

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }
}
