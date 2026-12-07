using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Respiro.Block;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>
/// Website blocking (Umbral's Home and Sites, on one page): the switch with the real hosts lines,
/// the figures, adding sites, your domains, specific pages with the browser-extension guide, and defaults.
/// </summary>
public sealed class BlockPage : UserControl, IPage
{
    private readonly IConfirmHost _host;
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _title = new(), _sub = new(), _switchLabel = new(), _statSites = new(), _statSince = new(), _statSinceLabel = new(), _statBoot = new();
    private readonly CheckBox _main;
    private readonly StackPanel _hostLines = new();
    private readonly Button _more = new();
    private readonly TextBox _add = new();
    private readonly TextBlock _addError;
    private readonly StackPanel _custom = new(), _paths = new(), _defaults = new();
    private readonly FrameworkElement _listsAnchor;
    private readonly Border _umbralWarn;
    private readonly System.Windows.Shapes.Ellipse _extDot = new() { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _extState = new();
    private readonly Border _extGuide;
    private readonly Button _extGuideBtn = new(), _restore = new();
    private readonly TextBlock _extDir = new();
    private bool _extInstalled, _extGuideOpen, _syncing;
    private bool? _lastOn;
    private Site? _editing;
    private static bool? _umbralAutostarts;
    private string _stamp = "";
    // Search over the three lists, and sections that fold away (remembered between sessions).
    private readonly TextBox _search = new();
    private readonly Button _searchClear = new();
    private string _query = "";
    private sealed class Section
    {
        public required string Id;
        public required RotateTransform Chevron;
        public required TextBlock Count;
        public required Button Header;
        public Border? Panel;
    }
    private readonly Dictionary<string, Section> _sections = new();
    private readonly System.Windows.Threading.DispatcherTimer _settle = new() { Interval = TimeSpan.FromMilliseconds(190) };
    private DateTime _holdUntil;

    public BlockPage(IConfirmHost host)
    {
        _host = host;
        var root = new StackPanel { Margin = new Thickness(36, 2, 36, 32) };
        root.Children.Add(Ui.PageHeader("blk.title", "blk.sub"));

        // ----- hero: state + the real hosts lines, the switch alone in its own column
        var hero = new Grid();
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        var left = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        _title.SetResourceReference(StyleProperty, "T.Title");
        _title.FontSize = 22;
        left.Children.Add(_title);
        _sub.SetResourceReference(StyleProperty, "T.Soft");
        _sub.Margin = new Thickness(0, 4, 0, 0);
        left.Children.Add(_sub);

        var hosts = new Border { Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(14, 10, 14, 12), CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1) };
        hosts.SetResourceReference(Border.BackgroundProperty, "B.Sunken");
        hosts.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        var hostsStack = new StackPanel();
        var hostsHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        _more.SetResourceReference(StyleProperty, "Btn.Link");
        _more.Click += (_, _) =>
        {
            foreach (var s in _sections.Values) if (Collapsed.Remove(s.Id)) ApplyFold(s, animate: true);
            _listsAnchor!.BringIntoView(new Rect(0, 0, 10, 400));
        };
        DockPanel.SetDock(_more, Dock.Right);
        hostsHead.Children.Add(_more);
        var hostsLabel = new TextBlock { Text = "hosts", VerticalAlignment = VerticalAlignment.Center };
        hostsLabel.SetResourceReference(StyleProperty, "T.Head");
        hostsHead.Children.Add(hostsLabel);
        hostsStack.Children.Add(hostsHead);
        hostsStack.Children.Add(_hostLines);
        hosts.Child = hostsStack;
        left.Children.Add(hosts);
        hero.Children.Add(left);

        var switchCol = new Border { BorderThickness = new Thickness(1, 0, 0, 0) };
        switchCol.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        Grid.SetColumn(switchCol, 1);
        var switchStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        _main = new CheckBox { LayoutTransform = new ScaleTransform(1.6, 1.6), HorizontalAlignment = HorizontalAlignment.Center };
        _main.SetResourceReference(StyleProperty, "Switch");
        System.Windows.Automation.AutomationProperties.SetName(_main, Loc.I["blk.title"]);
        _main.Click += (_, _) => MainSwitch();
        switchStack.Children.Add(_main);
        _switchLabel.Margin = new Thickness(0, 14, 0, 0);
        _switchLabel.FontWeight = FontWeights.SemiBold;
        _switchLabel.HorizontalAlignment = HorizontalAlignment.Center;
        switchStack.Children.Add(_switchLabel);
        switchCol.Child = switchStack;
        hero.Children.Add(switchCol);
        var heroPanel = new Border { Child = hero, Margin = new Thickness(0, 0, 0, 12) };
        heroPanel.SetResourceReference(StyleProperty, "Panel");
        root.Children.Add(heroPanel);

        // ----- figures: one panel split by seams
        var stats = new Grid();
        for (int i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition());
        stats.Children.Add(Stat(_statSites, Ui.Text("blk.statSites", "T.Soft"), 0));
        stats.Children.Add(Stat(_statSince, _statSinceLabel, 1));
        stats.Children.Add(Stat(_statBoot, Ui.Text("blk.statBoot", "T.Soft"), 2));
        var statsPanel = new Border { Child = stats, Margin = new Thickness(0, 0, 0, 10) };
        statsPanel.SetResourceReference(StyleProperty, "Panel");
        root.Children.Add(statsPanel);
        var hint = Ui.Text("blk.hint", "T.Soft");
        hint.Margin = new Thickness(2, 0, 0, 16);
        root.Children.Add(hint);

        // Umbral running on its own too: they would fight over the same hosts section.
        _umbralWarn = new Border { Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 16), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed };
        _umbralWarn.SetResourceReference(Border.BackgroundProperty, "B.DueSoft");
        _umbralWarn.SetResourceReference(Border.BorderBrushProperty, "B.Due");
        var warnText = Ui.Text("blk.umbral", "T.Body");
        _umbralWarn.Child = warnText;
        root.Children.Add(_umbralWarn);

