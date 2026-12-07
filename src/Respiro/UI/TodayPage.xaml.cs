using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using Respiro.Core;

namespace Respiro.UI;

public partial class TodayPage : UserControl, IPage
{
    private readonly Engine _e;
    private readonly Dictionary<ReminderKind, LaneRow> _rows = new();
    private readonly List<(Border Bar, TextBlock Value, TextBlock Day)> _week = new();
    private string _weekStamp = "";

    private sealed class LaneRow
    {
        public required LaneTrack Track;
        public required TextBlock Name;
        public required TextBlock Count;
        public required Button Take;
        public required Border Chip;
        public required System.Windows.Shapes.Path Icon;
    }

    public TodayPage(Engine engine)
    {
        _e = engine;
        InitializeComponent();
        BuildLanes();
        BuildWeek();
    }

    private void BuildLanes()
    {
        int i = 0;
        foreach (var k in Engine.Kinds)
        {
            if (i > 0) Lanes.Children.Add(new Border { Height = 1, Margin = new Thickness(0, 4, 0, 4), SnapsToDevicePixels = true }.WithBrush("B.Line"));
            i++;

            var g = new Grid { Height = 40 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });

            // Icon in an outlined square, like a console pane's badge.
            var icon = Glyphs.Icon(k, 16, "B.Ink");
            var chip = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left, Child = icon, SnapsToDevicePixels = true,
                Background = Brushes.Transparent,
            };
            chip.SetResourceReference(Border.BorderBrushProperty, "B.Line");
            g.Children.Add(chip);

            var name = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
            Grid.SetColumn(name, 1);
            g.Children.Add(name);

