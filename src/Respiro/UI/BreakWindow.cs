using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Respiro.Core;
using WF = System.Windows.Forms;

namespace Respiro.UI;

/// <summary>
/// A timed break. Full screen: curtains of polar light rise and fall with your breath (4 s in,
/// 4 s out) behind a console panel with the countdown. Card: the same, small, in a corner,
/// without taking keyboard focus.
/// </summary>
public sealed class BreakWindow : Window
{
    private readonly Engine _e;
    private readonly BreakRequest _req;
    private readonly bool _full;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DateTime _start = DateTime.Now;
    private readonly TextBlock _count = new(), _title = new(), _body = new(), _breath = new();
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ScaleTransform _curtainScale = new(1, 0.62);
    private readonly ScaleTransform _barScale = new(0.12, 1);
    private readonly List<Window> _dimmers = new();
    private bool _finished;

    /// <summary>For screenshots: freeze the countdown at this many seconds left.</summary>
    public double? FrozenRemaining { get; set; }

    public BreakWindow(Engine engine, BreakRequest req, bool? forceFull = null)
    {
        _e = engine;
        _req = req;
        _full = forceFull ?? req.Style == BreakStyle.FullScreen;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        // Full screen is opaque: a layered (transparent) window the size of the screen costs hundreds of MB.
        AllowsTransparency = !_full;
        UseLayoutRounding = true;
        SetResourceReference(FontFamilyProperty, "F.Body");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Title = "Respiro";

        if (_full) BuildFull(); else BuildCard();

        _timer.Tick += (_, _) => Update();
        Loaded += (_, _) => { StartBreathing(); Update(); _timer.Start(); };
        Closed += (_, _) =>
        {
            _timer.Stop();
            foreach (var d in _dimmers) d.Close();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _req.AllowSkip && !_finished) Skip();
        };
    }

    // ----------------------------------------------------------------- layout

    private string TitleKey => _req.Kind switch
    {
        BreakKind.Eyes => "brk.Eyes.title",
        BreakKind.Stretch => "brk.Stretch.title",
        BreakKind.LongFocus => "brk.LongFocus.title",
        _ => "brk.Focus.title",
    };

    private string BodyText => _req.Kind switch
    {
        BreakKind.Eyes => Loc.I["brk.Eyes.body"],
        BreakKind.Stretch => Loc.I["brk.Stretch.body"],
        BreakKind.LongFocus => Loc.I.F("brk.LongFocus.body", _e.S.Focus.BlocksUntilLong),
        _ => Loc.I["brk.Focus.body"],
    };

    private ReminderKind IconKind => _req.Kind == BreakKind.Eyes ? ReminderKind.Eyes : ReminderKind.Stretch;

    private static Color A(Color c, double a) => Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    /// <summary>
    /// Three curtains of light (green, cyan, lime) anchored to the bottom edge, scaled vertically
    /// with the breath. The curtains are cached as a half-resolution bitmap, so the animation is a
    /// GPU stretch, not a redraw. A fine vertical stripe gives them their curtain texture.
    /// </summary>
    private Grid Aurora(double strength)
    {
        var host = new Grid { IsHitTestVisible = false, ClipToBounds = true };
        var curtains = new Grid
        {
            RenderTransformOrigin = new Point(0.5, 1),
            RenderTransform = _curtainScale,
            CacheMode = new BitmapCache(0.5),
        };
        double k = Theme.IsDark ? strength : strength * 0.75;
        var spec = new (string Key, double Left, double Alpha)[] { ("C.Signal", -0.08, 0.55), ("C.Next", 0.24, 0.50), ("C.Lime", 0.52, 0.38) };
        var rects = new List<(Rectangle R, double Left)>();
        foreach (var (key, left, alpha) in spec)
        {
            var col = Theme.C(key);
            var r = new Rectangle
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.5, 1), GradientOrigin = new Point(0.5, 1), RadiusX = 0.5, RadiusY = 1,
                    GradientStops = { new GradientStop(A(col, alpha * k), 0), new GradientStop(A(col, alpha * k * 0.35), 0.55), new GradientStop(A(col, 0), 1) },
                },
            };
            curtains.Children.Add(r);
            rects.Add((r, left));
        }
        host.Children.Add(curtains);

        // Curtain texture: thin stripes of the ground colour over the light.
        var ground = Theme.C("C.Ground");
        var stripe = new DrawingBrush(new GeometryDrawing(new SolidColorBrush(A(ground, 0.55)), null, new RectangleGeometry(new Rect(0, 0, 2, 1))))
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 9, 1), ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 9, 1), ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None,
        };
        stripe.Freeze();
        host.Children.Add(new Rectangle { Fill = stripe });

        host.SizeChanged += (_, e) =>
        {
            double w = e.NewSize.Width, h = e.NewSize.Height;
            foreach (var (r, left) in rects)
            {
                r.Width = w * 0.58;
                r.Height = h * 1.1;
                r.Margin = new Thickness(w * left, 0, 0, -h * 0.2);
            }
        };
        return host;
    }

    private FrameworkElement BreathBar(double width)
    {
        var track = new Border { Width = width, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, ClipToBounds = true };
        track.SetResourceReference(Border.BackgroundProperty, "B.Sunken");
        var fill = new Border { CornerRadius = new CornerRadius(2), RenderTransformOrigin = new Point(0, 0.5), RenderTransform = _barScale };
        fill.SetResourceReference(Border.BackgroundProperty, "B.Signal");
        track.Child = fill;
        return track;
    }

    private void BuildFull()
    {
        Background = new SolidColorBrush(Theme.C("C.Ground"));
        var root = new Grid();
        root.Children.Add(Aurora(1));

        var panel = new Border
        {
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            MaxWidth = 660, Margin = new Thickness(32), Padding = new Thickness(56, 34, 56, 30),
            CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(A(Theme.C("C.Surface"), 0.9)),
        };
        panel.SetResourceReference(Border.BorderBrushProperty, "B.Line");

        var center = new StackPanel();
        var chip = Ui.IconChip(IconKind);
        chip.Width = chip.Height = 52;
        chip.CornerRadius = new CornerRadius(26);
        ((Path)chip.Child).Width = ((Path)chip.Child).Height = 24;
        chip.HorizontalAlignment = HorizontalAlignment.Center;
        center.Children.Add(chip);

        _title.SetResourceReference(StyleProperty, "T.Title");
        _title.FontSize = 38;
        _title.TextAlignment = TextAlignment.Center;
        _title.TextWrapping = TextWrapping.Wrap;
        _title.Margin = new Thickness(0, 20, 0, 0);
        center.Children.Add(_title);

        _body.SetResourceReference(StyleProperty, "T.Soft");
        _body.FontSize = 17;
        _body.TextAlignment = TextAlignment.Center;
        _body.Margin = new Thickness(0, 10, 0, 0);
        _body.LineHeight = 26;
        center.Children.Add(_body);

        _count.SetResourceReference(StyleProperty, "T.Num");
        _count.FontSize = 96;
        _count.HorizontalAlignment = HorizontalAlignment.Center;
        _count.Margin = new Thickness(0, 16, 0, 10);
        center.Children.Add(_count);

        center.Children.Add(BreathBar(260));
        _breath.SetResourceReference(StyleProperty, "T.Soft");
        _breath.FontSize = 15;
        _breath.HorizontalAlignment = HorizontalAlignment.Center;
        _breath.Margin = new Thickness(0, 8, 0, 26);
        center.Children.Add(_breath);

        BuildButtons(true);
        center.Children.Add(_buttons);
        panel.Child = center;
        root.Children.Add(panel);
        Content = root;
    }

    private void BuildCard()
    {
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.Height;
        Width = 392 + 32;
        ShowActivated = false;

        var card = new Border
        {
            Margin = new Thickness(16, 12, 16, 20),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = 0.28, Color = Color.FromRgb(0, 0, 0) },
        };
        card.SetResourceReference(Border.BackgroundProperty, "B.Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "B.Line");

        var inner = new Grid();
        var aurora = Aurora(0.55);
        // Clip the light to the card's rounded shape.
        inner.SizeChanged += (_, e) => inner.Clip = new RectangleGeometry(new Rect(e.NewSize), 7, 7);
        inner.Children.Add(aurora);

        var sp = new StackPanel { Margin = new Thickness(20, 18, 20, 16) };
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(Ui.IconChip(IconKind));
        _title.SetResourceReference(StyleProperty, "T.H2");
        _title.FontSize = 17;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.Margin = new Thickness(12, 0, 0, 0);
        head.Children.Add(_title);
        sp.Children.Add(head);

        _body.SetResourceReference(StyleProperty, "T.Soft");
        _body.Margin = new Thickness(0, 12, 0, 0);
        sp.Children.Add(_body);

        var countRow = new Grid { Margin = new Thickness(0, 10, 0, 8) };
        _count.SetResourceReference(StyleProperty, "T.Num");
        _count.FontSize = 44;
        countRow.Children.Add(_count);
        _breath.SetResourceReference(StyleProperty, "T.Soft");
        _breath.HorizontalAlignment = HorizontalAlignment.Right;
        _breath.VerticalAlignment = VerticalAlignment.Center;
        countRow.Children.Add(_breath);
        sp.Children.Add(countRow);

        BuildButtons(false);
        _buttons.HorizontalAlignment = HorizontalAlignment.Left;
        sp.Children.Add(_buttons);
        inner.Children.Add(sp);
        card.Child = inner;
        Content = card;
    }

    private void BuildButtons(bool full)
    {
        _buttons.Children.Clear();
        if (!_req.AllowSkip)
        {
            var note = Ui.Text("brk.strictNote", "T.Faint");
            note.HorizontalAlignment = HorizontalAlignment.Center;
            _buttons.Children.Add(note);
            return;
        }
        var snooze = new Button { Margin = new Thickness(0, 0, 8, 0) };
        snooze.SetResourceReference(StyleProperty, "Btn.Secondary");
        snooze.SetBinding(ContentProperty, new System.Windows.Data.Binding("[brk.snooze]") { Source = Loc.I });
        snooze.Click += (_, _) => Snooze();
        var skip = new Button();
        skip.SetResourceReference(StyleProperty, "Btn.Ghost");
        skip.SetBinding(ContentProperty, new System.Windows.Data.Binding("[brk.skip]") { Source = Loc.I });
        skip.Click += (_, _) => Skip();
        _buttons.Children.Add(snooze);
        _buttons.Children.Add(skip);
        if (full)
        {
            var esc = Ui.Text("brk.esc", "T.Faint");
            esc.VerticalAlignment = VerticalAlignment.Center;
            esc.Margin = new Thickness(14, 0, 0, 0);
            _buttons.Children.Add(esc);
        }
    }

    // ----------------------------------------------------------------- show

    public void Present()
    {
        if (_full)
        {
            var primary = WF.Screen.PrimaryScreen;
            foreach (var s in WF.Screen.AllScreens)
            {
                if (primary != null && s.Primary) continue;
                _dimmers.Add(Dimmer(s));
            }
            Left = 0; Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            Show();
            WindowState = WindowState.Maximized;
            Activate();
            Focus();
        }
        else
        {
            Left = -10000;
            Show();
            var wa = SystemParameters.WorkArea;
            UpdateLayout();
            Left = wa.Right - ActualWidth;
            Top = wa.Bottom - ActualHeight + 4;
        }
    }

    private Window Dimmer(WF.Screen s)
    {
        var bg = Theme.C("C.Ground");
        var w = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true,
            Background = new SolidColorBrush(bg),
            ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        var dpi = VisualTreeHelper.GetDpi(Application.Current.MainWindow ?? this);
        w.Left = s.Bounds.Left / dpi.DpiScaleX + 50;
        w.Top = s.Bounds.Top / dpi.DpiScaleY + 50;
        w.Width = 200; w.Height = 200;
        w.Show();
        w.WindowState = WindowState.Maximized;
        return w;
    }

    private void StartBreathing()
    {
        if (!SystemParameters.ClientAreaAnimation || FrozenRemaining.HasValue || Environment.GetEnvironmentVariable("RESPIRO_STILL") == "1")
        {
            _curtainScale.ScaleY = 0.86;
            _barScale.ScaleX = 0.6;
            return;
        }
        Animate(_curtainScale, ScaleTransform.ScaleYProperty, 0.62, 1.0);
        Animate(_barScale, ScaleTransform.ScaleXProperty, 0.12, 1.0);
    }

    private static void Animate(ScaleTransform t, DependencyProperty prop, double from, double to)
    {
        var anim = new DoubleAnimation(from, to, TimeSpan.FromSeconds(4))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Timeline.SetDesiredFrameRate(anim, 30);
        t.BeginAnimation(prop, anim);
    }

    private void Update()
    {
        var L = Loc.I;
        if (_finished) return;
        double elapsed = (DateTime.Now - _start).TotalSeconds;
        double remaining = FrozenRemaining ?? Math.Max(0, _req.DurationSec - elapsed);
        _title.Text = L[TitleKey];
        _body.Text = BodyText;
        _count.Text = Fmt.Clock(remaining);
        _breath.Text = ((int)(elapsed / 4) % 2 == 0 || FrozenRemaining.HasValue) ? L["brk.in"] : L["brk.out"];
        if (remaining <= 0 && !FrozenRemaining.HasValue) Finish();
    }

    private void Finish()
    {
        _finished = true;
        _timer.Stop();
        _title.Text = Loc.I["brk.done"];
        _count.Text = "00:00";
        _breath.Text = "";
        _buttons.Visibility = Visibility.Hidden;
        if (_e.S.Sound) Chime.Play();
        _e.FinishBreak(_req, true);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        t.Tick += (_, _) => { t.Stop(); Close(); };
        t.Start();
    }

    private void Skip()
    {
        if (_finished) return;
        _finished = true;
        _e.FinishBreak(_req, false);
        Close();
    }

    private void Snooze()
    {
        if (_finished) return;
        _finished = true;
        _e.SnoozeBreak(_req);
        Close();
    }
}
