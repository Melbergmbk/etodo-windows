using System.Windows;
using System.Windows.Media;

namespace Etodo.App.Shell;

/// Başlık düğmesinin üstüne gelince çizilecek zemin (kapat düğmesinde kırmızı).
public static class CaptionHover
{
    public static readonly DependencyProperty BrushProperty = DependencyProperty.RegisterAttached(
        "Brush", typeof(Brush), typeof(CaptionHover), new PropertyMetadata(Brushes.Transparent));

    public static Brush GetBrush(DependencyObject o) => (Brush)o.GetValue(BrushProperty);
    public static void SetBrush(DependencyObject o, Brush value) => o.SetValue(BrushProperty, value);
}
