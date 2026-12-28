using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace GimboUpdater.App;

/// <summary>true, Zahl über 0, nicht leerer Text oder irgendein Objekt = sichtbar.</summary>
public sealed class BoolVis : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Shown(value) ^ Invert ? Visibility.Visible : Visibility.Collapsed;

    private static bool Shown(object? value) => value switch
    {
        null => false,
        bool b => b,
        int i => i > 0,
        string s => s.Length > 0,
        System.Collections.ICollection c => c.Count > 0,
        _ => true,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>RadioButton an einer Aufzählung: IsChecked = (Wert == Parameter), beim Anklicken zurück der Parameter.</summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string s ? (targetType.IsEnum ? Enum.Parse(targetType, s) : s) : Binding.DoNothing;
}

/// <summary>Farbe zu einem Zustand: New blau (Update), Info türkis (Arbeit), Ok grün, Warn gelb, Error rot. Alpha macht daraus den blassen Grund.</summary>
public sealed class KindBrush : IValueConverter
{
    public byte Alpha { get; set; } = 255;

    public static string Key(string? kind) => kind switch
    {
        "New" => "BlueBrush",
        "Info" => "TealBrush",
        "Ok" => "OkBrush",
        "Warn" => "WarnBrush",
        "Error" => "ErrBrush",
        _ => "Text3",
    };

    public static SolidColorBrush Of(string? kind, byte alpha = 255)
    {
        var brush = (SolidColorBrush)Application.Current.FindResource(Key(kind));
        if (alpha == 255) return brush;
        var soft = new SolidColorBrush(Color.FromArgb(alpha, brush.Color.R, brush.Color.G, brush.Color.B));
        soft.Freeze();
        return soft;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Of(value as string, Alpha);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Halbe Höhe als Eckenrundung: halbrunde Enden bei jeder Knopfhöhe; ein größerer fester Wert macht sie oval.</summary>
public sealed class PillRadius : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => new CornerRadius(value is double h ? h / 2 : 0);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
