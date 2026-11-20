using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Etodo.Core.Tools;
using Etodo.Presentation;
using static Etodo.App.Views.Settings.SettingsParts;

namespace Etodo.App.Views.Settings;

/// Araçlar: özet şeridi + Şimdi güncelle, araç listesi (⋯ → Önceki sürüme dön), Son işlemler + Kopyala, araç klasörü.
public sealed class ToolsTab : StackPanel
{
    private readonly SettingsViewModel _model;
    private readonly ContentControl _summary = new() { Focusable = false };
    private readonly StackPanel _rows = new();
    private readonly ContentControl _confirm = new() { Focusable = false };
    private readonly ErrorBanner _error = new() { Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };
    private readonly StackPanel _log = new();
    private readonly Button _copy;
    private ToolKind? _asking;

    public ToolsTab(SettingsViewModel model)
    {
        _model = model;
        Children.Add(_summary);
        var list = new Border { Margin = new Thickness(0, 12, 0, 0), Child = _rows }.Styled("Card");
        Children.Add(list);
        Children.Add(_confirm);
        Children.Add(_error);

        _copy = Ui.Button("Kopyala", "Button.Link", () => { _model.CopyActivity(); _copy!.Content = "Kopyalandı"; }, "Son işlemleri kopyala");
        _copy.FontSize = 11.5;
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        head.Children.Add(_copy);
        DockPanel.SetDock(_copy, Dock.Right);
        head.Children.Add(Ui.Text("Son işlemler", "Text.Strong", 12));
        var scroll = new ScrollViewer { Height = 92, Content = _log, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        Children.Add(new Border
        {
            Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(9),
            Child = new StackPanel { Children = { head, scroll } },
        }.Brush(Border.BackgroundProperty, "Brush.Hover"));

        var note = Ui.Text("Araçlar 2 günde bir kendiliğinden denetlenir ve güncellenir.", "Text.Small");
        var folder = Ui.Button("Araç klasörünü Dosya Gezgini'nde göster", "Button.Subtle", _model.RevealToolsFolder);
        var foot = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        foot.Children.Add(folder);
        DockPanel.SetDock(folder, Dock.Right);
        foot.Children.Add(note);
        Children.Add(foot);

        Ui.Listen(this, model, OnChanged);
        Update();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.Tools) or nameof(SettingsViewModel.Summary) or nameof(SettingsViewModel.IsBusy)
            or nameof(SettingsViewModel.ActivityLines) or nameof(SettingsViewModel.ToolsError)) Update();
    }

    private void Update()
    {
        _summary.Content = Summary(_model.Summary);
        _rows.Children.Clear();
        var tools = _model.Tools;
        for (var i = 0; i < tools.Count; i++)
        {
            if (i > 0) _rows.Children.Add(new Border { Margin = new Thickness(14, 0, 0, 0) }.Styled("Divider"));
            _rows.Children.Add(Row(tools[i]));
        }
        _confirm.Content = _asking is { } kind ? Confirm(kind) : null;

        if (_model.ToolsError is { } error)
        {
            // Ana pencere modeli yalnız sorun bildirimi için gerekir; Araçlar hatası araç çıktısı taşımaz.
            _error.Show(_model.Main, error, _model.DismissToolsError);
            _error.Visibility = Visibility.Visible;
        }
        else _error.Visibility = Visibility.Collapsed;

        _log.Children.Clear();
        var lines = _model.ActivityLines;
        if (lines.Count == 0)
        {
            var empty = Ui.Text("Henüz kayıt yok.", "Text.Small");
            empty.Brush(TextBlock.ForegroundProperty, "Brush.Tertiary");
            _log.Children.Add(empty);
        }
        foreach (var line in lines)
        {
            var t = Ui.Text(line, "Text.Small", 11);
            t.FontFamily = (System.Windows.Media.FontFamily)FindResource("Font.Mono");
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.ToolTip = line;
            t.Margin = new Thickness(0, 1, 0, 1);
            _log.Children.Add(t);
        }
        _copy.IsEnabled = lines.Count > 0;
    }

    private FrameworkElement Summary(ToolSummary s)
    {
        var (glyph, brush, back) = s.Tone switch
        {
            SummaryTone.Good => ("", "Brush.Success", "Brush.Hover"),
            SummaryTone.Warning => ("", "Brush.Warning", "Brush.WarningSoft"),
            _ => ("", "Brush.AccentText", "Brush.AccentSoft"),
        };
        var icon = Ui.Icon(glyph, 16, brush);
        icon.Margin = new Thickness(0, 0, 10, 0);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Ui.Text(s.Title, "Text.Strong", 13) } };
        if (s.Detail is { } detail) text.Children.Add(Paragraph(detail, new Thickness(0, 1, 0, 0)));
        var update = Ui.Button("Şimdi güncelle", "Button.Accent", () => _ = _model.UpdateNowAsync());
        update.Padding = new Thickness(14, 5, 14, 5);
        update.MinHeight = 30;
        update.FontSize = 12.5;
        update.IsEnabled = !_model.IsBusy;
        update.Margin = new Thickness(12, 0, 0, 0);
        var dock = new DockPanel { Children = { icon, update, text } };
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(update, Dock.Right);
        return new Border
        {
            CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 10, 12, 10), BorderThickness = new Thickness(1), Child = dock,
        }.Brush(Border.BackgroundProperty, back).Brush(Border.BorderBrushProperty, "Brush.GlassStroke");
    }

    private FrameworkElement Row(ToolRow row)
    {
        var name = Ui.Text(row.Title, "Text.Strong", 13);
        var purpose = Ui.Text(row.Purpose, "Text.Sub");
        purpose.Margin = new Thickness(8, 0, 0, 0);
        purpose.TextWrapping = TextWrapping.NoWrap;
        purpose.TextTrimming = TextTrimming.CharacterEllipsis;
        var version = Ui.Text(row.Version, "Text.Base", 12.5);
        version.Margin = new Thickness(12, 0, 0, 0);
        var line1 = new DockPanel();
        line1.Children.Add(version);
        DockPanel.SetDock(version, Dock.Right);
        line1.Children.Add(name);
        DockPanel.SetDock(name, Dock.Left);
        line1.Children.Add(purpose);

        var line2 = new WrapPanel { Margin = new Thickness(0, 4, 0, 0), Children = { Ui.Text(row.SourceText, "Text.Small") } };
        foreach (var check in row.Checks)
        {
            var mark = Ui.Icon(check.Ok ? "" : "", 10, check.Ok ? "Brush.Success" : "Brush.Warning");
            mark.Margin = new Thickness(0, 0, 4, 0);
            var label = Ui.Text(check.Text, "Text.Small");
            label.Brush(TextBlock.ForegroundProperty, check.Ok ? "Brush.Success" : "Brush.Warning");
            line2.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), Children = { mark, label } });
        }

        var more = Ui.IconButton("", $"{row.Title} için seçenekler", () => { }, 13, 28);
        more.Click += (_, _) => OpenMenu(more, row);
        more.Margin = new Thickness(8, 0, 0, 0);
        more.VerticalAlignment = VerticalAlignment.Center;
        var grid = new DockPanel { Margin = new Thickness(14, 9, 8, 9) };
        grid.Children.Add(more);
        DockPanel.SetDock(more, Dock.Right);
        grid.Children.Add(new StackPanel { Children = { line1, line2 } });
        return grid;
    }

    private void OpenMenu(Button anchor, ToolRow row)
    {
        var item = new MenuItem
        {
            Header = "Önceki sürüme dön", IsEnabled = row.HasPrevious && !_model.IsBusy,
            ToolTip = row.HasPrevious ? null : "Saklanmış önceki sürüm yok; araç güncellendiğinde eski sürümü saklanır.",
        };
        ToolTipService.SetShowOnDisabled(item, true);
        item.Click += (_, _) => { _asking = row.Kind; Update(); };
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom, Items = { item } };
        menu.IsOpen = true;
    }

    /// Mac'teki onay sorusunun karşılığı; pencerenin içinde, liste altında.
    private Border Confirm(ToolKind kind)
    {
        var message = Paragraph(SettingsViewModel.RollbackMessage(kind), new Thickness(0, 6, 0, 0));
        message.FontSize = 12;
        var cancel = Ui.Button("Vazgeç", "Button.Subtle", () => { _asking = null; Update(); });
        cancel.Margin = new Thickness(0, 0, 8, 0);
        var go = Ui.Button("Önceki sürüme dön", "Button.Accent", () => { _asking = null; Update(); _ = _model.RollbackAsync(kind); });
        go.Padding = new Thickness(14, 5, 14, 5);
        go.MinHeight = 28;
        go.FontSize = 12.5;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0), Children = { cancel, go } };
        var card = new Border
        {
            Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(14, 12, 14, 12), BorderThickness = new Thickness(1),
            Child = new StackPanel { Children = { Ui.Text(SettingsViewModel.RollbackQuestion(kind), "Text.Strong", 13), message, buttons } },
        }.Styled("CardStrong");
        return card.Brush(Border.BorderBrushProperty, "Brush.Accent");
    }
}
