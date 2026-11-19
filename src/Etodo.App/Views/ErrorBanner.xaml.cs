using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Turuncu hata şeridi: kullanıcıya Türkçe açıklama; isteyene ayrıntı ve kopyalanabilir sorun bildirimi.
public partial class ErrorBanner : UserControl
{
    private MainViewModel? _model;
    private ShownError? _error;
    private Action? _onClose;

    public ErrorBanner() => InitializeComponent();

    public void Show(MainViewModel model, ShownError error, Action? onClose, bool expanded = false)
    {
        _model = model;
        _error = error;
        _onClose = onClose;
        Message.Text = error.Error.Message;
        Report.Text = model.ReportText(error);
        Toggle.Visibility = error.DetailText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Close.Visibility = onClose is null ? Visibility.Collapsed : Visibility.Visible;
        SetExpanded(expanded && error.DetailText.Length > 0);
        Copy.Content = "Sorun Bildirimini Kopyala";
    }

    private void SetExpanded(bool on)
    {
        Details.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Toggle.Content = on ? "Ayrıntıları gizle" : "Ayrıntıları göster";
    }

    private void OnToggle(object sender, RoutedEventArgs e) => SetExpanded(Details.Visibility != Visibility.Visible);
    private void OnClose(object sender, RoutedEventArgs e) => _onClose?.Invoke();

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_model is null || _error is null) return;
        _model.CopyReport(_error);
        Copy.Content = "Kopyalandı";
    }
}
