using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using GimboUpdater.Core.Settings;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace GimboUpdater.App.Controls;

/// <summary>Farbtafeln: dunkel, hell und „Warm“, eine zweite helle Tafel in Leinen und Braun.</summary>
public enum Look
{
    Dark,
    Light,
    Warm,
}

/// <summary>
/// Farben des Programms; Formen und Abstände sind in jedem Design gleich. <see cref="Apply"/> tauscht sie im laufenden Betrieb aus:
/// die eigenen Namen (Bg2, Text1 …) und, bei hellem Grund, die Schlüssel, die die Vorlagen von WPF-UI lesen. In XAML deshalb immer DynamicResource.
/// </summary>
public static class Design
{
    // Name, hell, warm, dunkel (hell und warm wie Gimbo Backup)
    private static readonly (string Key, string Light, string Warm, string Dark)[] Table =
    [
        ("Bg0", "#E8EBF0", "#F5ECDF", "#07080C"),
        ("Bg1", "#F1F3F7", "#FAF3E9", "#0C0E14"),
        ("Bg2", "#FCFDFE", "#FFFCF6", "#12151E"),
        ("Bg3", "#EDF0F5", "#F7EEE1", "#1A1E2A"),
        ("Stroke", "#D3D9E3", "#E8D9C3", "#1F2433"),
        ("Stroke2", "#BFC7D5", "#D6C2A5", "#2C3346"),
        ("Text1", "#12161F", "#2C2219", "#F2F4F8"),
        ("Text2", "#414A5C", "#5A4A3A", "#AEB5C6"),
        ("Text3", "#5B6478", "#6F5D4A", "#717A92"),
        ("TextOff", "#8F97A6", "#A3978A", "#5A6275"),
        ("Accent", "#77829A", "#A67B4D", "#8E99B0"),
        ("AccentHi", "#2A3142", "#5A3820", "#D5DAE4"),
        ("GoFill", "#1C2232", "#4A3020", "#E4E8F0"),
        ("GoText", "#F5F7FB", "#FFF9F1", "#111520"),
        ("Shine", "#80FFFFFF", "#80FFFFFF", "#FFFFFF"),
        ("SelectFill", "#D9DFEA", "#F0DFC6", "#2A3142"),
        ("HoverFill", "#E3E8F0", "#F1E4D0", "#232A3A"),
        ("HoverStroke", "#98A2B6", "#BFA480", "#46506A"),
        ("StopFill", "#FBE6E8", "#FBE5E0", "#3A1A20"),
        ("StopStroke", "#E3A9AF", "#E5AEA3", "#6B2A33"),
        ("StopText", "#8E1F2B", "#8C2A1E", "#FFD6D9"),
        // Auflagen auf den Grund: hell und warm dunkle Tinte, dunkel Weiß
        ("NavHover", "#0D12161F", "#0D2A231C", "#0DFFFFFF"),
        ("NavSel", "#1412161F", "#142A231C", "#14FFFFFF"),
        ("SegHover", "#0D12161F", "#0D2A231C", "#10FFFFFF"),
        ("MenuHover", "#0F12161F", "#0F2A231C", "#16FFFFFF"),
        ("CaptionHover", "#1412161F", "#142A231C", "#1FFFFFFF"),
        ("ChipFill", "#0D12161F", "#0D2A231C", "#14FFFFFF"),
        ("ChipStroke", "#1F12161F", "#1F2A231C", "#22FFFFFF"),
        ("RingTrack", "#2112161F", "#212A231C", "#26FFFFFF"),
        ("RingTick", "#3812161F", "#382A231C", "#30FFFFFF"),
        ("MeterTrack", "#1C12161F", "#1C2A231C", "#1CFFFFFF"),
        ("Thumb", "#4012161F", "#402A231C", "#33FFFFFF"),
        ("ThumbHover", "#6612161F", "#662A231C", "#55FFFFFF"),
        ("ThumbDrag", "#8012161F", "#802A231C", "#77FFFFFF"),
        ("Dots", "#1212161F", "#122A231C", "#0FFFFFFF"),
        // Zustände: auf hellem Grund dunkler, damit auch Abzeichen auf eigener Tönung 4,5:1 erreichen
        ("BlueBrush", "#255CC2", "#255CC2", "#4F8BEF"),
        ("TealBrush", "#0A6F7C", "#0A6F7C", "#19B3C4"),
        ("OkBrush", "#12723F", "#12723F", "#3DD68C"),
        ("WarnBrush", "#855600", "#855600", "#F5B83D"),
        ("ErrBrush", "#BC2B39", "#BC2B39", "#F0525F"),
        ("News", "#8F5200", "#8F5200", "#F59E0B"),
        ("NewsStroke", "#668F5200", "#668F5200", "#66F59E0B"),
        ("Clear", "#00FFFFFF", "#00FFFFFF", "#00FFFFFF"),
    ];