            var track = new LaneTrack { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(track, 2);
            g.Children.Add(track);

            var count = new TextBlock
            {
                FontWeight = FontWeights.SemiBold, FontSize = 17,
                TextAlignment = TextAlignment.Right, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
            };
            count.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
            Grid.SetColumn(count, 3);
            g.Children.Add(count);

            var take = new Button { Content = "", HorizontalAlignment = HorizontalAlignment.Right };
            take.SetResourceReference(StyleProperty, "Btn.Icon");
            var kind = k;
            take.Click += (_, _) => _e.TriggerNow(kind);
            Grid.SetColumn(take, 4);
            g.Children.Add(take);

            Lanes.Children.Add(g);
            _rows[k] = new LaneRow { Track = track, Name = name, Count = count, Take = take, Chip = chip, Icon = icon };
        }
    }

    private void BuildWeek()
    {
        for (int i = 0; i < 7; i++)
        {
            Week.ColumnDefinitions.Add(new ColumnDefinition());
            var col = new Grid();
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };
            var val = new TextBlock { FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) };
            val.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
            val.SetResourceReference(TextBlock.ForegroundProperty, "B.InkSoft");
            var bar = new Border { Width = 26, CornerRadius = new CornerRadius(3, 3, 0, 0), SnapsToDevicePixels = true };
            stack.Children.Add(val);
            stack.Children.Add(bar);
            col.Children.Add(stack);
            var day = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
            day.SetResourceReference(TextBlock.ForegroundProperty, "B.InkSoft");
            Grid.SetRow(day, 1);
            col.Children.Add(day);
            // baseline rule
            var rule = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom };
            rule.SetResourceReference(Border.BackgroundProperty, "B.Line");
            col.Children.Add(rule);
            Grid.SetColumn(col, i);
            Week.Children.Add(col);
            _week.Add((bar, val, day));
        }
    }

    public void Refresh()
    {
        var L = Loc.I;
        var now = DateTime.Now;
        string date = now.ToString(L.Spanish ? "dddd, d 'de' MMMM" : "dddd, MMMM d", L.Culture);
        DateTitle.Text = char.ToUpper(date[0], L.Culture) + date[1..];

        var next = _e.NextKind;
        var status = _e.Status;
        if (next is { } nk && _e.S.For(nk).Enabled)
        {
            string head = status switch
            {
                EngineStatus.Paused => _e.PausedUntil is { } u ? L.F("status.paused", Fmt.Time(u)) : L["status.pausedIndef"],
                EngineStatus.Quiet => L.F("status.quiet", Fmt.Time(_e.QuietEndsAt())),
                EngineStatus.FullScreen => L["status.fullscreen"],
                EngineStatus.Away => L["status.away"],
                _ => L.F("fly.in", L[$"rem.{nk}"], Fmt.Minutes(_e.RemainingSec(nk))),
            };
            Summary.Text = head;
        }
        else Summary.Text = L["fly.allOff"];

        bool anyOn = false;
        foreach (var (k, row) in _rows)
        {
            var rs = _e.S.For(k);
            row.Name.Text = L[$"rem.{k}"];
            row.Take.ToolTip = L["today.take"];
            if (!rs.Enabled)
            {
                row.Track.State = LaneState.Off;
                row.Track.IntervalMinutes = rs.IntervalMin;
                row.Count.Text = L["today.off"];
                row.Count.FontSize = 12.5;
                row.Count.FontFamily = (FontFamily)FindResource("F.Body");
                row.Count.FontWeight = FontWeights.Normal;
                row.Count.SetResourceReference(TextBlock.ForegroundProperty, "B.InkFaint");
                row.Name.SetResourceReference(TextBlock.ForegroundProperty, "B.InkFaint");
                row.Take.Visibility = Visibility.Hidden;
                row.Chip.Opacity = 0.5;
                row.Icon.Opacity = 0.6;
                continue;
            }
            anyOn = true;
            row.Chip.Opacity = 1;
            row.Icon.Opacity = 1;
            row.Take.Visibility = Visibility.Visible;
            row.Name.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
            row.Count.FontFamily = (FontFamily)FindResource("F.Mono");
            row.Count.FontWeight = FontWeights.SemiBold;
            row.Track.IntervalMinutes = rs.IntervalMin;
            row.Track.Progress = _e.Progress(k);
            bool due = _e.IsDue(k);
            if (due)
            {
                row.Track.State = LaneState.Due;
                bool waiting = status != EngineStatus.Running;
                row.Count.Text = waiting ? L["today.waiting"] : L["today.now"];
                row.Count.FontSize = 15;
                row.Count.SetResourceReference(TextBlock.ForegroundProperty, waiting ? "B.InkSoft" : "B.Due");
            }
            else
            {
                row.Track.State = _e.IsSnoozed(k) ? LaneState.Snoozed : (k == next ? LaneState.Next : LaneState.Quiet);
                row.Count.Text = Fmt.Clock(_e.RemainingSec(k));
                row.Count.FontSize = 17;
                row.Count.SetResourceReference(TextBlock.ForegroundProperty, k == next ? "B.Ink" : "B.InkSoft");
            }
        }
        NoneOn.Visibility = anyOn ? Visibility.Collapsed : Visibility.Visible;

        RefreshFocus();
        RefreshDay();
    }

    private void RefreshFocus()
    {
        var L = Loc.I;
        var f = _e.S.Focus;
        Clock.Minutes = f.FocusMin;
        Clock.Progress = _e.FocusProgress;
        Clock.Active = _e.Phase == FocusPhase.Focus;
        BlockLabel.Text = L.F("focus.block", Math.Min(_e.BlockIndex, f.BlocksUntilLong), f.BlocksUntilLong);
        FocusTime.Text = Fmt.Clock(_e.FocusRemaining.TotalSeconds);
        switch (_e.Phase)
        {
            case FocusPhase.Focus:
                FocusState.Text = L.F("focus.endsAt", Fmt.Time(_e.FocusEndsAt));
                FocusMain.Content = L["focus.pause"];
                FocusMain.Style = (Style)FindResource("Btn.Secondary");
                FocusStop.Visibility = Visibility.Visible;
                break;
            case FocusPhase.Paused:
                FocusState.Text = L["focus.paused"];
                FocusMain.Content = L["focus.resume"];
                FocusMain.Style = (Style)FindResource("Btn.Primary");
                FocusStop.Visibility = Visibility.Visible;
                break;
            case FocusPhase.Break:
                FocusState.Text = L["focus.onBreak"];
                FocusMain.Content = L["focus.start"];
                FocusMain.Style = (Style)FindResource("Btn.Primary");
                FocusStop.Visibility = Visibility.Collapsed;
                break;
            default:
                FocusState.Text = L.F("focus.plan", f.FocusMin, f.ShortBreakMin);
                FocusMain.Content = L["focus.start"];
                FocusMain.Style = (Style)FindResource("Btn.Primary");
                FocusStop.Visibility = Visibility.Collapsed;
                break;
        }
    }

    private void RefreshDay()
    {
        var L = Loc.I;
        var d = _e.Stats.Today;
        ActiveVal.Text = Fmt.Span(d.ActiveSeconds, true);
        FocusVal.Text = Fmt.Span(d.FocusSeconds, true);
        FocusSub.Text = d.FocusBlocks == 1 ? L["day.blocks1"] : L.F("day.blocks", d.FocusBlocks);
        BreaksVal.Text = d.BreaksTaken.ToString(L.Culture);
        BreaksSub.Text = d.BreaksSkipped == 0 ? L["day.noneSkipped"] : d.BreaksSkipped == 1 ? L["day.skipped1"] : L.F("day.skipped", d.BreaksSkipped);
        WaterVal.Text = d.Water.ToString(L.Culture);

        // The week only changes every minute or so; avoid relayout every second.
        var week = _e.Stats.LastWeek();
        string stamp = string.Join("|", week.Select(w => $"{(int)((w.Stats?.FocusSeconds ?? 0) / 60)}")) + L.Spanish + Theme.IsDark;
        if (stamp == _weekStamp) return;
        _weekStamp = stamp;

        string[] es = { "Dom", "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb" };
        string[] en = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        double max = Math.Max(30, week.Max(w => (w.Stats?.FocusSeconds ?? 0) / 60));
        bool any = week.Any(w => (w.Stats?.FocusSeconds ?? 0) >= 60);
        Week.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        WeekEmpty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        for (int i = 0; i < 7; i++)
        {
            var (date, st) = week[i];
            double mins = (st?.FocusSeconds ?? 0) / 60;
            var (bar, val, day) = _week[i];
            bool isToday = i == 6;
            bar.Height = Math.Max(3, 68 * mins / max);
            bar.SetResourceReference(Border.BackgroundProperty, isToday ? "B.Signal" : "B.SignalSoft");
            val.Text = mins >= 1 ? ((int)mins).ToString(L.Culture) : "";
            day.Text = isToday ? L["nav.today"] : (L.Spanish ? es : en)[(int)date.DayOfWeek];
            day.FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal;
            day.SetResourceReference(TextBlock.ForegroundProperty, isToday ? "B.Ink" : "B.InkSoft");
        }
    }

    private void FocusMain_Click(object sender, RoutedEventArgs e)
    {
        switch (_e.Phase)
        {
            case FocusPhase.Focus: _e.PauseFocus(); break;
            case FocusPhase.Paused: _e.ResumeFocus(); break;
            default: _e.StartFocus(); break;
        }
    }

    private void FocusStop_Click(object sender, RoutedEventArgs e) => _e.StopFocus();

    private void ChooseReminders_Click(object sender, RoutedEventArgs e) => App.Me.ShowPage("reminders");
}

internal static class BorderExt
{
    public static Border WithBrush(this Border b, string key)
    {
        b.SetResourceReference(Border.BackgroundProperty, key);
        return b;
    }
}