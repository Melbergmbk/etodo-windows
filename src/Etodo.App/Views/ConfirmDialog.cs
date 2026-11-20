using System.Windows;
using System.Windows.Controls;
using Etodo.App.Shell;

namespace Etodo.App.Views;

/// Uygulamanın kendi görünümünde küçük soru penceresi (Windows'un hazır mesaj kutusu yerine).
public sealed class ConfirmDialog : GlassWindow
{
    private ConfirmDialog(string title, string message, string accept, string cancel)
    {
        Title = "Etodo";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var heading = Ui.Text(title, "Text.Strong", 14);
        var text = Ui.Text(message, "Text.Base", 12.5);
        text.TextWrapping = TextWrapping.Wrap;
        text.Margin = new Thickness(0, 8, 0, 0);
        var no = Ui.Button(cancel, "Button.Subtle", () => { DialogResult = false; });
        no.IsCancel = true;
        no.Margin = new Thickness(0, 0, 8, 0);
        var yes = Ui.Button(accept, "Button.Accent", () => { DialogResult = true; });
        yes.IsDefault = true;
        yes.Padding = new Thickness(20, 5, 20, 5);
        yes.MinHeight = 28;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0),
            Children = { no, yes },
        };
        Content = new StackPanel { Margin = new Thickness(22, 6, 22, 20), Children = { heading, text, buttons } };
    }

    public static bool Ask(Window owner, string title, string message, string accept, string cancel)
    {
        var dialog = new ConfirmDialog(title, message, accept, cancel) { Owner = owner };
        return dialog.ShowDialog() == true;
    }
}
