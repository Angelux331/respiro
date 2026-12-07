using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>Builders shared by the Reminders and Settings pages.</summary>
internal static class Ui
{
    public static TextBlock Text(string key, string style, double? size = null)
    {
        var t = new TextBlock();
        t.SetResourceReference(FrameworkElement.StyleProperty, style);
        t.SetBinding(TextBlock.TextProperty, new Binding($"[{key}]") { Source = Loc.I });
        if (size is { } s) t.FontSize = s;
        return t;
    }

    public static Border Panel(UIElement child, Thickness? margin = null)
    {
        var b = new Border { Child = child, Padding = new Thickness(20, 16, 20, 16), Margin = margin ?? new Thickness(0, 0, 0, 12) };
        b.SetResourceReference(FrameworkElement.StyleProperty, "Panel");
        return b;
    }

    public static FrameworkElement Field(string labelKey, UIElement control, double minWidth = 0)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 28, 0), MinWidth = minWidth };
        var l = Text(labelKey, "T.Faint");
        l.Margin = new Thickness(0, 0, 0, 6);
        sp.Children.Add(l);
        sp.Children.Add(control);
        return sp;
    }

    public static CheckBox Switch(bool value, Action<bool> changed)
    {
        var c = new CheckBox { IsChecked = value };
        c.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
        c.Checked += (_, _) => changed(true);
        c.Unchecked += (_, _) => changed(false);
        return c;
    }

    /// <summary>A segmented control from (value, labelKey) pairs.</summary>
    public static Border Segmented<T>(IEnumerable<(T Value, string Key)> options, T current, Action<T> changed)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        string group = Guid.NewGuid().ToString("N");
        foreach (var (value, key) in options)
        {
            var rb = new RadioButton { GroupName = group, IsChecked = Equals(value, current) };
            rb.SetResourceReference(FrameworkElement.StyleProperty, "Seg");
            rb.SetBinding(ContentControl.ContentProperty, new Binding($"[{key}]") { Source = Loc.I });
            var v = value;
            rb.Checked += (_, _) => changed(v);
            sp.Children.Add(rb);
        }
        var track = new Border { Child = sp };
        track.SetResourceReference(FrameworkElement.StyleProperty, "SegTrack");
        return track;
    }

    /// <summary>Title + description on the left, control on the right.</summary>
    public static Grid Row(string titleKey, string? descKey, UIElement control)
    {
        var g = new Grid { Margin = new Thickness(0, 12, 0, 12) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var sp = new StackPanel { Margin = new Thickness(0, 0, 24, 0), VerticalAlignment = VerticalAlignment.Center };
        var t = Text(titleKey, "T.Body");
        t.FontWeight = FontWeights.SemiBold;
        sp.Children.Add(t);
        if (descKey != null)
        {
            var d = Text(descKey, "T.Soft");
            d.Margin = new Thickness(0, 3, 0, 0);
            d.FontSize = 12.5;
            sp.Children.Add(d);
        }
        g.Children.Add(sp);
        if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    public static Border Rule()
    {
        var b = new Border();
        b.SetResourceReference(FrameworkElement.StyleProperty, "Rule");
        return b;
    }

    public static StackPanel PageHeader(string titleKey, string? subKey)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 22) };
        sp.Children.Add(Text(titleKey, "T.Title"));
        if (subKey != null)
        {
            var s = Text(subKey, "T.Soft");
            s.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(s);
        }
        return sp;
    }

    public static Border IconChip(ReminderKind k)
    {
        var b = new Border
        {
            Width = 38, Height = 38, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
            Child = Glyphs.Icon(k, 18, "B.Ink"), VerticalAlignment = VerticalAlignment.Top, SnapsToDevicePixels = true,
            Background = Brushes.Transparent,
        };
        b.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        return b;
    }
}

public sealed class RemindersPage : UserControl, IPage
{
    private readonly Engine _e;

    public RemindersPage(Engine engine)
    {
        _e = engine;
        var root = new StackPanel { Margin = new Thickness(36, 2, 36, 32) };
        root.Children.Add(Ui.PageHeader("rp.title", "rp.sub"));
        foreach (var k in Engine.Kinds) root.Children.Add(ReminderCard(k));
        root.Children.Add(FocusCard());
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    }

    public void Refresh() { }

    private void Changed()
    {
        App.Me.SaveSettings();
        _e.ClampToIntervals();
    }

