using System.Windows;
using System.Windows.Controls;
using Etodo.Core;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Giriş gereken bağlantıda tarayıcı oturumu ilk kez kullanılmadan önce bir kez gösterilir.
/// Windows'ta parola penceresi çıkmaz; yalnız ne olacağı anlatılır (Mac'teki Anahtar Zinciri açıklamasının karşılığı).
public sealed class CookieNotice : Border
{
    public CookieNotice(MainViewModel model, Browser browser)
    {
        this.Styled("CardStrong");
        Padding = new Thickness(16, 14, 16, 14);
        this.Brush(BorderBrushProperty, "Brush.Accent");

        var key = Ui.Icon("", 15, "Brush.AccentText");
        key.Margin = new Thickness(0, 0, 8, 0);
        var title = new StackPanel { Orientation = Orientation.Horizontal, Children = { key, Ui.Text($"{browser.DisplayName()} girişin kullanılacak", "Text.Strong", 14) } };
        var body = Paragraph($"Bu bağlantı giriş istiyor. {AppIdentity.DisplayName}, {browser.Locative()}ki oturumunu kullanabilmek için tarayıcının çerezlerini bu bilgisayarda okuyacak.");
        body.Margin = new Thickness(0, 10, 0, 0);
        var privacy = Paragraph("Çerezlerin bu bilgisayardan hiçbir yere gönderilmez. Bu açıklama bir daha gösterilmez.");
        privacy.Brush(TextBlock.ForegroundProperty, "Brush.SubText");
        privacy.FontSize = 12;
        privacy.Margin = new Thickness(0, 6, 0, 0);

        var cancel = Ui.Button("Vazgeç", "Button.Subtle", () => model.AnswerCookieNotice(false));
        cancel.IsCancel = true;
        cancel.Margin = new Thickness(0, 0, 8, 0);
        var proceed = Ui.Button("Devam", "Button.Accent", () => model.AnswerCookieNotice(true));
        proceed.Padding = new Thickness(20, 5, 20, 5);
        proceed.MinHeight = 28;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0),
            Children = { cancel, proceed },
        };
        Child = new StackPanel { Children = { title, body, privacy, buttons } };
    }

    private static TextBlock Paragraph(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 18 };
}
