using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.Pages;

/// <summary>Alle Apps mit Filter: links Windows, rechts die Downloads für andere Geräte.</summary>
public partial class AppsPage : UserControl
{
    /// <summary>Ab dieser Breite der Seite stehen beide Spalten nebeneinander.</summary>
    private const double TwoColumns = 1040;

    public AppsPage()
    {
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag);
        SizeChanged += (_, _) => Arrange();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel old) old.PropertyChanged -= OnVm;
            if (e.NewValue is MainViewModel vm) vm.PropertyChanged += OnVm;
            Arrange();
        };
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.ShowOtherCard) or nameof(MainViewModel.Filter)) Arrange();
    }

    /// <summary>„Alle“ und breit: zwei Spalten. Sonst eine, bis PageNarrow, damit die Knöpfe nahe am Namen bleiben.</summary>
    private void Arrange()
    {
        var wide = DataContext is MainViewModel { ShowOtherCard: true, Filter: "All" } && ActualWidth >= TwoColumns;
        Body.MaxWidth = (double)FindResource(wide ? "PageMedium" : "PageNarrow");
        GapCol.Width = new GridLength(wide ? 16 : 0);
        RightCol.Width = wide ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(Right, wide ? 2 : 0);
        Grid.SetRow(Right, wide ? 0 : 1);
    }
}
