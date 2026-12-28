using System.Windows;
using System.Windows.Media;

namespace GimboUpdater.App.Controls;

internal static class Paint
{

    public static Pen Pen(Brush b, double w)
    {
        var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        p.Freeze();
        return p;
    }

    public static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    public static Color ColorOf(Brush? b) => b is SolidColorBrush s ? s.Color : Color.FromRgb(0x4F, 0x8B, 0xEF);
}

public sealed class ScoreRing : FrameworkElement
{
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(nameof(Fraction), typeof(double), typeof(ScoreRing),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(nameof(Thickness), typeof(double), typeof(ScoreRing),
        new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(ScoreRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Anteil des Rings, 0 … 1.</summary>
    public double Fraction
    {
        get => (double)GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(nameof(Track), typeof(Brush), typeof(ScoreRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TickProperty = DependencyProperty.Register(nameof(Tick), typeof(Brush), typeof(ScoreRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public ScoreRing()
    {
        // als Verweis: zeichnet beim Wechsel des Designs von selbst neu
        SetResourceReference(BrushProperty, "RingGrad");
        SetResourceReference(TrackProperty, "RingTrack");
        SetResourceReference(TickProperty, "RingTick");
    }

    public Brush? Track
    {
        get => (Brush?)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    public Brush? Tick
    {
        get => (Brush?)GetValue(TickProperty);
        set => SetValue(TickProperty, value);
    }

    /// <summary>Farbe des Rings.</summary>
    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    private const double Start = 135, Sweep = 270;

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0 || Brush is not { } brush || Track is not { } trackBrush || Tick is not { } tickBrush) return;
        double t = Thickness;
        double r = (size - t) / 2 - 6;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        var track = Paint.Pen(trackBrush, t);
        dc.DrawGeometry(null, track, Arc(c, r, Start, Sweep));
        var tick = Paint.Pen(tickBrush, 1.2);
        for (int i = 0; i <= 10 && r - t / 2 - 14 > 2; i++) // kleine Ringe: kein Platz, sonst kreuzen sich die Striche in der Mitte
        {
            double a = (Start + Sweep * i / 10) * Math.PI / 180;
            var p1 = new Point(c.X + Math.Cos(a) * (r - t / 2 - 6), c.Y + Math.Sin(a) * (r - t / 2 - 6));
            var p2 = new Point(c.X + Math.Cos(a) * (r - t / 2 - (i % 5 == 0 ? 14 : 10)), c.Y + Math.Sin(a) * (r - t / 2 - (i % 5 == 0 ? 14 : 10)));
            dc.DrawLine(tick, p1, p2);
        }
        double f = Math.Clamp(Fraction, 0, 1);
        if (f <= 0.001) return;
        var arc = Arc(c, r, Start, Sweep * f);
        var glowBrush = brush.CloneCurrentValue();
        glowBrush.Opacity = 0.1;
        dc.DrawGeometry(null, Paint.Pen(glowBrush, t * 2.2), arc);
        dc.DrawGeometry(null, Paint.Pen(brush, t), arc);
        double ea = (Start + Sweep * f) * Math.PI / 180;
        var end = new Point(c.X + Math.Cos(ea) * r, c.Y + Math.Sin(ea) * r);
        dc.DrawEllipse(Brushes.White, null, end, t * 0.28, t * 0.28);
    }

    private static Geometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        sweepDeg = Math.Min(sweepDeg, 359.99);
        double a0 = startDeg * Math.PI / 180, a1 = (startDeg + sweepDeg) * Math.PI / 180;
        var p0 = new Point(c.X + Math.Cos(a0) * r, c.Y + Math.Sin(a0) * r);
        var p1 = new Point(c.X + Math.Cos(a1) * r, c.Y + Math.Sin(a1) * r);
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(p0, false, false);
            ctx.ArcTo(p1, new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise, true, true);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>Waagrechter Balken; über 1 wird der Rest heller gezeichnet.</summary>
public sealed class Meter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(Meter),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Meter),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(nameof(Track), typeof(Brush), typeof(Meter),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Meter() => SetResourceReference(TrackProperty, "MeterTrack");

    public Brush? Track
    {
        get => (Brush?)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <summary>0 … 1 (Anteil an der Breite).</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        double r = h / 2;
        dc.DrawRoundedRectangle(Track, null, new Rect(0, 0, w, h), r, r);
        double v = Math.Clamp(Value, 0, 1);
        if (v > 0)
        {
            // ein Verlauf (z. B. AccentGrad) bleibt einer; eine Vollfarbe läuft von halbdurchsichtig nach voll
            Brush g = Fill is GradientBrush grad ? grad : new LinearGradientBrush(Paint.WithAlpha(Paint.ColorOf(Fill), 0x99), Paint.ColorOf(Fill), 0);
            dc.DrawRoundedRectangle(g, null, new Rect(0, 0, Math.Max(h, w * v), h), r, r);
        }
    }
}
