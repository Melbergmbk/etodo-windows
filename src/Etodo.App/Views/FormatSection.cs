using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Biçim ve kalite çipleri (her kalitenin altında tahmini boyut), YouTube'da altyazı, oynatıcı uyarısı.
public sealed class FormatSection : StackPanel
{
    private static readonly string[] Watched =
        [nameof(MainViewModel.FormatKind), nameof(MainViewModel.VideoChips), nameof(MainViewModel.AudioChips),
         nameof(MainViewModel.QualityIsOriginal), nameof(MainViewModel.OffersSubtitles), nameof(MainViewModel.PlayerWarning),
         nameof(MainViewModel.Subtitles)];

    private readonly MainViewModel _model;
    private readonly string _group = "Kalite" + Guid.NewGuid().ToString("N");

    public FormatSection(MainViewModel model)
    {
        _model = model;
        Ui.Listen(this, model, OnChanged);
        Build();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && Watched.Contains(name)) Build();
    }

    private void Build()
    {
        var focused = IsKeyboardFocusWithin && System.Windows.Input.Keyboard.FocusedElement is RadioButton { Tag: string tag } ? tag : null;
        Children.Clear();
        var video = _model.FormatKind == FormatKind.Video;
        var kinds = new WrapPanel();
        kinds.Children.Add(Chip("Video", null, video, _group + "b", () => _model.FormatKind = FormatKind.Video));
        kinds.Children.Add(Chip("Yalnız ses (MP3)", null, !video, _group + "b", () => _model.FormatKind = FormatKind.Audio));
        Children.Add(Ui.OptionRow("Biçim", kinds, VerticalAlignment.Top));

        var chips = video ? _model.VideoChips : _model.AudioChips;
        UIElement quality;
        if (video && (_model.QualityIsOriginal || chips.Count == 0))
            quality = Ui.Text(_model.QualityIsOriginal ? "Orijinal kalite" : "En iyi kalite", "Text.Sub");
        else
        {
            var panel = new WrapPanel();
            foreach (var chip in chips)
            {
                var value = chip.Value;
                panel.Children.Add(Chip(chip.Label, chip.SizeText, chip.IsSelected, _group, () => _model.SelectQuality(value)));
            }
            quality = panel;
        }
        Children.Add(Spaced(Ui.OptionRow("Kalite", quality, VerticalAlignment.Top)));

        if (_model.OffersSubtitles)
        {
            var box = new CheckBox { Content = "Türkçe ya da İngilizce altyazı ekle (varsa)", IsChecked = _model.Subtitles }.Styled("Check");
            box.Click += (_, _) => _model.Subtitles = box.IsChecked == true;
            var row = Ui.OptionRow("Altyazı", box);
            row.Margin = new Thickness(0, 2, 0, 6);
            Children.Add(row);
        }

        if (_model.PlayerWarning is { } warning)
        {
            var icon = Ui.Icon("", 12, "Brush.SubText");
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 1, 6, 0);
            var text = Ui.Text(warning, "Text.Small");
            text.TextWrapping = TextWrapping.Wrap;
            var note = new DockPanel { Margin = new Thickness(60, 2, 0, 6), Children = { icon, text } };
            DockPanel.SetDock(icon, Dock.Left);
            Children.Add(note);
        }
        if (focused is not null)
            Dispatcher.BeginInvoke(() => FindChip(this, focused)?.Focus());
    }

    private static FrameworkElement Spaced(FrameworkElement e)
    {
        e.Margin = new Thickness(0, 4, 0, 0);
        return e;
    }

    /// İki satırlı çip: üstte ad, altta (biliniyorsa) tahmini boyut.
    private static RadioButton? FindChip(DependencyObject parent, string tag)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is RadioButton { Tag: string t } chip && t == tag) return chip;
            if (FindChip(child, tag) is { } found) return found;
        }
        return null;
    }

    private static RadioButton Chip(string label, string? size, bool selected, string group, Action select)
    {
        var content = new StackPanel { Children = { new TextBlock { Text = label, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center } } };
        if (size is not null)
            content.Children.Add(new TextBlock { Text = size, FontSize = 10.5, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 1, 0, 0) });
        var chip = new RadioButton { Content = content, IsChecked = selected, GroupName = group, Margin = new Thickness(0, 0, 6, 6), Tag = label }.Styled("Chip");
        Ui.AutomationName(chip, size is null ? label : $"{label}, {size}");
        chip.Checked += (_, _) => { if (!selected) select(); };
        return chip;
    }
}