    // Farbe: Schlüssel von WPF-UI, die sie auf hellem Grund bekommen (Schalter, Auswahl, Felder, aufklappbare Bereiche)
    private const string Map = """
        Bg0: ApplicationBackgroundBrush WindowBackground SolidBackgroundFillColorBaseBrush
        Bg1: CardBackgroundFillColorSecondaryBrush ExpanderContentBackground TextOnAccentFillColorPrimaryBrush CheckBoxCheckGlyphForeground ToggleSwitchKnobFillOn ToggleSwitchKnobFillOnPointerOver ToggleSwitchKnobFillOnPressed
        Bg2: CardBackgroundFillColorDefaultBrush CardBackground CardBackgroundPointerOver CardBackgroundPressed CardBackgroundDisabled ExpanderHeaderBackground ComboBoxDropDownBackground FlyoutBackground ContextMenuBackground
        Bg3: ControlFillColorDefaultBrush ControlFillColorInputActiveBrush TextControlBackground TextControlBackgroundFocused TextControlBackgroundDisabled ComboBoxBackground ComboBoxBackgroundFocused ComboBoxBackgroundDisabled ControlSolidFillColorDefaultBrush
        HoverFill: ControlFillColorSecondaryBrush TextControlBackgroundPointerOver ComboBoxBackgroundPointerOver
        Stroke: CardStrokeColorDefaultBrush CardStrokeColorDefaultSolidBrush CardBorderBrush CardBorderBrushDisabled CardBorderBrushPressed DividerStrokeColorDefaultBrush SeparatorBorderBrush ExpanderHeaderBorderBrush ExpanderHeaderBorderPointerOverBrush ExpanderHeaderDisabledBorderBrush
        Stroke2: ControlStrokeColorDefaultBrush ControlStrokeColorSecondaryBrush ControlElevationBorderBrush TextControlElevationBorderBrush TextControlBorderBrushDisabled ComboBoxBorderBrushDisabled ComboBoxDropDownBorderBrush FlyoutBorderBrush ContextMenuBorderBrush SurfaceStrokeColorFlyoutBrush
        Text1: TextFillColorPrimaryBrush TextControlForeground ComboBoxForeground ComboBoxItemForeground ComboBoxItemForegroundSelected CheckBoxForeground ToggleSwitchContentForeground CardForeground CardForegroundPointerOver ExpanderHeaderForeground ContextMenuForeground WindowForeground
        Text2: TextFillColorSecondaryBrush CardForegroundPressed ComboBoxDropDownGlyphForeground TextControlButtonForeground LabelForeground ToggleSwitchKnobFillOff ToggleSwitchKnobFillOffPointerOver ToggleSwitchKnobFillOffPressed
        Text3: TextFillColorTertiaryBrush TextControlPlaceholderForeground TextPlaceholderColorBrush CheckBoxBorderBrush ControlStrongStrokeColorDefaultBrush ControlStrongFillColorDefaultBrush ToggleSwitchStrokeOff ToggleSwitchStrokeOffPointerOver ToggleSwitchStrokeOffPressed
        TextOff: TextFillColorDisabledBrush TextControlForegroundDisabled ComboBoxForegroundDisabled ToggleSwitchContentForegroundDisabled ToggleSwitchKnobFillOffDisabled ToggleSwitchStrokeOffDisabled CardForegroundDisabled ExpanderHeaderDisabledForeground ControlStrongStrokeColorDisabledBrush
        Accent: ToggleSwitchFillOn ToggleSwitchFillOnPointerOver ToggleSwitchFillOnPressed ToggleSwitchStrokeOn ToggleSwitchStrokeOnPointerOver ToggleSwitchStrokeOnPressed ComboBoxItemPillFillBrush TextControlFocusedBorderBrush ComboBoxBorderBrushFocused
        AccentHi: FocusStrokeColorOuterBrush KeyboardFocusBorderColorBrush
        SelectFill: ComboBoxItemBackgroundSelected
        NavHover: SubtleFillColorSecondaryBrush SubtleFillColorTertiaryBrush ToggleSwitchFillOffPointerOver ToggleSwitchFillOffPressed
        Clear: ControlFillColorTransparentBrush SubtleFillColorTransparentBrush ToggleSwitchFillOff
        """;

    private static ResourceDictionary? _current;

    /// <summary>Pinsel aus <see cref="Brush"/>: feste Objekte, deren Farbe beim Wechsel umgestellt wird.</summary>
    private static readonly Dictionary<(string Key, byte Alpha), SolidColorBrush> Live = [];

    public static Look Current { get; private set; }

    public static bool IsLight => Current != Look.Dark;

    /// <summary>Design zur Einstellung; „Automatisch“ folgt Windows zwischen Hell und Dunkel.</summary>
    public static Look For(ThemeChoice choice) => choice switch
    {
        ThemeChoice.Light => Look.Light,
        ThemeChoice.Warm => Look.Warm,
        ThemeChoice.Dark => Look.Dark,
        _ => WindowsIsLight() ? Look.Light : Look.Dark,
    };

