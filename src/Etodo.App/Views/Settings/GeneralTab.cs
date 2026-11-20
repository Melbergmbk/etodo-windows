using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Core;
using Etodo.Presentation;
using static Etodo.App.Views.Settings.SettingsParts;

namespace Etodo.App.Views.Settings;

/// Genel: giriş gereken bağlantılar için tarayıcı (Chromium seçiliyse Windows notu) ve varsayılan kayıt yeri.
public sealed class GeneralTab : StackPanel
{
    private readonly SettingsViewModel _model;
    private readonly string _group = "Tarayici" + Guid.NewGuid().ToString("N");

    public GeneralTab(SettingsViewModel model)
    {
        _model = model;
        Ui.Listen(this, model, OnChanged);
        Build();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.Browser) or nameof(SettingsViewModel.DestinationName)) Build();
    }

    private void Build()
    {
        Children.Clear();
        var chips = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var browser in _model.Browsers)
        {
            var chip = new RadioButton
            {
                Content = browser.DisplayName(), GroupName = _group, IsChecked = browser == _model.Browser, Margin = new Thickness(6, 0, 0, 0),
                FontWeight = FontWeights.Medium,
            }.Styled("Chip");
            Ui.AutomationName(chip, browser.DisplayName());
            var b = browser;
            chip.Checked += (_, _) => { if (_model.Browser != b) _model.Browser = b; };
            chips.Children.Add(chip);
        }
        var rows = new List<UIElement> { Labeled("Tarayıcı", chips) };
        if (_model.BrowserNote is { } note)
            rows.Add(Item("", "Instagram için Firefox önerilir", note, "Brush.Warning"));
        var section = Section("Giriş gereken bağlantılar", [.. rows]);
        section.Children.Add(Paragraph(About.CookieInfo, new Thickness(2, 6, 0, 0)));
        Children.Add(section);

        var folder = Ui.Icon("", 13, "Brush.SubText");
        folder.Margin = new Thickness(0, 0, 7, 0);
        var change = Ui.Button("Değiştir…", "Button.Subtle", _model.ChooseOtherFolder, "Kayıt yerini değiştir");
        change.Margin = new Thickness(10, 0, 0, 0);
        var place = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { folder, Ui.Text($"{_model.DestinationName} › {AppIdentity.FolderName}", "Text.Base", 12.5), change },
        };
        var save = Section("Kayıt", Labeled("Varsayılan kayıt yeri", place));
        save.Margin = new Thickness(0, 18, 0, 0);
        Children.Add(save);
    }
}
