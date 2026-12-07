using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>Water and posture: a small card with one Done button. Never takes keyboard focus.</summary>
public sealed class NudgeWindow : FloatWindow
{
    private readonly Engine _e;
    private readonly ReminderKind _kind;
    private readonly DispatcherTimer _auto = new() { Interval = TimeSpan.FromSeconds(60) };
    private bool _answered;

    public NudgeWindow(Engine engine, ReminderKind kind) : base(372)
    {
        _e = engine;
        _kind = kind;
        ShowActivated = false;

        var root = new Grid { Margin = new Thickness(18, 16, 12, 16) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        root.Children.Add(Ui.IconChip(kind));

        var sp = new StackPanel { Margin = new Thickness(14, 0, 8, 0) };
        var title = Ui.Text($"nudge.{kind}.title", "T.H2");
        sp.Children.Add(title);
        var body = new TextBlock { Margin = new Thickness(0, 4, 0, 0) };
        body.SetResourceReference(StyleProperty, "T.Soft");
        body.Text = kind == ReminderKind.Water
            ? Loc.I.F("nudge.Water.body", Fmt.Span((DateTime.Now - engine.LastAt(kind)).TotalSeconds < 60 ? engine.IntervalSec(kind) : (DateTime.Now - engine.LastAt(kind)).TotalSeconds))
            : Loc.I["nudge.Posture.body"];
        sp.Children.Add(body);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var done = new Button { Margin = new Thickness(0, 0, 8, 0) };
        done.SetResourceReference(StyleProperty, "Btn.Primary");
        done.SetBinding(ContentProperty, new System.Windows.Data.Binding("[nudge.done]") { Source = Loc.I });
        done.Click += (_, _) => Answer(true);
        var later = new Button();
        later.SetResourceReference(StyleProperty, "Btn.Secondary");
        later.SetBinding(ContentProperty, new System.Windows.Data.Binding("[nudge.later]") { Source = Loc.I });
        later.Click += (_, _) => Answer(false);
        buttons.Children.Add(done);
        buttons.Children.Add(later);
        sp.Children.Add(buttons);
        Grid.SetColumn(sp, 1);
        root.Children.Add(sp);

        var close = new Button { Content = "", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -6, -2, 0) };
        close.SetResourceReference(StyleProperty, "Btn.Icon");
        close.Click += (_, _) => Answer(false);
        Grid.SetColumn(close, 2);
        root.Children.Add(close);

        Card.Child = root;
        _auto.Tick += (_, _) => Answer(false);
        Closed += (_, _) => { _auto.Stop(); if (!_answered && !Shots.Active) _e.FinishNudge(_kind, false); };
    }

    public void ShowCard()
    {
        Left = -10000;
        Show();
        PlaceBottomRight();
        _auto.Start();
    }

    private void Answer(bool done)
    {
        if (_answered) return;
        _answered = true;
        _e.FinishNudge(_kind, done);
        Close();
    }
}