        // ----- add a site or a page
        var addRow = new Grid();
        addRow.ColumnDefinitions.Add(new ColumnDefinition());
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _add.SetResourceReference(StyleProperty, "Field");
        _add.SetBinding(TagProperty, new System.Windows.Data.Binding("[blk.addPh]") { Source = Loc.I });
        _add.SetResourceReference(Control.FontFamilyProperty, "F.Mono");
        System.Windows.Automation.AutomationProperties.SetName(_add, Loc.I["blk.addPh"]);
        _add.KeyDown += (_, e) => { if (e.Key == Key.Enter) { TryAdd(); e.Handled = true; } };
        _add.TextChanged += (_, _) => _addError!.Visibility = Visibility.Collapsed;
        addRow.Children.Add(_add);
        var addBtn = new Button { Margin = new Thickness(10, 0, 0, 0), Height = 36 };
        addBtn.SetResourceReference(StyleProperty, "Btn.Primary");
        addBtn.SetBinding(ContentProperty, new System.Windows.Data.Binding("[blk.add]") { Source = Loc.I });
        addBtn.Click += (_, _) => TryAdd();
        Grid.SetColumn(addBtn, 1);
        addRow.Children.Add(addBtn);
        root.Children.Add(addRow);
        _addError = new TextBlock { Margin = new Thickness(2, 8, 0, 0), Visibility = Visibility.Collapsed };
        _addError.SetResourceReference(StyleProperty, "T.Body");
        _addError.SetResourceReference(TextBlock.ForegroundProperty, "B.Due");
        root.Children.Add(_addError);

        // ----- search your list
        _listsAnchor = SearchRow();
        root.Children.Add(_listsAnchor);

        // ----- your domains
        root.Children.Add(SectionHead("blk.custom", "custom", null));
        root.Children.Add(Attach("custom", ListPanel(_custom)));

        // ----- specific pages + the browser extension
        _extGuideBtn.SetResourceReference(StyleProperty, "Btn.Link");
        _extGuideBtn.Click += (_, _) => { _extGuideOpen = !_extGuideOpen; RefreshExtension(); };
        root.Children.Add(SectionHead("blk.paths", "paths", _extGuideBtn));
        var pathsStack = new StackPanel();
        var extRow = new DockPanel { Margin = new Thickness(20, 12, 14, 12) };
        extRow.Children.Add(_extDot);
        _extState.Margin = new Thickness(12, 0, 0, 0);
        _extState.TextWrapping = TextWrapping.Wrap;
        _extState.SetResourceReference(StyleProperty, "T.Body");
        extRow.Children.Add(_extState);
        pathsStack.Children.Add(extRow);
        _extGuide = Guide();
        pathsStack.Children.Add(_extGuide);
        pathsStack.Children.Add(Ui.Rule());
        pathsStack.Children.Add(_paths);
        root.Children.Add(Attach("paths", ListPanel(pathsStack)));

