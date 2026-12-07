using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Shapes;
using Respiro.Core;

namespace Respiro.UI;

public enum LaneState { Normal, Next, Due, Off, Snoozed, Quiet }

/// <summary>
/// One lane, drawn as a light thread with a ruler: a continuous bar that brightens from the last
/// break to the next, ending in a head of light whose glow grows as the break approaches, with a
/// tick every 5 minutes underneath. The signature of Respiro (Boreal).
/// </summary>
public sealed class LaneTrack : FrameworkElement
{
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(LaneTrack), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(LaneState), typeof(LaneTrack), new FrameworkPropertyMetadata(LaneState.Normal, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CompactProperty = DependencyProperty.Register(
        nameof(Compact), typeof(bool), typeof(LaneTrack), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty IntervalMinutesProperty = DependencyProperty.Register(
        nameof(IntervalMinutes), typeof(int), typeof(LaneTrack), new FrameworkPropertyMetadata(20, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public LaneState State { get => (LaneState)GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }
    /// <summary>Length of the interval; the ruler puts a tick every 5 minutes of it (10 past an hour).</summary>
    public int IntervalMinutes { get => (int)GetValue(IntervalMinutesProperty); set => SetValue(IntervalMinutesProperty, value); }

    public LaneTrack()
    {
        Loaded += (_, _) => Theme.Changed += InvalidateVisual;
        Unloaded += (_, _) => Theme.Changed -= InvalidateVisual;
    }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 200 : available.Width, Compact ? 16 : 28);

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 30) return;
        bool compact = Compact;
        double th = compact ? 5 : 6;                       // thread thickness
        double cy = compact ? Math.Round(h / 2) : 11;      // thread centre
        double x0 = 1, x1 = w - 2, len = x1 - x0;
        var track = new Rect(x0, cy - th / 2, len, th);

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // hit-test target

        // Ruler: a tick every 5 minutes of the interval (every 10 past an hour), plus the end.
        if (!compact)
        {
            int mins = Math.Max(5, IntervalMinutes);
            int step = mins > 60 ? 10 : 5;
            var tickPen = new Pen(Theme.B("B.InkFaint"), 1);
            dc.PushOpacity(0.6);
            for (int m = 0; m <= mins; m += step)
            {
                double x = Math.Round(x0 + len * m / mins) + 0.5;
                dc.DrawLine(tickPen, new Point(x, h - 5), new Point(x, h - 1));
            }
            if (mins % step != 0) dc.DrawLine(tickPen, new Point(x1 + 0.5, h - 5), new Point(x1 + 0.5, h - 1));
            dc.Pop();
        }

        if (State == LaneState.Off)
        {
            var dash = new Pen(Theme.B("B.InkFaint"), 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) };
            dc.DrawLine(dash, new Point(x0, Math.Round(cy) + 0.5), new Point(x1, Math.Round(cy) + 0.5));
            return;
        }

        // Track
        dc.DrawRoundedRectangle(Theme.B("B.Sunken"), new Pen(Theme.B("B.Line"), 1), track, th / 2, th / 2);

        double p = State == LaneState.Due ? 1 : Math.Clamp(Progress, 0, 1);
        Color c = Theme.C(State switch { LaneState.Due => "C.Due", LaneState.Next => "C.Next", _ => "C.Signal" });
        bool snoozed = State == LaneState.Snoozed;
        double hx = x0 + len * p;

        if (hx > x0 + 1)
        {
            var fill = new Rect(x0, track.Y, hx - x0, th);
            // Glow along the filled part: grows with the progress, never a hard shadow.
            if (p > 0.02)
            {
                for (int i = 3; i >= 1; i--)
                {
                    var g = fill; g.Inflate(i * 1.6, i * 1.6);
                    dc.DrawRoundedRectangle(new SolidColorBrush(A(c, 0.05 * p)), null, g, th / 2 + i * 1.6, th / 2 + i * 1.6);
                }
            }
            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(1, 0),
                GradientStops = { new GradientStop(A(c, 0.10), 0), new GradientStop(A(c, 0.55), 0.7), new GradientStop(c, 1) },
            };
            if (snoozed) dc.PushOpacity(0.5);
            dc.DrawRoundedRectangle(grad, null, fill, th / 2, th / 2);
            if (snoozed) dc.Pop();
        }

