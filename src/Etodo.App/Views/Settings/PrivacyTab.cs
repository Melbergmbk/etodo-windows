using System.Windows;
using System.Windows.Controls;
using Etodo.Presentation;
using static Etodo.App.Views.Settings.SettingsParts;

namespace Etodo.App.Views.Settings;

/// Gizlilik: uygulamanın bağlandığı yerler ve verilerin bilgisayarda kalması.
public sealed class PrivacyTab : StackPanel
{
    private static readonly string[] PlaceIcons = ["", "", ""];
    private static readonly string[] DataIcons = ["", "", ""];

    public PrivacyTab()
    {
        Children.Add(Section("Uygulamanın bağlandığı yerler",
            [.. About.PrivacyPlaces.Select((p, i) => Item(PlaceIcons[i % PlaceIcons.Length], p.Title, p.Text))]));
        var data = Section("Verilerin", [.. About.PrivacyData.Select((p, i) => Item(DataIcons[i % DataIcons.Length], p.Title, p.Text))]);
        data.Margin = new Thickness(0, 18, 0, 0);
        Children.Add(data);
    }
}
