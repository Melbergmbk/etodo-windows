using System.Windows;
using System.Windows.Controls;

namespace Etodo.App.Views;

/// Kod içinde kurulan görünümler için kısa yardımcılar; renk ve stiller temadan (DynamicResource) gelir.
internal static class Ui
{
    public static TextBlock Text(string text, string? style = null, double? size = null)
    {
        var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (style is not null) t.SetResourceReference(FrameworkElement.StyleProperty, style);
        if (size is { } s) t.FontSize = s;
        return t;
    }

    public static TextBlock Icon(string glyph, double size = 14, string? brush = null)
    {
        var t = new TextBlock { Text = glyph, FontSize = size };
        t.SetResourceReference(FrameworkElement.StyleProperty, "Icon");
        if (brush is not null) t.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return t;
    }

    public static T Styled<T>(this T element, string style) where T : FrameworkElement
    {
        element.SetResourceReference(FrameworkElement.StyleProperty, style);
        return element;
    }

    public static T Brush<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        element.SetResourceReference(property, key);
        return element;
    }

    public static Button Button(string text, string style, Action click, string? name = null)
    {
        var b = new Button { Content = text }.Styled(style);
        AutomationName(b, name ?? text);
        b.Click += (_, _) => click();
        return b;
    }

    /// Simge düğmesi: ekran okuyucu ve ipucu için Türkçe ad zorunlu.
    public static Button IconButton(string glyph, string name, Action click, double glyphSize = 10.5, double box = 24)
    {
        var b = new Button { Width = box, Height = box, ToolTip = name }.Styled("Button.Icon");
        var icon = Icon(glyph, glyphSize);
        icon.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = b });
        b.Content = icon;
        AutomationName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    public static void AutomationName(DependencyObject element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);

    /// Etiketli satır: "Biçim", "Kalite", "Kayıt"; etiket sütunu Mac'teki gibi sabit genişlikte.
    public static Grid OptionRow(string label, UIElement content, VerticalAlignment labelAlign = VerticalAlignment.Center)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var l = Text(label, "Text.Sub");
        l.VerticalAlignment = labelAlign;
        if (labelAlign == VerticalAlignment.Top) l.Margin = new Thickness(0, 5, 0, 0);
        grid.Children.Add(l);
        Grid.SetColumn(content, 1);
        grid.Children.Add(content);
        return grid;
    }

    /// Görünüm ekrandayken dinler; ekrandan kalkınca bırakır (ön izleme her yeni linkte yeniden kurulur).
    public static void Listen(FrameworkElement view, System.ComponentModel.INotifyPropertyChanged source,
        System.ComponentModel.PropertyChangedEventHandler handler)
    {
        view.Loaded += (_, _) => { source.PropertyChanged -= handler; source.PropertyChanged += handler; };
        view.Unloaded += (_, _) => source.PropertyChanged -= handler;
    }

    /// Listen'in koleksiyon karşılığı.
    public static void ListenCollection(FrameworkElement view, System.Collections.Specialized.INotifyCollectionChanged source,
        System.Collections.Specialized.NotifyCollectionChangedEventHandler handler)
    {
        view.Loaded += (_, _) => { source.CollectionChanged -= handler; source.CollectionChanged += handler; };
        view.Unloaded += (_, _) => source.CollectionChanged -= handler;
    }

    /// Ekran okuyucuya metni duyurur (bildirim, durum değişikliği).
    public static void Announce(FrameworkElement element)
    {
        System.Windows.Automation.AutomationProperties.SetLiveSetting(element, System.Windows.Automation.AutomationLiveSetting.Polite);
        (System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(element)
            ?? System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(element))
            ?.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
    }

    public static bool Animations => SystemParameters.ClientAreaAnimation;
}