        // Head of light: a short bright line with a halo that grows as the break approaches.
        double hh = compact ? 4 : 5;
        double halo = 4 + p * 12;
        var haloBrush = new RadialGradientBrush(A(c, 0.30 + 0.35 * p), A(c, 0));
        dc.DrawEllipse(haloBrush, null, new Point(hx, cy), halo, halo * 0.8);
        var headPen = new Pen(new SolidColorBrush(c), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (snoozed) headPen.DashStyle = new DashStyle(new double[] { 0.5, 1.5 }, 0); // snoozed: dotted head, not just a colour
        dc.DrawLine(headPen, new Point(hx, cy - th / 2 - hh), new Point(hx, cy + th / 2 + hh));
    }
}

/// <summary>The focus block as a ring of polar light: one full turn is one block.</summary>
public sealed class PaceClock : FrameworkElement
{
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(PaceClock), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MinutesProperty = DependencyProperty.Register(
        nameof(Minutes), typeof(int), typeof(PaceClock), new FrameworkPropertyMetadata(25, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ActiveProperty = DependencyProperty.Register(
        nameof(Active), typeof(bool), typeof(PaceClock), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public int Minutes { get => (int)GetValue(MinutesProperty); set => SetValue(MinutesProperty, value); }
    public bool Active { get => (bool)GetValue(ActiveProperty); set => SetValue(ActiveProperty, value); }

    public PaceClock()
    {
        Loaded += (_, _) => Theme.Changed += InvalidateVisual;
        Unloaded += (_, _) => Theme.Changed -= InvalidateVisual;
    }

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size < 40) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double sw = 6, R = size / 2 - 10;
        Color ink = Theme.C("C.Ink");
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(A(ink, 0.10)), sw), c, R, R);

        // Quarter ticks keep the ring readable as a clock without a dial.
        var tick = new Pen(new SolidColorBrush(A(ink, 0.35)), 1.2);
        for (int q = 0; q < 4; q++)
        {
            double a = q * Math.PI / 2;
            dc.DrawLine(tick, new Point(c.X + (R - sw - 3) * Math.Sin(a), c.Y - (R - sw - 3) * Math.Cos(a)),
                              new Point(c.X + (R - sw - 7) * Math.Sin(a), c.Y - (R - sw - 7) * Math.Cos(a)));
        }

        double p = Math.Clamp(Progress, 0, 1);
        if (p < 0.002) return;
        Color sig = Theme.C("C.Signal"), next = Theme.C("C.Next");
        var geo = Arc(c, R, p);
        var grad = new LinearGradientBrush(next, sig, new Point(0, 0), new Point(1, 1));
        double dim = Active ? 1 : 0.55;
        dc.PushOpacity(dim);
        // Halo: the same arc, wider and faint.
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(A(sig, 0.14)), sw + 8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geo);
        dc.DrawGeometry(null, new Pen(grad, sw) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geo);
        dc.Pop();
    }

    private static Geometry Arc(Point c, double r, double p)
    {
        if (p >= 0.9999) return new EllipseGeometry(c, r, r);
        double a = p * 2 * Math.PI;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(new Point(c.X, c.Y - r), false, false);
            g.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        return geo;
    }
}

/// <summary>[−] value [+] — used for every number in the app (clearer than a slider for minutes).</summary>
public sealed class Stepper : Border
{
    private readonly TextBlock _text = new();
    private readonly Button _minus, _plus;
    private int _value;

    public int Min { get; set; } = 0;
    public int Max { get; set; } = 100;
    public int Step { get; set; } = 1;
    public string UnitKey { get; set; } = "unit.min";
    /// <summary>Formats the value (minutes after midnight) as a clock time.</summary>
    public bool IsTime { get; set; }
    public event Action<int>? ValueChanged;

    public int Value
    {
        get => _value;
        set { _value = Math.Clamp(value, Min, Max); Render(); }
    }

