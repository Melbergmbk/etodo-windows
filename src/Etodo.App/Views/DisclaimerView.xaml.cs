using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;

namespace Etodo.App.Views;

public partial class DisclaimerView : UserControl
{
    private readonly MainViewModel _model;

    public DisclaimerView(MainViewModel model)
    {
        _model = model;
        InitializeComponent();
        Loaded += (_, _) => Accept.Focus();
    }

    private void OnAccept(object sender, RoutedEventArgs e) => _model.AcceptDisclaimer();
}