        // ----- defaults
        _restore.SetResourceReference(StyleProperty, "Btn.Link");
        _restore.Click += (_, _) => Blocker.RestoreDefaults();
        root.Children.Add(SectionHead("blk.defaults", "defaults", _restore));
        root.Children.Add(Attach("defaults", ListPanel(_defaults)));

        _scroll = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        Content = _scroll;
        // After a change, wait for the clicked switch to finish sliding, then repaint (and reorder) the lists.
        _settle.Tick += (_, _) => { _settle.Stop(); _holdUntil = DateTime.MinValue; Refresh(); };
        Blocker.Changed += OnChanged;
        Unloaded += (_, _) => Blocker.Changed -= OnChanged;
        Loaded += (_, _) => { Blocker.Changed -= OnChanged; Blocker.Changed += OnChanged; Refresh(); };
        Refresh();
    }

    private void OnChanged()
    {
        _holdUntil = DateTime.Now.AddMilliseconds(190);
        _settle.Stop();
        _settle.Start();
    }

    // ---------- building blocks ----------

    private static FrameworkElement Stat(TextBlock value, TextBlock label, int col)
    {
        var b = new Border { BorderThickness = new Thickness(col == 0 ? 0 : 1, 0, 0, 0) };
        b.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        var sp = new StackPanel { Margin = new Thickness(col == 0 ? 20 : 22, 14, 20, 14) };
        value.SetResourceReference(StyleProperty, "T.Num");
        value.FontSize = 19;
        sp.Children.Add(value);
        label.Margin = new Thickness(0, 3, 0, 0);
        sp.Children.Add(label);
        b.Child = sp;
        Grid.SetColumn(b, col);
        return b;
    }

    /// <summary>A section title that folds its list away: chevron, name and count. Click (or Enter/Space) toggles it.</summary>
    private FrameworkElement SectionHead(string key, string id, Button? right)
    {
        var d = new DockPanel { Margin = new Thickness(0, 18, 0, 6), LastChildFill = false };
        if (right != null) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); }
        var rot = new RotateTransform(0);
        var chevron = new TextBlock
        {
            Text = "\uE70D", FontSize = 10, Width = 14, VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = rot,
        };
        chevron.SetResourceReference(TextBlock.FontFamilyProperty, "F.Icons");
        var title = Ui.Text(key, "T.Head");
        title.Margin = new Thickness(8, 0, 0, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        var count = new TextBlock { Margin = new Thickness(8, 0, 0, 0), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        count.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
        count.SetResourceReference(TextBlock.ForegroundProperty, "B.InkFaint");
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(chevron);
        content.Children.Add(title);
        content.Children.Add(count);
        var header = new Button { Content = content };
        header.SetResourceReference(StyleProperty, "Btn.Section");
        header.Click += (_, _) => Toggle(id);
        DockPanel.SetDock(header, Dock.Left);
        d.Children.Add(header);
        _sections[id] = new Section { Id = id, Chevron = rot, Count = count, Header = header };
        return d;
    }

    private Border Attach(string id, Border panel)
    {
        _sections[id].Panel = panel;
        ApplyFold(_sections[id], animate: false);
        return panel;
    }

    private static List<string> Collapsed => Blocker.S.Collapsed;

    private void Toggle(string id)
    {
        if (_query.Length > 0) return; // while searching every section stays open to show its matches
        if (Collapsed.Contains(id)) Collapsed.Remove(id); else Collapsed.Add(id);
        if (!Shots.Active) App.Me.SaveSettings();
        ApplyFold(_sections[id], animate: true);
    }

    private void ApplyFold(Section s, bool animate)
    {
        bool folded = Collapsed.Contains(s.Id) && _query.Length == 0;
        if (s.Panel != null) s.Panel.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        double angle = folded ? -90 : 0;
        if (animate && SystemParameters.ClientAreaAnimation)
            s.Chevron.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        else { s.Chevron.BeginAnimation(RotateTransform.AngleProperty, null); s.Chevron.Angle = angle; }
        s.Header.ToolTip = Loc.I[folded ? "blk.expand" : "blk.collapse"];
        System.Windows.Automation.AutomationProperties.SetName(s.Header, Loc.I[folded ? "blk.expand" : "blk.collapse"]);
    }

    /// <summary>A search field over your domains, specific pages and defaults (name or address).</summary>
    private FrameworkElement SearchRow()
    {
        var g = new Grid { Margin = new Thickness(0, 22, 0, 0) };
        _search.SetResourceReference(StyleProperty, "Field");
        _search.Padding = new Thickness(34, 0, 34, 0);
        _search.SetBinding(TagProperty, new System.Windows.Data.Binding("[blk.search]") { Source = Loc.I });
        System.Windows.Automation.AutomationProperties.SetName(_search, Loc.I["blk.search"]);
        _search.TextChanged += (_, _) =>
        {
            _query = _search.Text.Trim();
            _searchClear.Visibility = _query.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _editing = null;
            BuildLists();
            foreach (var s in _sections.Values) ApplyFold(s, animate: false);
        };
        _search.KeyDown += (_, e) => { if (e.Key == Key.Escape && _search.Text.Length > 0) { _search.Text = ""; e.Handled = true; } };
        g.Children.Add(_search);
        var glass = new TextBlock { Text = "\uE721", FontSize = 13, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
        glass.SetResourceReference(TextBlock.FontFamilyProperty, "F.Icons");
        glass.SetResourceReference(TextBlock.ForegroundProperty, "B.InkFaint");
        g.Children.Add(glass);
        _searchClear.Content = "\uE711";
        _searchClear.SetResourceReference(StyleProperty, "Btn.Icon");
        _searchClear.HorizontalAlignment = HorizontalAlignment.Right;
        _searchClear.Margin = new Thickness(0, 0, 3, 0);
        _searchClear.Visibility = Visibility.Collapsed;
        _searchClear.ToolTip = Loc.I["blk.clear"];
        System.Windows.Automation.AutomationProperties.SetName(_searchClear, Loc.I["blk.clear"]);
        _searchClear.Click += (_, _) => { _search.Text = ""; _search.Focus(); };
        g.Children.Add(_searchClear);
        return g;
    }

    private bool Matches(Site s) =>
        _query.Length == 0 ||
        s.Key.Contains(_query, StringComparison.OrdinalIgnoreCase) ||
        (!string.IsNullOrEmpty(s.Name) && s.Name.Contains(_query, StringComparison.OrdinalIgnoreCase));

    private static Border ListPanel(UIElement child)
    {
        var b = new Border { Child = child };
        b.SetResourceReference(StyleProperty, "Panel");
        return b;
    }

    private Border Guide()
    {
        var b = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 14, 20, 16), Visibility = Visibility.Collapsed };
        b.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        var sp = new StackPanel();
        sp.Children.Add(Ui.Text("ext.step1", "T.Body"));
        sp.Children.Add(CopyRow(new TextBlock { Text = "chrome://extensions" }, () => "chrome://extensions", false));
        var s2 = Ui.Text("ext.step2", "T.Body"); s2.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(s2);
        var s3 = Ui.Text("ext.step3", "T.Body"); s3.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(s3);
        sp.Children.Add(CopyRow(_extDir, () => BrowserExtension.Dir, true));
        var notes = Ui.Text("ext.notes", "T.Soft"); notes.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(notes);
        b.Child = sp;
        return b;
    }

    private FrameworkElement CopyRow(TextBlock text, Func<string> value, bool withFolder)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
        var copy = new Button();
        copy.SetResourceReference(StyleProperty, "Btn.Secondary");
        copy.SetBinding(ContentProperty, new System.Windows.Data.Binding("[ext.copy]") { Source = Loc.I });
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(value()); } catch { return; }
            copy.Content = Loc.I["ext.copied"];
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            t.Tick += (_, _) => { t.Stop(); copy.SetBinding(ContentProperty, new System.Windows.Data.Binding("[ext.copy]") { Source = Loc.I }); };
            t.Start();
        };
        buttons.Children.Add(copy);
        if (withFolder)
        {
            var open = new Button { Margin = new Thickness(6, 0, 0, 0) };
            open.SetResourceReference(StyleProperty, "Btn.Secondary");
            open.SetBinding(ContentProperty, new System.Windows.Data.Binding("[ext.openFolder]") { Source = Loc.I });
            open.Click += (_, _) =>
            {
                try
                {
                    BrowserExtension.EnsureFiles();
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + BrowserExtension.Dir + "\"");
                }
                catch { }
            };
            buttons.Children.Add(open);
        }
        DockPanel.SetDock(buttons, Dock.Right);
        row.Children.Add(buttons);
        var box = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(12, 8, 12, 8) };
        box.SetResourceReference(Border.BackgroundProperty, "B.Sunken");
        box.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        text.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
        text.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
        text.FontSize = 12.5;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        box.Child = text;
        row.Children.Add(box);
        return row;
    }

    // ---------- painting ----------

    public void Refresh()
    {
        var s = Blocker.S;
        var L = Loc.I;
        // The main window refreshes the page every second: repaint only when something shown changed,
        // so a click, the inline editor and the line animation are never interrupted.
        string stamp = $"{s.ProtectionOn}|{s.ProtectedSince}|{L.Spanish}|{App.Me.Settings.StartWithWindows}|{string.Join(",", Redirector.ActiveDomains)}|" +
                       string.Join("|", s.Sites.Select(x => x.Key + x.Name + (x.Enabled ? "+" : "-")));
        if (stamp == _stamp || DateTime.Now < _holdUntil) return;
        _stamp = stamp;
        _syncing = true;
        bool on = s.ProtectionOn;
        var active = s.ActiveSites.ToList();

        _main.IsChecked = on;
        _title.Text = L[on ? "blk.on" : "blk.off"];
        _sub.Text = on ? L.F("blk.onSub", active.Count) : L["blk.offSub"];
        _switchLabel.Text = L[on ? "blk.stateOn" : "blk.stateOff"];
        _switchLabel.SetResourceReference(TextBlock.ForegroundProperty, on ? "B.Ink" : "B.InkSoft");

        _statSites.Text = active.Count.ToString(L.Culture);
        _statSince.Text = on && s.ProtectedSince is DateTime since
            ? (since.Date == DateTime.Today ? since.ToString("HH:mm", L.Culture) : since.ToString("dd/MM HH:mm", L.Culture))
            : "—";
        _statSinceLabel.Text = L[on ? "blk.statSince" : "blk.statSinceNone"];
        _statSinceLabel.SetResourceReference(StyleProperty, "T.Soft");
        _statBoot.Text = L[App.Me.Settings.StartWithWindows ? "blk.stateOn" : "blk.stateOff"];

        BuildHostLines(active.Where(x => x.Path == null).ToList(), on);
        BuildLists();

        _umbralAutostarts ??= !Shots.Active && Autostart.UmbralAutostarts();
        _umbralWarn.Visibility = _umbralAutostarts == true ? Visibility.Visible : Visibility.Collapsed;
        _syncing = false;
    }

    private void BuildHostLines(List<Site> active, bool on)
    {
        bool animate = _lastOn.HasValue && _lastOn != on && SystemParameters.ClientAreaAnimation;
        _lastOn = on;
        _hostLines.Children.Clear();
        const int max = 6;
        int i = 0;
        foreach (var site in active.Take(max))
        {
            var line = new TextBlock { Margin = new Thickness(0, 1, 0, 1), FontSize = 12.5 };
            line.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
            var ip = new Run(Redirector.ActiveDomains.Contains(site.Domain) ? "127.0.0.1 " : "0.0.0.0   ");
            ip.SetResourceReference(TextElement.ForegroundProperty, "B.InkFaint");
            var dom = new Run(site.Domain);
            // The domain lights up green while it is blocked: the only colour on the panel.
            dom.SetResourceReference(TextElement.ForegroundProperty, on ? "B.SignalStrong" : "B.InkFaint");
            line.Inlines.Add(ip);
            line.Inlines.Add(dom);
            if (!on) line.TextDecorations = TextDecorations.Strikethrough;
            _hostLines.Children.Add(line);
            if (animate)
            {
                // Lines come in (or get struck through) one after another, along one axis.
                line.Opacity = 0;
                line.RenderTransform = new TranslateTransform(-6, 0);
                var delay = TimeSpan.FromMilliseconds(35 * i);
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                line.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)) { BeginTime = delay, EasingFunction = ease });
                line.RenderTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)) { BeginTime = delay, EasingFunction = ease });
            }
            i++;
        }
        if (active.Count == 0)
        {
            var none = new TextBlock { Text = "# —", FontSize = 12.5 };
            none.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
            none.SetResourceReference(TextBlock.ForegroundProperty, "B.InkFaint");
            _hostLines.Children.Add(none);
        }
        int rest = active.Count - max;
        _more.Content = rest > 0 ? Loc.I.F("blk.more", rest) : Loc.I["blk.editList"];
    }

    private void BuildLists()
    {
        var all = Blocker.S.Sites;
        var custom = all.Where(s => !s.BuiltIn && s.Path == null).OrderByDescending(s => s.Enabled).ToList();
        var builtIn = all.Where(s => s.BuiltIn && s.Path == null).OrderByDescending(s => s.Enabled).ToList();
        var paths = all.Where(s => s.Path != null).OrderByDescending(s => s.Enabled).ToList();
        var fCustom = custom.Where(Matches).ToList();
        var fPaths = paths.Where(Matches).ToList();
        var fDefaults = builtIn.Where(Matches).ToList();
        Fill(_custom, fCustom);
        Fill(_defaults, fDefaults);
        Fill(_paths, fPaths);
        if (fCustom.Count == 0) _custom.Children.Add(custom.Count == 0 ? Empty("blk.customEmpty") : NoMatch());
        if (fPaths.Count == 0) _paths.Children.Add(paths.Count == 0 ? Empty("blk.pathsEmpty") : NoMatch());
        if (fDefaults.Count == 0) _defaults.Children.Add(builtIn.Count == 0 ? Empty("blk.defaultsEmpty") : NoMatch());
        SetCount("custom", fCustom.Count, custom.Count);
        SetCount("paths", fPaths.Count, paths.Count);
        SetCount("defaults", fDefaults.Count, builtIn.Count);
        RefreshExtension();
        int missing = Blocker.MissingDefaults;
        _restore.Visibility = missing > 0 ? Visibility.Visible : Visibility.Collapsed;
        _restore.Content = Loc.I.F("blk.restore", missing);
    }

    private void SetCount(string id, int shown, int total)
    {
        if (!_sections.TryGetValue(id, out var s)) return;
        s.Count.Text = _query.Length > 0 ? Loc.I.F("blk.countOf", shown, total) : total.ToString(Loc.I.Culture);
    }

    private TextBlock NoMatch()
    {
        var t = new TextBlock { Text = Loc.I.F("blk.noMatch", _query), Margin = new Thickness(20, 16, 20, 16) };
        t.SetResourceReference(StyleProperty, "T.Soft");
        return t;
    }

    private static TextBlock Empty(string key)
    {
        var t = Ui.Text(key, "T.Soft");
        t.Margin = new Thickness(20, 16, 20, 16);
        return t;
    }

    private void Fill(StackPanel host, List<Site> sites)
    {
        host.Children.Clear();
        for (int i = 0; i < sites.Count; i++)
        {
            var site = sites[i];
            var row = new Grid { Margin = new Thickness(20, 0, 14, 0), MinHeight = 52 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = SiteIcon.Create(site);
            icon.Margin = new Thickness(0, 0, 14, 0);
            row.Children.Add(icon);

            if (_editing == site)
            {
                var editor = Editor(site);
                Grid.SetColumn(editor, 1);
                Grid.SetColumnSpan(editor, 4);
                row.Children.Add(editor);
            }
            else
            {
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) };
                Grid.SetColumn(text, 1);
                bool hasName = !string.IsNullOrWhiteSpace(site.Name) && !site.Name.Equals(site.Domain, StringComparison.OrdinalIgnoreCase);
                if (hasName)
                {
                    var name = new TextBlock { Text = site.Name, FontSize = 13.5, FontWeight = FontWeights.SemiBold };
                    name.SetResourceReference(TextBlock.ForegroundProperty, site.Enabled ? "B.Ink" : "B.InkFaint");
                    text.Children.Add(name);
                }
                var dom = new TextBlock { Text = site.Key, FontSize = 12.5, Margin = new Thickness(0, hasName ? 2 : 0, 0, 0) };
                dom.SetResourceReference(TextBlock.FontFamilyProperty, "F.Mono");
                dom.SetResourceReference(TextBlock.ForegroundProperty, hasName ? "B.InkSoft" : (site.Enabled ? "B.Ink" : "B.InkFaint"));
                text.Children.Add(dom);
                row.Children.Add(text);

                var sw = new CheckBox { IsChecked = site.Enabled, Margin = new Thickness(14, 0, 6, 0) };
                sw.SetResourceReference(StyleProperty, "Switch");
                System.Windows.Automation.AutomationProperties.SetName(sw, site.Key);
                sw.Click += (_, _) => SiteSwitch(site, sw);
                Grid.SetColumn(sw, 2);
                row.Children.Add(sw);

                var edit = new Button { Content = "", Margin = new Thickness(14, 0, 0, 0), ToolTip = Loc.I["blk.edit"] };
                edit.SetResourceReference(StyleProperty, "Btn.Icon");
                System.Windows.Automation.AutomationProperties.SetName(edit, Loc.I["blk.edit"] + " " + site.Key);
                edit.Click += (_, _) => { _editing = site; BuildLists(); };
                Grid.SetColumn(edit, 3);
                row.Children.Add(edit);

                // Remove sits apart from the switch so it isn't pressed by mistake; it turns pink on hover.
                var rm = new Button { Content = "", Margin = new Thickness(4, 0, 0, 0), ToolTip = Loc.I["blk.remove"] };
                rm.SetResourceReference(StyleProperty, "Btn.Icon");
                System.Windows.Automation.AutomationProperties.SetName(rm, Loc.I["blk.remove"] + " " + site.Key);
                rm.MouseEnter += (_, _) => rm.SetResourceReference(ForegroundProperty, "B.Due");
                rm.MouseLeave += (_, _) => rm.SetResourceReference(ForegroundProperty, "B.InkSoft");
                rm.Click += (_, _) => RemoveSite(site);
                Grid.SetColumn(rm, 4);
                row.Children.Add(rm);
            }

            if (i > 0)
            {
                var seam = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-20, 0, -14, 0) };
                seam.SetResourceReference(Border.BackgroundProperty, "B.Line");
                Grid.SetColumnSpan(seam, 5);
                row.Children.Add(seam);
            }
            host.Children.Add(row);
        }
    }

    // Inline editor: name and domain, save or cancel.
    private FrameworkElement Editor(Site site)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 10, 0, 10) };
        var line = new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        bool hasName = !string.IsNullOrWhiteSpace(site.Name) && !site.Name.Equals(site.Domain, StringComparison.OrdinalIgnoreCase);
        var nameBox = new TextBox { Text = hasName ? site.Name : "", Tag = Loc.I["blk.namePh"] };
        nameBox.SetResourceReference(StyleProperty, "Field");
        var domBox = new TextBox { Text = site.Key, Tag = Loc.I["blk.domainPh"], Margin = new Thickness(10, 0, 0, 0) };
        domBox.SetResourceReference(StyleProperty, "Field");
        domBox.SetResourceReference(Control.FontFamilyProperty, "F.Mono");
        System.Windows.Automation.AutomationProperties.SetName(nameBox, Loc.I["blk.namePh"]);
        System.Windows.Automation.AutomationProperties.SetName(domBox, Loc.I["blk.domainPh"]);
        Grid.SetColumn(domBox, 1);
        line.Children.Add(nameBox);
        line.Children.Add(domBox);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0) };
        var save = new Button { Content = Loc.I["blk.save"], Height = 36 };
        save.SetResourceReference(StyleProperty, "Btn.Primary");
        var cancel = new Button { Content = Loc.I["blk.cancel"], Margin = new Thickness(6, 0, 0, 0), Height = 36 };
        cancel.SetResourceReference(StyleProperty, "Btn.Ghost");
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        Grid.SetColumn(buttons, 2);
        line.Children.Add(buttons);
        panel.Children.Add(line);

        var error = new TextBlock { Margin = new Thickness(2, 8, 0, 0), Visibility = Visibility.Collapsed };
        error.SetResourceReference(StyleProperty, "T.Body");
        error.SetResourceReference(TextBlock.ForegroundProperty, "B.Due");
        panel.Children.Add(error);

        void Fail(string key) { error.Text = Loc.I[key]; error.Visibility = Visibility.Visible; }
        void Close() { _editing = null; BuildLists(); }
        void Submit()
        {
            if (!HostsBlocker.TryParseRule(domBox.Text, out var d, out var p)) { Fail("blk.invalid"); return; }
            var key = p == null ? d : d + p;
            if (Blocker.S.Sites.Any(x => x != site && x.Key.Equals(key, StringComparison.OrdinalIgnoreCase))) { Fail("blk.exists"); return; }
            var newName = nameBox.Text;
            bool changes = !key.Equals(site.Key, StringComparison.OrdinalIgnoreCase);
            // Changing the domain of a blocked site stops blocking the old one: that asks for the sentence.
            if (changes && Blocker.S.ProtectionOn && site.Enabled)
            {
                var old = site.Key;
                _host.Ask(Loc.I.F("confirm.change", old, key), () => { _editing = null; Blocker.UpdateSite(site, newName, key); });
                return;
            }
            _editing = null;
            if (Blocker.UpdateSite(site, newName, key) is { } err) { _editing = site; Fail(err); }
        }
        save.Click += (_, _) => Submit();
        cancel.Click += (_, _) => Close();
        foreach (var box in new[] { nameBox, domBox })
        {
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { Submit(); e.Handled = true; }
                else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
            };
            box.TextChanged += (_, _) => error.Visibility = Visibility.Collapsed;
        }
        Dispatcher.BeginInvoke(() => { nameBox.Focus(); nameBox.SelectAll(); }, System.Windows.Threading.DispatcherPriority.Input);
        return panel;
    }

    private void RefreshExtension()
    {
        var browsers = Shots.Active ? new List<BrowserExtension.BrowserStatus> { new("Chrome", "chrome://extensions", false) } : BrowserExtension.Detect();
        var with = browsers.Where(b => b.Installed).Select(b => b.Name).ToList();
        _extInstalled = with.Count > 0;
        bool needed = Blocker.S.PathRules.Any(x => x.Enabled);
        if (browsers.Count == 0)
        {
            _extState.Text = Loc.I["ext.noBrowser"];
            _extDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.InkFaint");
        }
        else if (_extInstalled)
        {
            _extState.Text = Loc.I.F("ext.activeIn", string.Join(", ", with));
            _extDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.Signal");
        }
        else
        {
            _extState.Text = Loc.I[needed ? "ext.missing" : "ext.missingIdle"];
            _extDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, needed ? "B.Due" : "B.InkFaint");
        }
        _extDir.Text = BrowserExtension.Dir;
        _extGuide.Visibility = _extGuideOpen ? Visibility.Visible : Visibility.Collapsed;
        _extGuideBtn.Content = Loc.I[_extGuideOpen ? "ext.hide" : (_extInstalled ? "ext.other" : "ext.howTo")];
    }

    // ---------- actions ----------

    private void MainSwitch()
    {
        if (_syncing) return;
        if (Blocker.S.ProtectionOn)
        {
            _main.IsChecked = true; // stays on until the sentence is typed
            _host.Ask(Loc.I["confirm.offAll"], () => Blocker.SetProtection(false));
        }
        else Blocker.SetProtection(true);
    }

    private void SiteSwitch(Site site, CheckBox sw)
    {
        bool wantOn = sw.IsChecked == true;
        if (!wantOn && Blocker.S.ProtectionOn)
        {
            sw.IsChecked = true;
            _host.Ask(Loc.I.F("confirm.unblock", site.Key), () => Blocker.SetSiteEnabled(site, false));
        }
        else Blocker.SetSiteEnabled(site, wantOn);
    }

    private void RemoveSite(Site site)
    {
        if (Blocker.S.ProtectionOn && site.Enabled)
            _host.Ask(Loc.I.F("confirm.removeSite", site.Key), () => Blocker.RemoveSite(site));
        else Blocker.RemoveSite(site);
    }

    private void TryAdd()
    {
        if (string.IsNullOrWhiteSpace(_add.Text)) { _add.Focus(); return; }
        if (!HostsBlocker.TryParseRule(_add.Text, out var domain, out var path)) { ShowAddError("blk.invalid"); return; }
        // A specific page without the extension would block nothing: open the guide.
        if (path != null && !_extInstalled) _extGuideOpen = true;
        if (!Blocker.AddSite(domain, path)) { ShowAddError("blk.exists"); return; }
        _add.Text = "";
        _add.Focus();
    }

    private void ShowAddError(string key)
    {
        _addError.Text = Loc.I[key];
        _addError.Visibility = Visibility.Visible;
    }

    /// <summary>For screenshots: open the inline editor or the extension guide.</summary>
    internal void DemoSearch(string query, bool foldDefaults)
    {
        if (foldDefaults && !Collapsed.Contains("defaults")) Collapsed.Add("defaults");
        if (!foldDefaults) Collapsed.Remove("defaults");
        _search.Text = query;
        foreach (var s in _sections.Values) ApplyFold(s, animate: false);
    }

    internal void Demo(string? editDomain, bool guide)
    {
        _editing = editDomain == null ? null : Blocker.S.Sites.FirstOrDefault(x => x.Domain == editDomain);
        _extGuideOpen = guide;
        BuildLists();
    }
}
