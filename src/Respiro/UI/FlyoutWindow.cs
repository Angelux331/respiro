using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
using System.Linq;
using Respiro.Block;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>The tray widget: next break, the lanes in miniature, focus and pause in one card.</summary>
public sealed class FlyoutWindow : FloatWindow, IConfirmHost
{
    private readonly Engine _e;
    private readonly TextBlock _status = new(), _nextName = new(), _nextTime = new(), _focusTime = new(), _focusLabel = new();
    private readonly Button _focusBtn = new(), _resume = new();
    private readonly StackPanel _pauseRow = new() { Orientation = Orientation.Horizontal };
    private readonly Dictionary<ReminderKind, (Grid Row, LaneTrack Track, TextBlock Time, TextBlock Name)> _lanes = new();
    private readonly StackPanel _nextBlock = new();
    private readonly TextBlock _allOff;
    private TextBlock _pauseLabel = null!;
    // Website blocking (from Umbral's tray panel)
    private readonly CheckBox _blockSw = new();
    private readonly TextBlock _blockState = new();
    private readonly Button _sitesBtn = new();
    private readonly StackPanel _siteList = new();
    private readonly ScrollViewer _sitesScroll;
    private readonly ConfirmPanel _confirm = new();
    private readonly StackPanel _root;
    private bool _sitesOpen, _confirming, _closing;
    private string _siteStamp = "";
    private DateTime _holdSites;

