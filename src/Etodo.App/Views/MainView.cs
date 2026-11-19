using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Ana görünüm: site sekmeleri, link, ön izleme, biçim, kalite, kayıt yeri, İndir ve indirmeler listesi.
public sealed class MainView : StackPanel
{
    public MainView(MainViewModel model)
    {
        Margin = new Thickness(0, 4, 0, 0);
        Children.Add(new SiteTabs(model));
        var hint = new TextBlock
        {
            Text = "Nereden indireceğini seç ya da linki yapıştır (Ctrl+V).",
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 28, 0, 18),
        };
        hint.SetResourceReference(StyleProperty, "Text.Sub");
        Children.Add(hint);
    }
}