    public static Color Color(string key)
    {
        foreach (var c in Table)
            if (c.Key == key) return Hex(Current switch { Look.Light => c.Light, Look.Warm => c.Warm, _ => c.Dark });
        throw new ArgumentException(key);
    }

    /// <summary>Für Bindungen und Code: derselbe Pinsel bleibt gültig, wenn das Design wechselt. Alpha macht daraus den blassen Grund.</summary>
    public static SolidColorBrush Brush(string key, byte alpha = 255)
    {
        if (!Live.TryGetValue((key, alpha), out var b)) Live[(key, alpha)] = b = new SolidColorBrush(Fade(Color(key), alpha));
        return b;
    }

    public static void Apply(Look look)
    {
        Current = look;
        if (Application.Current is not { } app) return; // in Tests
        var merged = app.Resources.MergedDictionaries;
        var theme = IsLight ? ApplicationTheme.Light : ApplicationTheme.Dark;
        if (merged.OfType<ThemesDictionary>().FirstOrDefault() is { } themes) themes.Theme = theme;
        // Schalter und Auswahl folgen sonst der Windows-Akzentfarbe
        var accent = Color("Accent");
        if (IsLight) ApplicationAccentColorManager.Apply(accent, accent, accent, accent);
        else ApplicationAccentColorManager.Apply(accent, theme);

        var next = Build();
        if (_current is not null) merged.Remove(_current);
        merged.Add(_current = next);
        foreach (var ((key, alpha), brush) in Live) brush.Color = Fade(Color(key), alpha);
    }

    private static ResourceDictionary Build()
    {
        var d = new ResourceDictionary();
        foreach (var c in Table) d[c.Key] = Frozen(new SolidColorBrush(Color(c.Key)));
        if (IsLight)
            foreach (var line in Map.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var at = line.IndexOf(':');
                foreach (var key in line[(at + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)) d[key] = d[line[..at]];
            }

        // Akzent bewusst neutral (Grau- oder Brauntöne statt bunter Verlauf)
        Color from = Color("Accent"), to = Color("AccentHi");
        d["AccentGrad"] = Frozen(new LinearGradientBrush(from, to, new Point(0, 0), new Point(1, 0)));
        d["RingGrad"] = Frozen(new LinearGradientBrush(from, to, new Point(0, 1), new Point(1, 0)));

        // Schein oben rechts, unten links und hinter dem Ring
        (d["Glow1"], d["Glow2"], d["RingGlow"]) = Current switch
        {
            Look.Light => (Glow(0.10, ("#4F8BEF", 0), ("#004F8BEF", 1)), Glow(0.10, ("#19B3C4", 0), ("#0019B3C4", 1)), Glow(1, ("#2E4F8BEF", 0), ("#004F8BEF", 1))),
            Look.Warm => (Glow(0.22, ("#F3A552", 0), ("#00F3A552", 1)), Glow(0.12, ("#E88C7A", 0), ("#00E88C7A", 1)), Glow(1, ("#48F3A552", 0), ("#00F3A552", 1))),
            _ => (Glow(0.22, ("#7C4DDB", 0), ("#204F8BEF", 0.55), ("#004F8BEF", 1)), Glow(0.12, ("#19B3C4", 0), ("#0019B3C4", 1)), Glow(1, ("#604F8BEF", 0), ("#004F8BEF", 1))),
        };
        d["DotGrid"] = Frozen(new DrawingBrush(new GeometryDrawing((Brush)d["Dots"], null, new RectangleGeometry(new Rect(0, 0, 1.2, 1.2))))
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 24, 24), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None,
        });

        // Schatten: auf hellem Grund viel schwächer, im warmen Design braun
        var ink = Current == Look.Warm ? Hex("#4A3020") : Colors.Black;
        DropShadowEffect Shadow(double blur, double depth, double opacity) =>
            Frozen(new DropShadowEffect { BlurRadius = blur, ShadowDepth = depth, Opacity = IsLight ? opacity * 0.45 : opacity, Color = ink });
        d["NoticeShadow"] = Shadow(24, 0, 0.5);
        d["PaneShadow"] = Shadow(22, 4, 0.6);
        d["MenuShadow"] = Shadow(18, 3, 0.55);
        d["TipShadow"] = Shadow(14, 2, 0.5);
        return d;
    }

    private static RadialGradientBrush Glow(double opacity, params (string Color, double At)[] stops) =>
        Frozen(new RadialGradientBrush(new GradientStopCollection(stops.Select(s => new GradientStop(Hex(s.Color), s.At)))) { Opacity = opacity });

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }

    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color Fade(Color c, byte alpha) => alpha == 255 ? c : System.Windows.Media.Color.FromArgb(alpha, c.R, c.G, c.B);

    private static bool WindowsIsLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
