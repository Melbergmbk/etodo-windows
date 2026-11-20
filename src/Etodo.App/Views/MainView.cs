using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Ana görünüm, yukarıdan aşağı: site sekmeleri → link → (hata) → ön izleme → Biçim/Kalite → Kayıt → İndir → İndirmeler.
/// Ölçüler Mac'teki `MainView` ile aynı: 18 · 16 · 16 · 10 · 18 · 20 px.
public sealed class MainView : StackPanel
{
    private static readonly string[] Watched =
        [nameof(MainViewModel.Site), nameof(MainViewModel.Preview), nameof(MainViewModel.Error), nameof(MainViewModel.CookieNotice),
         nameof(MainViewModel.History), nameof(MainViewModel.IsBusy)];

    private readonly MainViewModel _model;
    private readonly LinkField _link;
    private readonly TextBlock _hint;
    private readonly ErrorBanner _error = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly ContentControl _notice = new() { Focusable = false, Margin = new Thickness(0, 16, 0, 0) };
    private readonly ContentControl _preview = new() { Focusable = false };
    private readonly DownloadsList _downloads;
    private PreviewState? _shownPreview;

    public MainView(MainViewModel model)
    {
        _model = model;
        Children.Add(new SiteTabs(model) { HorizontalAlignment = HorizontalAlignment.Center });
        _hint = Ui.Text("Nereden indireceğini seç ya da linki yapıştır (Ctrl+V).", "Text.Sub");
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.Margin = new Thickness(0, 14, 0, 0);
        Children.Add(_hint);
        _link = new LinkField(model) { Margin = new Thickness(0, 18, 0, 0) };
        Children.Add(_link);
        Children.Add(_error);
        Children.Add(_notice);
        Children.Add(_preview);
        _downloads = new DownloadsList(model) { Margin = new Thickness(0, 20, 0, 0) };
        Children.Add(_downloads);

        Ui.Listen(this, model, OnChanged);
        // İndir'e basılınca form temizlenir; odak bir sonraki link için kutuya döner.
        Ui.ListenCollection(this, model.Queue, (_, e) =>
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add)
                Dispatcher.BeginInvoke(() => { if (Window.GetWindow(this)?.IsActive == true) _link.Focus(); });
        });
        Loaded += OnLoaded;
        Update();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Ctrl+V pencerenin her yerinde linki yapıştırır; link kutusu odaktaysa kutunun kendi yapıştırması çalışır.
        if (Window.GetWindow(this) is not { } window) return;
        window.PreviewKeyDown -= OnWindowKey;
        window.PreviewKeyDown += OnWindowKey;
        Update();
        if (_model.Site is not null) _link.Focus();
    }

    private void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control || _link.HasFocus || Keyboard.FocusedElement is TextBox) return;
        _model.PasteFromClipboard();
        _link.Focus();
        e.Handled = true;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && Watched.Contains(name)) Update();
    }

    private void Update()
    {
        var hasSite = _model.Site is not null;
        _hint.Visibility = hasSite ? Visibility.Collapsed : Visibility.Visible;
        _link.Visibility = hasSite ? Visibility.Visible : Visibility.Collapsed;

        if (_model.Error is { } error)
        {
            _error.Show(_model, error, _model.DismissError);
            _error.Visibility = Visibility.Visible;
        }
        else _error.Visibility = Visibility.Collapsed;

        if (_model.CookieNotice is { } browser)
        {
            if (_notice.Content is not CookieNotice) _notice.Content = new CookieNotice(_model, browser);
            _notice.Visibility = Visibility.Visible;
        }
        else
        {
            _notice.Content = null;
            _notice.Visibility = Visibility.Collapsed;
        }

        // Ön izleme yalnız durumu değişince yeniden kurulur; çip ve kayıt yeri kendi değişikliklerini dinler.
        if (!Equals(_shownPreview, _model.Preview))
        {
            _shownPreview = _model.Preview;
            _preview.Content = Preview(_model.Preview);
        }
        _downloads.Visibility = _model.Queue.Count + _model.History.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private UIElement? Preview(PreviewState state)
    {
        switch (state)
        {
            case PreviewState.LoadingState:
                return new PreviewSkeleton { Margin = new Thickness(0, 16, 0, 0) };
            case PreviewState.Media(var info):
                return new StackPanel
                {
                    Margin = new Thickness(0, 16, 0, 0),
                    Children =
                    {
                        new PreviewCard(info),
                        new FormatSection(_model) { Margin = new Thickness(0, 16, 0, 0) },
                        new DestinationPicker(_model) { Margin = new Thickness(0, 4, 0, 0) },
                        new DownloadBar(_model) { Margin = new Thickness(0, 18, 0, 0) },
                    },
                };
            case PreviewState.GalleryState:
                return new StackPanel
                {
                    Margin = new Thickness(0, 16, 0, 0),
                    Children =
                    {
                        new PreviewCard(null),
                        new DestinationPicker(_model) { Margin = new Thickness(0, 16, 0, 0) },
                        new DownloadBar(_model) { Margin = new Thickness(0, 18, 0, 0) },
                    },
                };
            default:
                return null;
        }
    }
}
