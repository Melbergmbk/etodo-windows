using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;

namespace Etodo.App.Views;

public partial class SetupView : UserControl
{
    private readonly MainViewModel _model;

    public SetupView(MainViewModel model)
    {
        _model = model;
        DataContext = model;
        InitializeComponent();
        model.PropertyChanged += OnChanged;
        Unloaded += (_, _) => model.PropertyChanged -= OnChanged;
        Loaded += (_, _) => { model.PropertyChanged -= OnChanged; model.PropertyChanged += OnChanged; Update(); };
        Update();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.ToolsState) or nameof(MainViewModel.Error)) Update();
    }

    private void Update()
    {
        var failed = _model.ToolsState == ToolsState.Failed;
        Heading.Text = failed ? "Kurulum tamamlanamadı" : "Hazırlanıyor";
        FailedPanel.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
        if (_model.Error is { } error) Banner.Show(_model, error, onClose: null);
        Banner.Visibility = failed && _model.Error is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRetry(object sender, RoutedEventArgs e) => _ = _model.PrepareToolsAsync();
}
