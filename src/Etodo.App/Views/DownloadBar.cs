using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Solda tahmini boyut ("Tahmini boyut: ~1,2 GB · 12:48") ya da galeri notu, sağda İndir. Enter indirir (varsayılan düğme).
public sealed class DownloadBar : DockPanel
{
    private readonly MainViewModel _model;
    private readonly TextBlock _note = Ui.Text("", "Text.Sub");
    private readonly Button _button;

    public DownloadBar(MainViewModel model)
    {
        _model = model;
        MinHeight = 34;
        _button = new Button { IsDefault = true, Padding = new Thickness(26, 7, 26, 7), Margin = new Thickness(14, 0, 0, 0) }.Styled("Button.Accent");
        _button.Click += (_, _) => _model.StartDownload();
        Children.Add(_button);
        SetDock(_button, Dock.Right);
        _note.TextWrapping = TextWrapping.NoWrap;
        _note.TextTrimming = TextTrimming.CharacterEllipsis;
        Children.Add(_note);
        Ui.Listen(this, model, OnChanged);
        Update();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.EstimateText) or nameof(MainViewModel.CanDownload)
            or nameof(MainViewModel.DownloadButtonText) or nameof(MainViewModel.Preview)) Update();
    }

    private void Update()
    {
        _button.Content = _model.DownloadButtonText;
        Ui.AutomationName(_button, _model.DownloadButtonText);
        _button.IsEnabled = _model.CanDownload;
        _note.Text = _model.Preview == PreviewState.Gallery ? "Hepsi tek klasöre, orijinal kalitede iner." : _model.EstimateText ?? "";
    }
}
