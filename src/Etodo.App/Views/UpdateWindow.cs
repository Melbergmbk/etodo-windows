using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Etodo.App.Shell;
using Etodo.Presentation.Updates;

namespace Etodo.App.Views;

/// Güncelleme penceresi: denetleniyor / güncel / denetlenemedi / yeni sürüm (notlar, ilerleme, Şimdi güncelle).
public sealed class UpdateWindow : GlassWindow
{
    private readonly UpdateViewModel _model;
    private readonly string _currentVersion;
    private readonly StackPanel _body = new();

    public UpdateWindow(UpdateViewModel model, string currentVersion, bool check, bool screenshot = false)
    {
        _model = model;
        _currentVersion = currentVersion;
        ForceFallback = screenshot;
        Title = "Etodo";
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var icon = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Etodo.png")), Width = 48, Height = 48,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 14, 0),
        };
        var dock = new DockPanel { Margin = new Thickness(22, 6, 22, 20), Children = { icon, _body } };
        DockPanel.SetDock(icon, Dock.Left);
        Content = dock;

        model.PropertyChanged += OnChanged;
        Closed += (_, _) => model.PropertyChanged -= OnChanged;
        Build();
        if (check) _ = model.CheckAsync(manual: true);
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e) => Build();

    private void Build()
    {
        _body.Children.Clear();
        if (_model.IsChecking)
        {
            _body.Children.Add(Heading("Güncellemeler denetleniyor…"));
            _body.Children.Add(new ProgressBar { IsIndeterminate = true, Margin = new Thickness(0, 14, 0, 6) }.Styled("Progress.Thin"));
            return;
        }
        if (_model.Available is not { } update)
        {
            var failed = _model.Message == UpdateViewModel.FailedText;
            _body.Children.Add(Heading(failed ? "Güncellemeler denetlenemedi" : "Etodo güncel"));
            _body.Children.Add(Paragraph(failed ? _model.Message! : $"Sürüm {_currentVersion} kullanıyorsun."));
            _body.Children.Add(Buttons(null, ("Tamam", Close)));
            return;
        }

        _body.Children.Add(Heading("Yeni sürüm var"));
        _body.Children.Add(Paragraph(_model.IsReady
            ? $"Etodo {update.DisplayVersion} hazır. Şimdi güncellersen uygulama kapanıp yeniden açılır; yoksa Etodo'yu kapatınca kendiliğinden kurulur."
            : $"Etodo {update.DisplayVersion} indirilip kurulacak; uygulama kapanıp yeniden açılır."));
        if (update.Notes is { } notes)
        {
            var text = Paragraph(notes);
            text.FontSize = 12;
            text.Margin = new Thickness(0);
            _body.Children.Add(new Border { Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 10, 0, 0), Child = text }.Styled("Card"));
        }
        if (_model.InstallProgress is { } progress)
        {
            _body.Children.Add(new ProgressBar { Value = progress, Margin = new Thickness(0, 14, 0, 0) }.Styled("Progress.Thin"));
            var label = Ui.Text("Güncelleme indiriliyor…", "Text.Small");
            label.Margin = new Thickness(0, 6, 0, 0);
            _body.Children.Add(label);
        }
        if (_model.Message is { } message)
        {
            var warn = Paragraph(message);
            warn.FontSize = 12;
            warn.Brush(TextBlock.ForegroundProperty, "Brush.Warning");
            _body.Children.Add(warn);
        }
        var installing = _model.InstallProgress is not null;
        _body.Children.Add(Buttons(installing ? null : ("Şimdi güncelle", () => _ = _model.InstallAsync()), ("Sonra", Close)));
    }

    private static TextBlock Heading(string text) => Ui.Text(text, "Text.Strong", 14);

    private static TextBlock Paragraph(string text)
    {
        var t = Ui.Text(text, "Text.Base", 12.5);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = 18;
        t.Margin = new Thickness(0, 8, 0, 0);
        return t;
    }

    private static StackPanel Buttons((string Text, Action Click)? primary, (string Text, Action Click) secondary)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var second = Ui.Button(secondary.Text, primary is null ? "Button.Accent" : "Button.Subtle", secondary.Click);
        second.IsCancel = true;
        if (primary is null)
        {
            second.IsDefault = true;
            second.Padding = new Thickness(20, 5, 20, 5);
            second.MinHeight = 28;
            panel.Children.Add(second);
            return panel;
        }
        second.Margin = new Thickness(0, 0, 8, 0);
        panel.Children.Add(second);
        var main = Ui.Button(primary.Value.Text, "Button.Accent", primary.Value.Click);
        main.IsDefault = true;
        main.Padding = new Thickness(18, 5, 18, 5);
        main.MinHeight = 28;
        panel.Children.Add(main);
        return panel;
    }
}
