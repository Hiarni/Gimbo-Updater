using System.Windows.Media;
using GimboUpdater.App.Controls;
using Xunit;

namespace GimboUpdater.Core.Tests;

/// <summary>Schrift im hellen und warmen Design erreicht überall mindestens 4,5:1 (WCAG AA).</summary>
public class DesignTests
{
    [Theory]
    [InlineData(Look.Light)]
    [InlineData(Look.Warm)]
    public void TextIsReadable(Look look)
    {
        Design.Apply(look);
        try
        {
            foreach (var ground in new[] { "Bg0", "Bg1", "Bg2", "Bg3" })
                foreach (var text in new[] { "Text1", "Text2", "Text3" })
                    Check(text, Design.Color(text), Design.Color(ground));
            Check("GoText", Design.Color("GoText"), Design.Color("GoFill"));
            Check("StopText", Design.Color("StopText"), Design.Color("StopFill"));
            Check("Auswahl", Design.Color("Text1"), Design.Color("SelectFill"));
            Check("News", Design.Color("News"), Design.Color("Bg1"));
            // Abzeichen: Schrift auf der eigenen Tönung (KindSoft) über der Karte
            foreach (var kind in new[] { "BlueBrush", "TealBrush", "OkBrush", "WarnBrush", "ErrBrush" })
                Check(kind, Design.Color(kind), Over(Design.Color(kind), 40 / 255d, Design.Color("Bg2")));
        }
        finally
        {
            Design.Apply(Look.Dark);
        }

        void Check(string name, Color text, Color ground)
        {
            double a = Luminance(text), b = Luminance(ground), ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            Assert.True(ratio >= 4.5, $"{look}: {name} auf {ground} nur {ratio:0.00}:1");
        }
    }

    private static Color Over(Color top, double a, Color ground)
    {
        byte Mix(byte t, byte g) => (byte)Math.Round(t * a + g * (1 - a));
        return Color.FromRgb(Mix(top.R, ground.R), Mix(top.G, ground.G), Mix(top.B, ground.B));
    }

    private static double Luminance(Color c)
    {
        static double Lin(byte v) => v / 255d is var s && s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }
}
