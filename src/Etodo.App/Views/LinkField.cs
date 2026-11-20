using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// Link alanı: zincir simgesi, metin kutusu, temizle ve Yapıştır. Odaktayken kenarı vurgu renginde.
public sealed class LinkField : Border
{
    private readonly MainViewModel _model;
    private readonly TextBox _box;
    private readonly TextBlock _placeholder;
    private readonly Button _clear;

    public LinkField(MainViewModel model)
    {
        _model = model;
        this.Styled("CardStrong");
        CornerRadius = new CornerRadius(7);
        Height = 38;
        Padding = new Thickness(12, 0, 5, 0);
        Cursor = Cursors.IBeam;

        _box = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 13,
            Padding = new Thickness(0),
            DataContext = model,
        };
        _box.Brush(Control.ForegroundProperty, "Brush.Text").Brush(TextBoxBase.CaretBrushProperty, "Brush.Text")
            .Brush(TextBoxBase.SelectionBrushProperty, "Brush.Accent");
        _box.SetBinding(TextBox.TextProperty, new Binding(nameof(MainViewModel.Link)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        Ui.AutomationName(_box, "Link");
        _placeholder = Ui.Text("Linki buraya yapıştır…", "Text.Sub", 13);
        _placeholder.Brush(TextBlock.ForegroundProperty, "Brush.Tertiary");
        _placeholder.IsHitTestVisible = false;
        _placeholder.Margin = new Thickness(2, 0, 0, 0);

        _clear = Ui.IconButton("", "Linki temizle", () => { _model.Link = ""; Focus(); }, 9, 22);
        _clear.Cursor = Cursors.Hand;
        var paste = Ui.Button("Yapıştır", "Button.Subtle", () => { _model.PasteFromClipboard(); Focus(); }, "Panodan yapıştır");
        paste.Cursor = Cursors.Hand;
        paste.Padding = new Thickness(10, 3, 10, 3);
        paste.MinHeight = 26;
        paste.FontSize = 12;
        paste.Margin = new Thickness(6, 0, 0, 0);

        var grid = new Grid();
        foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var chain = Ui.Icon("", 13, "Brush.SubText");
        chain.Margin = new Thickness(0, 0, 9, 0);
        grid.Children.Add(chain);
        var input = new Grid { Children = { _placeholder, _box } };
        Grid.SetColumn(input, 1);
        grid.Children.Add(input);
        Grid.SetColumn(_clear, 2);
        grid.Children.Add(_clear);
        Grid.SetColumn(paste, 3);
        grid.Children.Add(paste);
        Child = grid;

        MouseLeftButtonDown += (_, _) => Focus();
        _box.GotKeyboardFocus += (_, _) => UpdateFocus();
        _box.LostKeyboardFocus += (_, _) => UpdateFocus();
        Ui.Listen(this, model, OnChanged);
        Loaded += (_, _) => UpdateText();
        UpdateText();
    }

    public new void Focus()
    {
        _box.Focus();
        _box.CaretIndex = _box.Text.Length;
    }

    public bool HasFocus => _box.IsKeyboardFocusWithin;

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Link)) UpdateText();
    }

    private void UpdateText()
    {
        var empty = _model.Link.Length == 0;
        _placeholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        _clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateFocus()
    {
        if (_box.IsKeyboardFocusWithin)
        {
            this.Brush(BorderBrushProperty, "Brush.Accent");
            BorderThickness = new Thickness(1.5);
        }
        else
        {
            this.Brush(BorderBrushProperty, "Brush.GlassStroke");
            BorderThickness = new Thickness(1);
        }
    }
}