    private Border ReminderCard(ReminderKind k)
    {
        var rs = _e.S.For(k);
        var outer = new StackPanel();

        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(Ui.IconChip(k));
        var txt = new StackPanel { Margin = new Thickness(14, 0, 24, 0), VerticalAlignment = VerticalAlignment.Center };
        txt.Children.Add(Ui.Text($"rem.{k}", "T.H2"));
        var desc = Ui.Text($"rem.{k}.desc", "T.Soft");
        desc.Margin = new Thickness(0, 3, 0, 0);
        txt.Children.Add(desc);
        Grid.SetColumn(txt, 1);
        head.Children.Add(txt);

        var fields = new WrapPanel { Margin = new Thickness(52, 14, 0, 0) };
        var sw = Ui.Switch(rs.Enabled, on =>
        {
            rs.Enabled = on;
            if (on) _e.ResetCounter(k);
            fields.IsEnabled = on;
            fields.Opacity = on ? 1 : 0.45;
            Changed();
        });
        sw.ToolTip = Loc.I[$"rem.{k}"];
        Grid.SetColumn(sw, 2);
        head.Children.Add(sw);
        outer.Children.Add(head);

        var every = new Stepper { Min = k == ReminderKind.Eyes ? 10 : 15, Max = 180, Step = 5, UnitKey = "unit.min" };
        every.Value = rs.IntervalMin;
        every.ValueChanged += v => { rs.IntervalMin = v; Changed(); };
        fields.Children.Add(Ui.Field("rp.every", every));

        if (k is ReminderKind.Eyes or ReminderKind.Stretch)
        {
            Stepper len;
            if (k == ReminderKind.Eyes)
            {
                len = new Stepper { Min = 10, Max = 120, Step = 5, UnitKey = "unit.sec" };
                len.Value = rs.DurationSec;
                len.ValueChanged += v => { rs.DurationSec = v; Changed(); };
            }
            else
            {
                len = new Stepper { Min = 1, Max = 15, Step = 1, UnitKey = "unit.min" };
                len.Value = Math.Max(1, rs.DurationSec / 60);
                len.ValueChanged += v => { rs.DurationSec = v * 60; Changed(); };
            }
            fields.Children.Add(Ui.Field("rp.length", len));
            fields.Children.Add(Ui.Field("rp.style", Ui.Segmented(
                new[] { (BreakStyle.Card, "rp.style.Card"), (BreakStyle.FullScreen, "rp.style.FullScreen") },
                rs.Style, v => { rs.Style = v; Changed(); })));
        }
        else
        {
            var note = Ui.Text("rp.nudge", "T.Soft");
            note.Margin = new Thickness(0, 7, 0, 0);
            fields.Children.Add(Ui.Field("rp.style", note));
        }
        fields.IsEnabled = rs.Enabled;
        fields.Opacity = rs.Enabled ? 1 : 0.45;
        outer.Children.Add(fields);
        return Ui.Panel(outer);
    }

    private Border FocusCard()
    {
        var f = _e.S.Focus;
        var outer = new StackPanel();
        outer.Children.Add(Ui.Text("rp.focus", "T.H2"));
        var sub = Ui.Text("rp.focus.sub", "T.Soft");
        sub.Margin = new Thickness(0, 3, 0, 0);
        outer.Children.Add(sub);

        var fields = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        Stepper S(int min, int max, int step, string unit, int value, Action<int> set)
        {
            var s = new Stepper { Min = min, Max = max, Step = step, UnitKey = unit };
            s.Value = value;
            s.ValueChanged += v => { set(v); App.Me.SaveSettings(); };
            s.Margin = new Thickness(0, 0, 0, 10);
            return s;
        }
        fields.Children.Add(Ui.Field("rp.focusLen", S(5, 120, 5, "unit.min", f.FocusMin, v => f.FocusMin = v)));
        fields.Children.Add(Ui.Field("rp.short", S(1, 30, 1, "unit.min", f.ShortBreakMin, v => f.ShortBreakMin = v)));
        fields.Children.Add(Ui.Field("rp.long", S(5, 60, 5, "unit.min", f.LongBreakMin, v => f.LongBreakMin = v)));
        fields.Children.Add(Ui.Field("rp.longEvery", S(2, 8, 1, "unit.blocks", f.BlocksUntilLong, v => f.BlocksUntilLong = v)));
        outer.Children.Add(fields);
        return Ui.Panel(outer);
    }
}