    public Stepper()
    {
        SetResourceReference(BackgroundProperty, "B.Sunken");
        SetResourceReference(BorderBrushProperty, "B.Line");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(5);
        HorizontalAlignment = HorizontalAlignment.Left;
        Height = 32;
        SnapsToDevicePixels = true;

        _minus = MakeButton("");
        _plus = MakeButton("");
        _minus.Click += (_, _) => Bump(-1);
        _plus.Click += (_, _) => Bump(+1);

        _text.MinWidth = 64;
        _text.TextAlignment = TextAlignment.Center;
        _text.VerticalAlignment = VerticalAlignment.Center;
        _text.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
        _text.FontWeight = FontWeights.SemiBold;
        _text.FontSize = 14;
        _text.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
        Typography.SetNumeralAlignment(_text, FontNumeralAlignment.Tabular);

        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(_minus);
        sp.Children.Add(_text);
        sp.Children.Add(_plus);
        Child = sp;
        Loaded += (_, _) => { Loc.I.Changed += Render; Render(); };
        Unloaded += (_, _) => Loc.I.Changed -= Render;
        PreviewMouseWheel += (_, e) => { Bump(e.Delta > 0 ? 1 : -1); e.Handled = true; };
    }

    private Button MakeButton(string glyph)
    {
        var b = new Button { Content = glyph, Width = 30, Height = 30 };
        b.SetResourceReference(StyleProperty, "Btn.Icon");
        return b;
    }

    private void Bump(int dir)
    {
        int nv = Math.Clamp(_value + dir * Step, Min, Max);
        if (IsTime) nv = ((_value + dir * Step) % 1440 + 1440) % 1440;
        if (nv == _value) return;
        _value = nv;
        Render();
        ValueChanged?.Invoke(_value);
    }

    private void Render()
    {
        _text.Text = IsTime
            ? $"{_value / 60:00}:{_value % 60:00}"
            : $"{_value} {Loc.I[UnitKey]}";
        if (!IsTime)
        {
            _minus.IsEnabled = _value > Min;
            _plus.IsEnabled = _value < Max;
        }
    }
}

/// <summary>Line icons for the four reminders, drawn in one stroke weight.</summary>
public static class Glyphs
{
    public static Geometry For(ReminderKind k) => Geometry.Parse(k switch
    {
        ReminderKind.Eyes => "M1.5,10 C4.6,4.6 15.4,4.6 18.5,10 C15.4,15.4 4.6,15.4 1.5,10 Z M10,7.3 A2.7,2.7 0 1 1 9.99,7.3 Z",
        ReminderKind.Stretch => "M10,1.6 A1.8,1.8 0 1 1 9.99,1.6 Z M4.2,2.6 L10,7.6 L15.8,2.6 M10,7.6 L10,12.6 M10,12.6 L6.6,18.4 M10,12.6 L13.4,18.4",
        ReminderKind.Water => "M10,2.2 C10,2.2 4.3,8.8 4.3,12.6 A5.7,5.7 0 0 0 15.7,12.6 C15.7,8.8 10,2.2 10,2.2 Z M7.4,12.8 A2.7,2.7 0 0 0 10,15.4",
        _ => "M8.4,1.8 A1.8,1.8 0 1 1 8.39,1.8 Z M8.4,6.2 L8.4,12 L13.6,12 L13.6,18 M4.6,8.6 L4.6,18 M4.6,14.6 L10.6,14.6",
    });

    public static Path Icon(ReminderKind k, double size = 18, string brushKey = "B.Ink")
    {
        var p = new Path
        {
            Data = For(k),
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            SnapsToDevicePixels = false,
        };
        p.SetResourceReference(Shape.StrokeProperty, brushKey);
        return p;
    }
}

public static class Fmt
{
    /// <summary>12:34 for a countdown, 1:05:00 past an hour.</summary>
    public static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>"4 h 12 min", "35 min", "45 s".</summary>
    public static string Span(double seconds, bool minutesFloor = false)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (t.TotalMinutes < 1) return minutesFloor ? "0 min" : $"{(int)t.TotalSeconds} s";
        if (t.TotalHours < 1) return $"{(int)t.TotalMinutes} min";
        return t.Minutes == 0 ? $"{(int)t.TotalHours} h" : $"{(int)t.TotalHours} h {t.Minutes} min";
    }

    /// <summary>"12 min" for tray/flyout; rounds up so it never says 0 min before it fires.</summary>
    public static string Minutes(double seconds)
    {
        if (seconds < 60) return $"{Math.Max(1, (int)Math.Ceiling(seconds))} s";
        int m = (int)Math.Ceiling(seconds / 60);
        return m >= 60 ? (m % 60 == 0 ? $"{m / 60} h" : $"{m / 60} h {m % 60} min") : $"{m} min";
    }

    public static string Time(DateTime t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);
}
