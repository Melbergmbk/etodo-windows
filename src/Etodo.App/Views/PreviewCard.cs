using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Etodo.Core;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Ön izleme kartı: küçük resim (süre rozetiyle), başlık (en çok 2 satır) ve kanal adı. Galeri için fotoğraf simgesi.
public sealed class PreviewCard : Border
{
    private const double ThumbWidth = 132, ThumbHeight = 74;

    public PreviewCard(MediaInfo? info)
    {
        this.Styled("Card");
        Padding = new Thickness(10);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(Thumbnail(info));

        var title = Ui.Text(info is null ? "Galeri gönderisi" : info.Title.Length > 0 ? info.Title : "Başlıksız", "Text.Strong", 14);
        title.TextWrapping = TextWrapping.Wrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        title.LineHeight = 19;
        title.MaxHeight = 38;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Children = { title } };
        var subtitle = info?.Uploader;
        if (subtitle is { Length: > 0 })
        {
            var sub = Ui.Text(subtitle, "Text.Sub");
            sub.TextWrapping = TextWrapping.NoWrap;
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            sub.Margin = new Thickness(0, 3, 0, 0);
            text.Children.Add(sub);
        }
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        Child = grid;
        Ui.AutomationName(this, title.Text);
    }

    private static FrameworkElement Thumbnail(MediaInfo? info)
    {
        var frame = new Border
        {
            Width = ThumbWidth, Height = ThumbHeight, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
            ClipToBounds = true,
        };
        frame.Brush(BackgroundProperty, "Brush.Hover").Brush(BorderBrushProperty, "Brush.GlassStroke");
        var layers = new Grid();
        layers.Children.Add(Ui.Icon(info is null ? "" : "", 22, "Brush.Tertiary").Centered());
        if (info?.ThumbnailUrl is { } url)
        {
            var image = new Border { CornerRadius = new CornerRadius(5) };
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = url;
            bitmap.DecodePixelWidth = (int)(ThumbWidth * 2);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            // Resim inemezse simge yerinde kalır.
            bitmap.DownloadFailed += (_, _) => image.Background = null;
            image.Background = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
            layers.Children.Add(image);
        }
        if (Formatting.Duration(info?.DurationSeconds) is { } duration)
        {
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xB3, 0, 0, 0)), CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(5),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock { Text = duration, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
            };
            layers.Children.Add(badge);
        }
        frame.Child = layers;
        return frame;
    }
}

/// Bilgi gelirken gösterilen iskelet kart; animasyonlar kapalıysa durağan.
public sealed class PreviewSkeleton : Border
{
    public PreviewSkeleton()
    {
        this.Styled("Card");
        Padding = new Thickness(10);
        Ui.AutomationName(this, "Bilgi alınıyor");
        var bars = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        foreach (var (w, h) in new[] { (230.0, 11.0), (150.0, 11.0), (96.0, 9.0) })
            bars.Children.Add(Block(w, h, new Thickness(0, 4, 0, 4), h / 2));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { Block(132, 74, new Thickness(0), 6), bars } };
        Child = row;
        if (Ui.Animations)
        {
            var pulse = new DoubleAnimation(1, 0.45, TimeSpan.FromSeconds(0.8))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            row.BeginAnimation(OpacityProperty, pulse);
        }
    }

    private static Border Block(double w, double h, Thickness margin, double radius)
    {
        var b = new Border { Width = w, Height = h, Margin = margin, CornerRadius = new CornerRadius(radius), HorizontalAlignment = HorizontalAlignment.Left };
        return b.Brush(BackgroundProperty, "Brush.Pressed");
    }
}

internal static class LayoutExtensions
{
    public static T Centered<T>(this T e) where T : FrameworkElement
    {
        e.HorizontalAlignment = HorizontalAlignment.Center;
        e.VerticalAlignment = VerticalAlignment.Center;
        return e;
    }
}
