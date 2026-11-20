using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Etodo.Core;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// "Kayıt  📁 İndirilenler › Etodo   Değiştir": son 3 klasör ve "Başka bir klasör seç…" menüsü.
public sealed class DestinationPicker : ContentControl
{
    private readonly MainViewModel _model;
    private readonly TextBlock _path = Ui.Text("", "Text.Base", 12);
    private readonly Button _change;

    public DestinationPicker(MainViewModel model)
    {
        _model = model;
        Focusable = false;
        var folder = Ui.Icon("", 13, "Brush.SubText");
        folder.Margin = new Thickness(0, 0, 7, 0);
        _path.TextTrimming = TextTrimming.CharacterEllipsis;
        _change = Ui.Button("Değiştir", "Button.Link", OpenMenu, "Kayıt yerini değiştir");
        _change.Margin = new Thickness(12, 0, 0, 0);
        _change.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel { LastChildFill = true };
        line.Children.Add(folder);
        DockPanel.SetDock(folder, Dock.Left);
        line.Children.Add(_change);
        DockPanel.SetDock(_change, Dock.Right);
        line.Children.Add(_path);
        Content = Ui.OptionRow("Kayıt", line);
        Ui.Listen(this, model, OnChanged);
        Update();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Destination) or nameof(MainViewModel.DestinationDisplay)) Update();
    }

    private void Update()
    {
        _path.Text = _model.DestinationDisplay;
        ToolTip = Path.Combine(_model.Destination, AppIdentity.FolderName);
    }

    private void OpenMenu()
    {
        var menu = new ContextMenu { PlacementTarget = _change, Placement = PlacementMode.Bottom };
        foreach (var folder in _model.RecentFolders)
        {
            var item = new MenuItem
            {
                Header = _model.FolderName(folder),
                IsChecked = string.Equals(Path.TrimEndingDirectorySeparator(folder), Path.TrimEndingDirectorySeparator(_model.Destination),
                    StringComparison.OrdinalIgnoreCase),
                ToolTip = folder,
            };
            item.Click += (_, _) => _model.ChooseFolder(folder);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var other = new MenuItem { Header = "Başka bir klasör seç…" };
        other.Click += (_, _) => _model.ChooseOtherFolder();
        menu.Items.Add(other);
        menu.IsOpen = true;
    }
}
