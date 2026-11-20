using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Etodo.Core;
using Etodo.Presentation;

namespace Etodo.App.Views;

/// YouTube · Instagram · Diğer siteler. Seçim görünüm modelinden gelir; link yapıştırılınca da kendiliğinden değişir.
public partial class SiteTabs : UserControl
{
    private readonly MainViewModel _model;

    public SiteTabs(MainViewModel model)
    {
        _model = model;
        InitializeComponent();
        Ui.Listen(this, model, OnChanged);
        Loaded += (_, _) => Update();
        Update();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Site) or nameof(MainViewModel.IsBusy)) Update();
    }

    private void Update()
    {
        YouTube.IsChecked = _model.Site == Site.YouTube;
        Instagram.IsChecked = _model.Site == Site.Instagram;
        Other.IsChecked = _model.Site == Site.Other;
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        var site = sender == YouTube ? Site.YouTube : sender == Instagram ? Site.Instagram : Site.Other;
        _model.SelectSite(site);
        Update();
    }
}