    public FlyoutWindow(Engine engine) : base(344)
    {
        _e = engine;
        var root = new StackPanel { Margin = new Thickness(18, 16, 18, 14) };
        _root = root;

        // Header
        var head = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        var brand = new StackPanel { Orientation = Orientation.Horizontal };
        brand.Children.Add(new Image
        {
            Width = 20, Height = 20,
            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Respiro.ico")),
        });
        var name = new TextBlock { Text = "Respiro", FontWeight = FontWeights.SemiBold, FontSize = 16, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        name.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
        brand.Children.Add(name);
        head.Children.Add(brand);
        _status.SetResourceReference(StyleProperty, "T.Faint");
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.TextWrapping = TextWrapping.NoWrap;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.MaxWidth = 190;
        head.Children.Add(_status);
        root.Children.Add(head);

        // Next break
        _nextBlock.Children.Add(Ui.Text("fly.next", "T.Faint"));
        var nextRow = new Grid { Margin = new Thickness(0, 2, 0, 10) };
        _nextName.FontSize = 18;
        _nextName.FontWeight = FontWeights.SemiBold;
        _nextName.VerticalAlignment = VerticalAlignment.Bottom;
        _nextName.Margin = new Thickness(0, 0, 0, 5);
        _nextName.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
        _nextTime.SetResourceReference(StyleProperty, "T.Num");
        _nextTime.FontSize = 34;
        _nextTime.HorizontalAlignment = HorizontalAlignment.Right;
        nextRow.Children.Add(_nextName);
        nextRow.Children.Add(_nextTime);
        _nextBlock.Children.Add(nextRow);
        root.Children.Add(_nextBlock);

        _allOff = Ui.Text("fly.allOff", "T.Soft");
        _allOff.Margin = new Thickness(0, 0, 0, 10);
        root.Children.Add(_allOff);

        // Mini lanes
        var lanes = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        foreach (var k in Engine.Kinds)
        {
            var g = new Grid { Height = 22 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            var n = new TextBlock { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            n.SetResourceReference(TextBlock.ForegroundProperty, "B.InkSoft");
            var t = new LaneTrack { Compact = true, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 1);
            var tm = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Right, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            tm.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
            tm.SetResourceReference(TextBlock.ForegroundProperty, "B.InkSoft");
            Grid.SetColumn(tm, 2);
            g.Children.Add(n); g.Children.Add(t); g.Children.Add(tm);
            lanes.Children.Add(g);
            _lanes[k] = (g, t, tm, n);
        }
        root.Children.Add(lanes);
        root.Children.Add(Ui.Rule());

        // Focus row
        var focus = new Grid { Margin = new Thickness(0, 12, 0, 12) };
        var fl = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _focusLabel.SetResourceReference(StyleProperty, "T.Faint");
        _focusTime.SetResourceReference(StyleProperty, "T.Num");
        _focusTime.FontSize = 20;
        fl.Children.Add(_focusLabel);
        fl.Children.Add(_focusTime);
        focus.Children.Add(fl);
        _focusBtn.SetResourceReference(StyleProperty, "Btn.Secondary");
        _focusBtn.HorizontalAlignment = HorizontalAlignment.Right;
        _focusBtn.VerticalAlignment = VerticalAlignment.Center;
        _focusBtn.Click += (_, _) =>
        {
            switch (_e.Phase)
            {
                case FocusPhase.Focus: _e.PauseFocus(); break;
                case FocusPhase.Paused: _e.ResumeFocus(); break;
                default: _e.StartFocus(); break;
            }
        };
        focus.Children.Add(_focusBtn);
        root.Children.Add(focus);
        root.Children.Add(Ui.Rule());

        // Pause row
        var pause = new Grid { Margin = new Thickness(0, 12, 0, 14), MinHeight = 32 };
        var pl = new TextBlock();
        pl.SetResourceReference(StyleProperty, "T.Body");
        _pauseLabel = pl;
        pl.VerticalAlignment = VerticalAlignment.Center;
        pl.FontWeight = FontWeights.SemiBold;
        pause.Children.Add(pl);
        _pauseRow.HorizontalAlignment = HorizontalAlignment.Right;
        foreach (var (key, span) in new (string, TimeSpan?)[] { ("fly.p30", TimeSpan.FromMinutes(30)), ("fly.p60", TimeSpan.FromHours(1)), ("fly.pInf", null) })
        {
            var b = new Button { Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 0, 10, 0), Height = 30 };
            b.SetResourceReference(StyleProperty, "Btn.Secondary");
            b.SetBinding(ContentProperty, new System.Windows.Data.Binding($"[{key}]") { Source = Loc.I });
            var s = span;
            b.Click += (_, _) => _e.Pause(s);
            _pauseRow.Children.Add(b);
        }
        pause.Children.Add(_pauseRow);
        _resume.SetResourceReference(StyleProperty, "Btn.Primary");
        _resume.HorizontalAlignment = HorizontalAlignment.Right;
        _resume.SetBinding(ContentProperty, new System.Windows.Data.Binding("[status.resume]") { Source = Loc.I });
        _resume.Click += (_, _) => _e.Resume();
        pause.Children.Add(_resume);
        root.Children.Add(pause);
        root.Children.Add(Ui.Rule());

        // Website blocking: the switch, and the list on demand
        var block = new Grid { Margin = new Thickness(0, 12, 0, 4) };
        var bl = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var bt = Ui.Text("fly.block", "T.Body");
        bt.FontWeight = FontWeights.SemiBold;
        bl.Children.Add(bt);
        _blockState.SetResourceReference(StyleProperty, "T.Faint");
        bl.Children.Add(_blockState);
        block.Children.Add(bl);
        _blockSw.SetResourceReference(StyleProperty, "Switch");
        _blockSw.HorizontalAlignment = HorizontalAlignment.Right;
        System.Windows.Automation.AutomationProperties.SetName(_blockSw, Loc.I["fly.block"]);
        _blockSw.Click += (_, _) =>
        {
            if (Blocker.S.ProtectionOn) { _blockSw.IsChecked = true; Ask(Loc.I["confirm.offAll"], () => Blocker.SetProtection(false)); }
            else Blocker.SetProtection(true);
        };
        block.Children.Add(_blockSw);
        root.Children.Add(block);
        _sitesBtn.SetResourceReference(StyleProperty, "Btn.Link");
        _sitesBtn.HorizontalAlignment = HorizontalAlignment.Left;
        _sitesBtn.Margin = new Thickness(-4, 0, 0, 6);
        _sitesBtn.Click += (_, _) => { _sitesOpen = !_sitesOpen; Refresh(); };
        root.Children.Add(_sitesBtn);
        _sitesScroll = new ScrollViewer { Content = _siteList, MaxHeight = 210, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 10), Focusable = false };
        root.Children.Add(_sitesScroll);
        root.Children.Add(Ui.Rule());

        // Footer
        var foot = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        var open = new Button();
        open.SetResourceReference(StyleProperty, "Btn.Primary");
        open.SetBinding(ContentProperty, new System.Windows.Data.Binding("[fly.open]") { Source = Loc.I });
        open.HorizontalAlignment = HorizontalAlignment.Left;
        open.Click += (_, _) => App.Me.ShowMain();
        var quit = new Button();
        quit.SetResourceReference(StyleProperty, "Btn.Danger");
        quit.SetBinding(ContentProperty, new System.Windows.Data.Binding("[fly.quit]") { Source = Loc.I });
        quit.HorizontalAlignment = HorizontalAlignment.Right;
        quit.Click += (_, _) => App.Me.Quit();
        foot.Children.Add(open);
        foot.Children.Add(quit);
        root.Children.Add(foot);

        Card.Child = root;

        _confirm.Closed += () => { _confirming = false; Card.Child = _root; Refresh(); Dispatcher.BeginInvoke(() => PlaceBottomRight(), System.Windows.Threading.DispatcherPriority.Loaded); };
        _e.Ticked += Refresh;
        Blocker.Changed += OnBlockChanged;
        Closed += (_, _) => { _e.Ticked -= Refresh; Blocker.Changed -= OnBlockChanged; };
        // Closing makes the widget lose focus; without this guard that second Close() throws and
        // "Open Respiro" never got to open the main window.
        Closing += (_, _) => _closing = true;
        Deactivated += (_, _) => { if (IsLoaded && !_closing && !Shots.Active) Close(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !_confirming) Close(); };
        Refresh();
    }

    public void ShowNearTray()
    {
        Left = -10000;
        Show();
        PlaceBottomRight();
        Activate();
    }

    /// <summary>The unlock sentence takes over the widget until it is typed or cancelled.</summary>
    public void Ask(string subject, Action onConfirm)
    {
        _confirming = true;
        Card.Child = new Border { Padding = new Thickness(20, 18, 20, 16), Child = _confirm };
        _confirm.Start(subject, onConfirm);
        Dispatcher.BeginInvoke(() => PlaceBottomRight(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // The list reorders on the next tick, after the clicked switch has slid.
    private void OnBlockChanged() { _holdSites = DateTime.Now.AddMilliseconds(190); Refresh(); }

    internal void OpenSitesForShots() { _sitesOpen = true; Refresh(); }

    private void RefreshBlock()
    {
        var L = Loc.I;
        var s = Blocker.S;
        bool on = s.ProtectionOn;
        _blockSw.IsChecked = on;
        _blockState.Text = $"{L[on ? "blk.stateOn" : "blk.stateOff"]} · {L.F("fly.blockCount", s.ActiveSites.Count())}";
        _sitesBtn.Content = L[_sitesOpen ? "fly.hideSites" : "fly.showSites"];
        _sitesScroll.Visibility = _sitesOpen ? Visibility.Visible : Visibility.Collapsed;
        if (!_sitesOpen) { _siteStamp = ""; return; }
        // The widget refreshes every second: rebuild the rows only when the list changed, so a click is never lost.
        string stamp = string.Join("|", s.Sites.Select(x => x.Key + (x.Enabled ? "+" : "-")));
        if (stamp == _siteStamp || DateTime.Now < _holdSites) return;
        _siteStamp = stamp;
        _siteList.Children.Clear();
        // On first, off below (stable order inside each group), as in Umbral.
        foreach (var site in s.Sites.OrderByDescending(x => x.Enabled))
        {
            var row = new DockPanel { MinHeight = 36, LastChildFill = true };
            var sw = new CheckBox { IsChecked = site.Enabled };
            sw.SetResourceReference(StyleProperty, "Switch");
            System.Windows.Automation.AutomationProperties.SetName(sw, site.Key);
            var st = site;
            sw.Click += (_, _) =>
            {
                bool want = sw.IsChecked == true;
                if (!want && Blocker.S.ProtectionOn) { sw.IsChecked = true; Ask(Loc.I.F("confirm.unblock", st.Key), () => Blocker.SetSiteEnabled(st, false)); }
                else Blocker.SetSiteEnabled(st, want);
            };
            DockPanel.SetDock(sw, Dock.Right);
            row.Children.Add(sw);
            var icon = SiteIcon.Create(site, 18);
            icon.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            string label = site.Path == null
                ? (string.IsNullOrWhiteSpace(site.Name) ? site.Domain : site.Name)
                : (string.IsNullOrWhiteSpace(site.Name) || site.Name == site.Domain ? site.Key : site.Name + " " + site.Path);
            var text = new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            text.SetResourceReference(TextBlock.ForegroundProperty, site.Enabled ? "B.Ink" : "B.InkFaint");
            row.Children.Add(text);
            _siteList.Children.Add(row);
        }
    }

    public void Refresh()
    {
        if (_confirming) return;
        RefreshBlock();
        var L = Loc.I;
        var next = _e.NextKind;
        _status.Text = _e.Status switch
        {
            EngineStatus.Paused => _e.PausedUntil is { } u ? L.F("status.paused", Fmt.Time(u)) : L["status.pausedIndef"],
            EngineStatus.Quiet => L.F("status.quiet", Fmt.Time(_e.QuietEndsAt())),
            EngineStatus.FullScreen => L["status.fullscreen"],
            EngineStatus.Away => L["status.away"],
            _ => L["status.running"],
        };
        _status.ToolTip = _status.Text;

        bool any = next is not null;
        _nextBlock.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        _allOff.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        if (next is { } nk)
        {
            _nextName.Text = L[$"rem.{nk}"];
            bool due = _e.IsDue(nk);
            bool waiting = due && _e.Status != EngineStatus.Running;
            _nextTime.Text = waiting ? L["today.waiting"] : due ? L["today.now"] : Fmt.Clock(_e.RemainingSec(nk));
            _nextTime.FontSize = due ? 26 : 34;
            _nextTime.SetResourceReference(TextBlock.ForegroundProperty, waiting ? "B.InkSoft" : due ? "B.Due" : "B.Ink");
        }

        foreach (var (k, (row, track, time, name)) in _lanes)
        {
            var on = _e.S.For(k).Enabled;
            row.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (!on) continue;
            name.Text = L[$"rem.{k}"];
            track.Progress = _e.Progress(k);
            bool due = _e.IsDue(k);
            track.State = due ? LaneState.Due : _e.IsSnoozed(k) ? LaneState.Snoozed : k == next ? LaneState.Next : LaneState.Quiet;
            time.Text = due ? (_e.Status != EngineStatus.Running ? L["today.waiting"] : L["today.now"]) : Fmt.Clock(_e.RemainingSec(k));
        }

        _focusLabel.Text = _e.Phase switch
        {
            FocusPhase.Focus => $"{L["focus.title"]} · {L["focus.running"]}",
            FocusPhase.Paused => $"{L["focus.title"]} · {L["focus.paused"]}",
            _ => $"{L["focus.title"]} · {L.F("focus.block", Math.Min(_e.BlockIndex, _e.S.Focus.BlocksUntilLong), _e.S.Focus.BlocksUntilLong)}",
        };
        _focusTime.Text = Fmt.Clock(_e.FocusRemaining.TotalSeconds);
        _focusBtn.Content = _e.Phase switch
        {
            FocusPhase.Focus => L["focus.pause"],
            FocusPhase.Paused => L["focus.resume"],
            _ => L["focus.start"],
        };

        bool paused = _e.IsPaused;
        _pauseLabel.Text = paused ? L["status.pausedIndef"] : L["fly.pauseFor"];
        _pauseRow.Visibility = paused ? Visibility.Collapsed : Visibility.Visible;
        _resume.Visibility = paused ? Visibility.Visible : Visibility.Collapsed;
    }
}
