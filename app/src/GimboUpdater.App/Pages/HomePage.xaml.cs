using System.Windows;
using System.Windows.Controls;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.Pages;

/// <summary>Übersicht: Zustand, Updates, Bestand und Verlauf.</summary>
public partial class HomePage : UserControl
{
    /// <summary>Darunter wird der Ring kleiner und „Zuletzt“ rutscht unter die beiden Zahlen.</summary>
    private const double Narrow = 900;

    public HomePage()
    {
        InitializeComponent();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag);
        SizeChanged += (_, e) => Arrange(e.NewSize.Width < Narrow);
    }

    private void Arrange(bool narrow)
    {
        Ring.LayoutTransform = narrow ? new System.Windows.Media.ScaleTransform(0.8, 0.8) : null;
        Ring.Margin = new Thickness(0, 0, narrow ? 28 : 44, 0);
        Head.FontSize = narrow ? 30 : 38;
        RecentGap.Width = new GridLength(narrow ? 0 : 16);
        RecentCol.Width = narrow ? new GridLength(0) : new GridLength(1.5, GridUnitType.Star);
        Grid.SetColumn(RecentCard, narrow ? 0 : 4);
        Grid.SetColumnSpan(RecentCard, narrow ? 3 : 1);
        Grid.SetRow(RecentCard, narrow ? 1 : 0);
        RecentCard.Margin = new Thickness(0, narrow ? 16 : 0, 0, 0);
    }
}
