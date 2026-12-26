using System.Windows;
using System.Windows.Media;
namespace JitPulse;

public sealed class TraceView : FrameworkElement
{
    public TraceView()
    {
        Loaded += (_, _) => CompositionTargetTick(true);
        Unloaded += (_, _) => CompositionTargetTick(false);
        DataContextChanged += (_, _) => CompositionTargetTick(IsLoaded);
    }
    Metric? source;
    void CompositionTargetTick(bool active)
    {
        if (source != null) source.PropertyChanged -= Changed;
        source = active ? DataContext as Metric : null;
        if (source != null) source.PropertyChanged += Changed;
        InvalidateVisual();
    }
    void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => InvalidateVisual();
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth - 6, h = ActualHeight - 8;
        if (w <= 0 || h <= 0) return;
        var ink = (SolidColorBrush)FindResource("Ink");
        var line = new Pen((Brush)FindResource("Line"), 1);
        for (int i = 0; i <= 4; i++) dc.DrawLine(line, new(3, 4 + h * i / 4), new(3 + w, 4 + h * i / 4));
        if (source == null || source.Points.Count == 0) return;
        var pen = new Pen(ink, 1.8) { LineJoin = PenLineJoin.Round };
        var color = ink.Color;
        var fill = new LinearGradientBrush(Color.FromArgb(58, color.R, color.G, color.B), Color.FromArgb(4, color.R, color.G, color.B), 90);
        var end = source.Points.Last().Tick;
        Point? prev = null;
        foreach (var (tick, v) in source.Points)
        {
            if (v == null) { prev = null; continue; }
            var p = new Point(3 + w * (1 - (end - tick) / 60000d), 4 + h * (1 - Math.Clamp(v.Value, 0, 100) / 100));
            if (prev is Point a)
            {
                var geom = new StreamGeometry();
                using (var ctx = geom.Open())
                {
                    ctx.BeginFigure(a, true, true); ctx.LineTo(p, false, false); ctx.LineTo(new(p.X, 4 + h), false, false); ctx.LineTo(new(a.X, 4 + h), false, false);
                }
                dc.DrawGeometry(fill, null, geom);
                dc.DrawLine(pen, a, p);
            }
            prev = p;
        }
        if (prev is Point last) dc.DrawEllipse(ink, null, last, 3, 3);
    }
}
