using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Core;
using Etodo.Presentation.Updates;

namespace Etodo.App.Views;

/// Başlık çubuğunda dişlinin solu: yeni sürüm varsa vurgu renginde "Yeni sürüm" hapı,
/// kontrol uzun süredir yapılamadıysa soluk simge; aksi hâlde görünmez (Mac'teki UpdateBadge).
public sealed class UpdateBadge : ContentControl
{
    private readonly UpdateViewModel _model;
    private readonly Action _open;

    public UpdateBadge(UpdateViewModel model, Action open)
    {
        _model = model;
        _open = open;
        Focusable = false;
        VerticalAlignment = VerticalAlignment.Center;
        Ui.Listen(this, model, OnChanged);
        Loaded += (_, _) => Update();
        Update();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UpdateViewModel.Badge)) Update();
    }

    private void Update()
    {
        switch (_model.Badge)
        {
            case UpdateBadgeState.UpdateAvailable:
                var icon = Ui.Icon("", 11, "Brush.AccentText");
                icon.Margin = new Thickness(0, 0, 5, 0);
                var text = Ui.Text("Yeni sürüm", "Text.Base", 11.5);
                text.FontWeight = FontWeights.SemiBold;
                text.Brush(TextBlock.ForegroundProperty, "Brush.AccentText");
                var pill = new Button
                {
                    Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Yeni sürüm var", Margin = new Thickness(0, 0, 6, 0),
                    Template = PillTemplate(),
                    Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, text } },
                };
                pill.Click += (_, _) => _open();
                Ui.AutomationName(pill, "Yeni sürüm var");
                Content = pill;
                Visibility = Visibility.Visible;
                break;
            case UpdateBadgeState.CheckOverdue:
                var check = Ui.IconButton("", "Güncellemeleri kontrol et", _open, 11, 28);
                check.Opacity = 0.7;
                Content = check;
                Visibility = Visibility.Visible;
                break;
            default:
                Content = null;
                Visibility = Visibility.Collapsed;
                break;
        }
    }

    private static ControlTemplate PillTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        border.SetValue(Border.PaddingProperty, new Thickness(9, 3, 10, 3));
        border.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }
}
