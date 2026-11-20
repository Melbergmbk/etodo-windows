using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Core;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Süren, sıradaki, olmayan ve biten indirmeler tek listede; satır 46 px, en çok 5 satır görünür, sonrası kaydırılır.
public sealed class DownloadsList : StackPanel
{
    private const double RowHeight = 46;
    private readonly MainViewModel _model;
    private readonly Button _clear;
    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll;
    private ProgressBar? _runningBar;
    private TextBlock? _runningText;

    public DownloadsList(MainViewModel model)
    {
        _model = model;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        _clear = Ui.Button("Bitenleri temizle", "Button.Link", model.ClearFinished);
        _clear.FontSize = 11.5;
        _clear.ToolTip = "Listeden kaldırır; indirilen dosyalara dokunmaz.";
        header.Children.Add(_clear);
        DockPanel.SetDock(_clear, Dock.Right);
        header.Children.Add(Ui.Text("İndirmeler", "Text.Section"));
        Children.Add(header);
        _scroll = new ScrollViewer
        {
            Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        Children.Add(_scroll);

        Ui.ListenCollection(this, model.Queue, OnQueueChanged);
        Ui.Listen(this, model, OnChanged);
        Loaded += (_, _) => Build();
        Build();
    }

    private void OnQueueChanged(object? sender, NotifyCollectionChangedEventArgs e) => Build();

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.History):
            case nameof(MainViewModel.IsBusy):
            case nameof(MainViewModel.ToolsState):
                Build();
                break;
            case nameof(MainViewModel.Phase):
                UpdateRunning();
                break;
        }
    }

    private void Build()
    {
        var hadFocus = _rows.IsKeyboardFocusWithin;
        _rows.Children.Clear();
        _runningBar = null;
        _runningText = null;
        foreach (var item in _model.Queue) _rows.Children.Add(Separated(QueueRow(item)));
        foreach (var record in _model.History) _rows.Children.Add(Separated(HistoryRow(record)));
        var count = _model.Queue.Count + _model.History.Count;
        _scroll.Height = Math.Min(count, 5) * RowHeight;
        _rows.Margin = new Thickness(0, 0, count > 5 ? 10 : 0, 0);
        _clear.Visibility = _model.HasFinished ? Visibility.Visible : Visibility.Collapsed;
        UpdateRunning();
        // Odaktaki satır silindiyse odak listenin ilk düğmesine geçer, pencereden kaybolmaz.
        if (hadFocus)
            Dispatcher.BeginInvoke(() =>
            {
                if (_rows.Children.Count > 0) _rows.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
            });
    }

    private FrameworkElement QueueRow(QueueItem item)
    {
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Title(item.Title) } };
        switch (item.State)
        {
            case QueueState.Queued:
                info.Children.Add(Status($"{item.Detail} · Sırada"));
                break;
            case QueueState.Failed:
                var why = new Button
                {
                    Content = $"{item.Detail} · İndirilemedi — nedenini gör", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 2, 0, 0),
                }.Styled("Button.Link");
                why.Brush(Control.ForegroundProperty, "Brush.Warning");
                why.Click += (_, _) => _model.ShowError(item.Id);
                info.Children.Add(why);
                break;
            default:
                _runningBar = new ProgressBar { Width = 110, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }.Styled("Progress.Thin");
                Ui.AutomationName(_runningBar, $"{item.Title} indirme ilerlemesi");
                _runningText = Status("");
                _runningText.Margin = new Thickness(0);
                info.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0), Children = { _runningBar, _runningText } });
                break;
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (item.State == QueueState.Failed) actions.Children.Add(Named(Ui.IconButton("", "Tekrar dene", () => _model.Retry(item.Id)), item.Title));
        actions.Children.Add(Named(Ui.IconButton("", item.State == QueueState.Running ? "İptal" : "Listeden çıkar", () => _model.Cancel(item.Id)), item.Title));
        return Row(null, info, actions);
    }

    private FrameworkElement HistoryRow(DownloadRecord record)
    {
        var check = Ui.Icon("", 14, "Brush.Success");
        check.Margin = new Thickness(0, 0, 10, 0);
        var info = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { Title(record.Title), Status($"{record.Detail} · {Formatting.Ago(record.FinishedAt, DateTimeOffset.Now)}") },
        };
        var show = Ui.Button("Göster", "Button.Subtle", () => _model.Reveal(record), "Dosyayı klasörde göster");
        show.FontSize = 11.5;
        show.Padding = new Thickness(10, 2, 10, 2);
        show.MinHeight = 24;
        show.Margin = new Thickness(0, 0, 4, 0);
        Named(show, record.Title);
        var again = Ui.IconButton("", "Tekrar indir", () => _model.DownloadAgain(record));
        again.IsEnabled = _model.ToolsState == ToolsState.Ready;
        Named(again, record.Title);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { show, again } };
        return Row(check, info, actions);
    }

    /// Ekran okuyucu her satırda aynı "İptal"i duymasın: "Başlık: İptal".
    private static Button Named(Button button, string title)
    {
        Ui.AutomationName(button, $"{title}: {button.ToolTip ?? System.Windows.Automation.AutomationProperties.GetName(button)}");
        return button;
    }

    private void UpdateRunning()
    {
        if (_runningBar is null || _runningText is null) return;
        _runningText.Text = _model.ProgressText;
        if (_model.Phase is DownloadPhase.Downloading(var fraction, _, _))
        {
            _runningBar.IsIndeterminate = false;
            _runningBar.Value = fraction;
        }
        else
        {
            // Belirsiz aşama: çubuk dolu ama soluk; WPF'in kayan belirsiz çubuğu bizim şablonda yok.
            _runningBar.Value = 1;
            _runningBar.Opacity = 0.35;
            return;
        }
        _runningBar.Opacity = 1;
    }

    private static Grid Row(UIElement? lead, UIElement info, UIElement actions)
    {
        var grid = new Grid { Height = RowHeight - 1, Background = System.Windows.Media.Brushes.Transparent };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (lead is not null) grid.Children.Add(lead);
        Grid.SetColumn(info, 1);
        grid.Children.Add(info);
        Grid.SetColumn(actions, 2);
        grid.Children.Add(actions);
        return grid;
    }

    private static StackPanel Separated(FrameworkElement row) =>
        new() { Children = { row, new Border().Styled("Divider") } };

    private static TextBlock Title(string text)
    {
        var t = Ui.Text(text, "Text.Base", 12.5);
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        t.ToolTip = text;
        return t;
    }

    private static TextBlock Status(string text)
    {
        var t = Ui.Text(text, "Text.Small", 11);
        t.Margin = new Thickness(0, 2, 0, 0);
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        return t;
    }
}
