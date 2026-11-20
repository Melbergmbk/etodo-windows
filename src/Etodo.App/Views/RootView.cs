using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Ana pencere akışı: hukuki uyarı → (araç eksikse) kurulum → ana görünüm; üstte kendiliğinden kaybolan bildirim.
public sealed class RootView : Grid
{
    private readonly MainViewModel _model;
    private readonly ContentControl _page = new() { Focusable = false };
    private readonly Border _toast;
    private readonly TextBlock _toastText = new() { FontSize = 12, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
    private readonly bool _screenshot;

    public RootView(MainViewModel model, bool screenshot)
    {
        _model = model;
        _screenshot = screenshot;
        DataContext = model;
        var column = new Border { Width = 520, Margin = new Thickness(0, 4, 0, 22), Child = _page, HorizontalAlignment = HorizontalAlignment.Center };
        Children.Add(column);

        var check = new TextBlock { Text = "", Margin = new Thickness(0, 0, 8, 0), FontSize = 14 };
        check.SetResourceReference(StyleProperty, "Icon");
        check.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Success");
        _toast = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 6, 14, 6),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
            Visibility = Visibility.Collapsed,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.12, Direction = 270 },
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { check, _toastText } },
        };
        _toast.SetResourceReference(Border.BackgroundProperty, "Brush.ToastBack");
        _toast.SetResourceReference(Border.BorderBrushProperty, "Brush.GlassStroke");
        Children.Add(_toast);

        model.PropertyChanged += OnChanged;
        Update();
        if (!screenshot) _ = model.PrepareToolsAsync();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.DisclaimerAccepted):
                Update();
                if (!_screenshot) _ = _model.PrepareToolsAsync();
                break;
            case nameof(MainViewModel.ToolsState):
            case nameof(MainViewModel.Toast):
                Update();
                break;
        }
    }

    private void Update()
    {
        UIElement next = !_model.DisclaimerAccepted ? Reuse<DisclaimerView>(() => new DisclaimerView(_model))
            : _model.ToolsState switch
            {
                ToolsState.Ready => Reuse<MainView>(() => new MainView(_model)),
                ToolsState.Preparing or ToolsState.Failed => Reuse<SetupView>(() => new SetupView(_model)),
                _ => Reuse<CheckingView>(() => new CheckingView()),
            };
        if (!ReferenceEquals(_page.Content, next)) _page.Content = next;
        _toastText.Text = _model.Toast ?? "";
        _toast.Visibility = _model.Toast is null ? Visibility.Collapsed : Visibility.Visible;
        if (_model.Toast is not null) Ui.Announce(_toastText);
    }

    private T Reuse<T>(Func<T> make) where T : UIElement => _page.Content as T ?? make();
}

/// Araçlar denetlenirken kısa süre görünen sade bekleme.
public sealed class CheckingView : Border
{
    public CheckingView()
    {
        MinHeight = 120;
        var text = new TextBlock { Text = "Araçlar denetleniyor…", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        text.SetResourceReference(StyleProperty, "Text.Sub");
        Child = text;
    }
}
