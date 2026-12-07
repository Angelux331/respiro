using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Respiro.Block;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>
/// The one settings page for the whole app: appearance, system, reminders, website blocking
/// (the optional redirect) and data. Umbral's settings live here too.
/// </summary>
public sealed class SettingsPage : UserControl, IPage
{
    private readonly Engine _e;
    private readonly TextBlock _version;
    private readonly TextBlock _redirectState = new(), _redirectError, _redirectWarn;
    private readonly TextBox _redirectBox = new();
    private readonly Button _redirectRemove = new();
    private readonly CheckBox _boot;

    public SettingsPage(Engine engine)
    {
        _e = engine;
        var s = engine.S;
        var app = App.Me;
        var root = new StackPanel { Margin = new Thickness(36, 2, 36, 32) };
        root.Children.Add(Ui.PageHeader("set.title", null));

        // Appearance
        var look = new StackPanel();
        look.Children.Add(Ui.Text("set.appearance", "T.H2"));
        look.Children.Add(Ui.Row("set.theme", null, Ui.Segmented(
            new[] { (ThemeChoice.System, "theme.System"), (ThemeChoice.Light, "theme.Light"), (ThemeChoice.Dark, "theme.Dark") },
            s.Theme, v => app.SetTheme(v))));
        look.Children.Add(Ui.Rule());
        look.Children.Add(Ui.Row("set.lang", null, Ui.Segmented(
            new[] { (LangChoice.System, "lang.System"), (LangChoice.Es, "lang.Es"), (LangChoice.En, "lang.En") },
            s.Language, v => app.SetLanguage(v))));
        look.Children.Add(Ui.Rule());
        look.Children.Add(Ui.Row("set.accent", "set.accent.d", Ui.Segmented(
            new[] { (AccentChoice.Boreal, "accent.Boreal"), (AccentChoice.System, "accent.System"), (AccentChoice.Custom, "accent.Custom") },
            s.Accent, v => { app.SetAccent(v); RefreshAccent(); })));
        look.Children.Add(AccentDetails());
        root.Children.Add(Ui.Panel(look));

        // System (shared by reminders and blocking)
        var sys = new StackPanel();
        sys.Children.Add(Ui.Text("set.system", "T.H2"));
        _boot = Ui.Switch(s.StartWithWindows, on => app.SetStartWithWindows(on));
        sys.Children.Add(Ui.Row("set.autostart", "set.autostart.d", _boot));
        sys.Children.Add(Ui.Rule());
        sys.Children.Add(Ui.Row("set.tray", "set.tray.d", Ui.Switch(s.CloseToTray, on => { s.CloseToTray = on; Save(); })));
        root.Children.Add(Ui.Panel(sys));

        // Reminders: when to remind
        var beh = new StackPanel();
        beh.Children.Add(Ui.Text("set.behaviour", "T.H2"));
        var idleStep = new Stepper { Min = 2, Max = 30, Step = 1, UnitKey = "unit.min" };
        idleStep.Value = s.IdleMinutes;
        idleStep.IsEnabled = s.IdleResets;
        idleStep.ValueChanged += v => { s.IdleMinutes = v; Save(); };
        var idleCtl = new StackPanel { Orientation = Orientation.Horizontal };
        idleCtl.Children.Add(idleStep);
        var idleSw = Ui.Switch(s.IdleResets, on => { s.IdleResets = on; idleStep.IsEnabled = on; Save(); });
        idleSw.Margin = new Thickness(16, 0, 0, 0);
        idleCtl.Children.Add(idleSw);
        beh.Children.Add(Ui.Row("set.idle", "set.idle.d", idleCtl));
        beh.Children.Add(Ui.Rule());
        beh.Children.Add(Ui.Row("set.fullscreen", "set.fullscreen.d", Ui.Switch(s.RespectFullScreen, on => { s.RespectFullScreen = on; Save(); })));
        beh.Children.Add(Ui.Rule());

        var from = new Stepper { IsTime = true, Min = 0, Max = 1439, Step = 30 };
        from.Value = s.QuietFromMin;
        from.ValueChanged += v => { s.QuietFromMin = v; Save(); };
        var to = new Stepper { IsTime = true, Min = 0, Max = 1439, Step = 30 };
        to.Value = s.QuietToMin;
        to.ValueChanged += v => { s.QuietToMin = v; Save(); };
        var times = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        times.Children.Add(Ui.Field("set.from", from));
        times.Children.Add(Ui.Field("set.to", to));
        times.IsEnabled = s.QuietHoursEnabled;
        times.Opacity = s.QuietHoursEnabled ? 1 : 0.45;
        beh.Children.Add(Ui.Row("set.quiet", "set.quiet.d", Ui.Switch(s.QuietHoursEnabled, on =>
        {
            s.QuietHoursEnabled = on;
            times.IsEnabled = on;
            times.Opacity = on ? 1 : 0.45;
            Save();
        })));
        times.Margin = new Thickness(0, -2, 0, 14);
        beh.Children.Add(times);
        beh.Children.Add(Ui.Rule());
        beh.Children.Add(Ui.Row("set.sound", "set.sound.d", Ui.Switch(s.Sound, on => { s.Sound = on; Save(); if (on) Chime.Play(); })));
        beh.Children.Add(Ui.Rule());
        beh.Children.Add(Ui.Row("set.strict", "set.strict.d", Ui.Switch(s.Strict, on => { s.Strict = on; Save(); })));
        root.Children.Add(Ui.Panel(beh));

        // Website blocking: the optional, universal redirect
        var blk = new StackPanel();
        blk.Children.Add(Ui.Text("set.blocking", "T.H2"));
        var redTitle = Ui.Text("red.title", "T.Body");
        redTitle.FontWeight = FontWeights.SemiBold;
        redTitle.Margin = new Thickness(0, 12, 0, 0);
        blk.Children.Add(redTitle);
        _redirectState.SetResourceReference(StyleProperty, "T.Body");
        _redirectState.Margin = new Thickness(0, 3, 0, 0);
        _redirectState.TextTrimming = TextTrimming.CharacterEllipsis;
        blk.Children.Add(_redirectState);
        var help = Ui.Text("red.help", "T.Soft");
        help.FontSize = 12.5;
        help.Margin = new Thickness(0, 6, 0, 0);
        help.MaxWidth = 640;
        help.HorizontalAlignment = HorizontalAlignment.Left;
        blk.Children.Add(help);

        var row = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _redirectBox.SetResourceReference(StyleProperty, "Field");
        _redirectBox.SetResourceReference(Control.FontFamilyProperty, "F.Mono");
        _redirectBox.SetBinding(TagProperty, new System.Windows.Data.Binding("[red.ph]") { Source = Loc.I });
        System.Windows.Automation.AutomationProperties.SetName(_redirectBox, Loc.I["red.title"]);
        _redirectBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { SubmitRedirect(); e.Handled = true; } };
        _redirectBox.TextChanged += (_, _) => _redirectError!.Visibility = Visibility.Collapsed;
        row.Children.Add(_redirectBox);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0) };
        var save = new Button { Height = 36 };
        save.SetResourceReference(StyleProperty, "Btn.Primary");
        save.SetBinding(ContentProperty, new System.Windows.Data.Binding("[red.save]") { Source = Loc.I });
        save.Click += (_, _) => SubmitRedirect();
        buttons.Children.Add(save);
        _redirectRemove.Margin = new Thickness(6, 0, 0, 0);
        _redirectRemove.Height = 36;
        _redirectRemove.SetResourceReference(StyleProperty, "Btn.Ghost");
        _redirectRemove.SetBinding(ContentProperty, new System.Windows.Data.Binding("[red.remove]") { Source = Loc.I });
        _redirectRemove.Click += (_, _) => { _redirectBox.Text = ""; Blocker.SetRedirect(null); };
        buttons.Children.Add(_redirectRemove);
        Grid.SetColumn(buttons, 1);
        row.Children.Add(buttons);
        blk.Children.Add(row);

        _redirectError = Ui.Text("red.invalid", "T.Body");
        _redirectError.SetResourceReference(TextBlock.ForegroundProperty, "B.Due");
        _redirectError.Margin = new Thickness(2, 8, 0, 0);
        _redirectError.Visibility = Visibility.Collapsed;
        blk.Children.Add(_redirectError);
        _redirectWarn = Ui.Text("red.portBusy", "T.Body");
        _redirectWarn.SetResourceReference(TextBlock.ForegroundProperty, "B.Due");
        _redirectWarn.Margin = new Thickness(2, 8, 0, 0);
        _redirectWarn.Visibility = Visibility.Collapsed;
        blk.Children.Add(_redirectWarn);
        blk.Children.Add(new Border { Height = 14 });
        blk.Children.Add(Ui.Rule());
        var about = Ui.Text("set.blocking.about", "T.Soft");
        about.FontSize = 12.5;
        about.Margin = new Thickness(0, 12, 0, 2);
        blk.Children.Add(about);
        root.Children.Add(Ui.Panel(blk));

        // Data
        var data = new StackPanel();
        data.Children.Add(Ui.Text("set.data", "T.H2"));
        var open = new Button();
        open.SetResourceReference(StyleProperty, "Btn.Secondary");
        open.SetBinding(ContentProperty, new System.Windows.Data.Binding("[set.openData]") { Source = Loc.I });
        open.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(Settings.DataDir);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Settings.DataDir}\"") { UseShellExecute = true });
            }
            catch { }
        };
        data.Children.Add(Ui.Row("set.data.d", null, open));
        _version = new TextBlock();
        _version.SetResourceReference(StyleProperty, "T.Faint");
        data.Children.Add(_version);
        root.Children.Add(Ui.Panel(data));

        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        Blocker.Changed += Refresh;
        Unloaded += (_, _) => Blocker.Changed -= Refresh;
        Loaded += (_, _) => { Blocker.Changed -= Refresh; Blocker.Changed += Refresh; };
        Refresh();
    }

    private void Save() => App.Me.SaveSettings();

    // ---------- colour of the light ----------

    private static readonly string[] Swatches =
    {
        "#3DF5B0", "#38C8FF", "#4F8CFF", "#7C5CFF", "#C084FC", "#FF5C8A", "#FF7A45", "#F5B82E", "#A3E635", "#2DD4BF",
    };

    private readonly StackPanel _customRow = new() { Margin = new Thickness(0, 0, 0, 12) };
    private readonly WrapPanel _swatches = new();
    private readonly TextBox _hex = new();
    private readonly TextBlock _systemNote = new(), _hexError = new();
    private readonly Border _sample = new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };

    private FrameworkElement AccentDetails()
    {
        var box = new StackPanel();
        // Windows accent: a sample of the colour and where it comes from.
        var sys = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        _sample.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        sys.Children.Add(_sample);
        _systemNote.SetResourceReference(StyleProperty, "T.Soft");
        _systemNote.FontSize = 12.5;
        _systemNote.VerticalAlignment = VerticalAlignment.Center;
        _systemNote.TextWrapping = TextWrapping.Wrap;
        _systemNote.MaxWidth = 560;
        sys.Children.Add(_systemNote);
        box.Children.Add(sys);

        // Custom: ten swatches and a code field.
        var line = new WrapPanel();
        foreach (var hex in Swatches)
        {
            var color = Theme.TryParse(hex)!.Value;
            var b = new Button { Width = 30, Height = 30, Margin = new Thickness(0, 0, 8, 8), Tag = hex, ToolTip = hex, Cursor = System.Windows.Input.Cursors.Hand };
            b.Template = SwatchTemplate();
            b.Background = new SolidColorBrush(color);
            System.Windows.Automation.AutomationProperties.SetName(b, hex);
            b.Click += (_, _) => { _hex.Text = hex; App.Me.SetAccent(AccentChoice.Custom, hex); RefreshAccent(); };
            _swatches.Children.Add(b);
        }
        line.Children.Add(_swatches);
        var hexBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 8), VerticalAlignment = VerticalAlignment.Top };
        var lbl = Ui.Text("set.accent.hex", "T.Soft");
        lbl.VerticalAlignment = VerticalAlignment.Center;
        lbl.Margin = new Thickness(0, 0, 8, 0);
        hexBox.Children.Add(lbl);
        _hex.SetResourceReference(StyleProperty, "Field");
        _hex.SetResourceReference(Control.FontFamilyProperty, "F.Mono");
        _hex.Width = 110;
        _hex.MinHeight = 30;
        _hex.MaxLength = 7;
        System.Windows.Automation.AutomationProperties.SetName(_hex, Loc.I["set.accent.hex"]);
        _hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) { CommitHex(); e.Handled = true; } };
        _hex.LostKeyboardFocus += (_, _) => CommitHex();
        hexBox.Children.Add(_hex);
        line.Children.Add(hexBox);
        _customRow.Children.Add(line);
        _hexError.SetResourceReference(StyleProperty, "T.Body");
        _hexError.SetResourceReference(TextBlock.ForegroundProperty, "B.Due");
        _hexError.Visibility = Visibility.Collapsed;
        _hexError.Text = Loc.I["set.accent.bad"];
        _customRow.Children.Add(_hexError);
        box.Children.Add(_customRow);
        _hex.Text = App.Me.Settings.CustomAccent;
        Theme.Changed += RefreshAccent;
        Unloaded += (_, _) => Theme.Changed -= RefreshAccent;
        RefreshAccent();
        return box;
    }

    private void CommitHex()
    {
        if (Theme.TryParse(_hex.Text) is { } c)
        {
            _hexError.Visibility = Visibility.Collapsed;
            var hex = Theme.ToHex(c);
            if (hex != App.Me.Settings.CustomAccent || App.Me.Settings.Accent != AccentChoice.Custom) App.Me.SetAccent(AccentChoice.Custom, hex);
            _hex.Text = hex;
            RefreshAccent();
        }
        else if (_hex.Text.Trim().Length > 0) _hexError.Visibility = Visibility.Visible;
    }

    private void RefreshAccent()
    {
        var s = App.Me.Settings;
        bool system = s.Accent == AccentChoice.System, custom = s.Accent == AccentChoice.Custom;
        ((FrameworkElement)_systemNote.Parent).Visibility = system ? Visibility.Visible : Visibility.Collapsed;
        _customRow.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        var win = SystemTheme.AccentColor();
        _sample.Background = win is { } wc ? new SolidColorBrush(wc) : Brushes.Transparent;
        _systemNote.Text = Loc.I[win is null ? "set.accent.none" : "set.accent.system"];
        foreach (Button b in _swatches.Children)
            b.BorderThickness = new Thickness(custom && string.Equals((string)b.Tag, s.CustomAccent, StringComparison.OrdinalIgnoreCase) ? 2 : 0);
    }

    /// <summary>A round colour chip; a 2 px ink ring marks the chosen one.</summary>
    private static ControlTemplate SwatchTemplate()
    {
        var t = new ControlTemplate(typeof(Button));
        var outer = new FrameworkElementFactory(typeof(Border));
        outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(15));
        outer.SetResourceReference(Border.BorderBrushProperty, "B.Ink");
        outer.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        outer.SetValue(Border.PaddingProperty, new Thickness(3));
        var inner = new FrameworkElementFactory(typeof(Border));
        inner.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        inner.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        outer.AppendChild(inner);
        t.VisualTree = outer;
        return t;
    }

    private void SubmitRedirect()
    {
        if (!Redirector.TryNormalizeTarget(_redirectBox.Text, Blocker.S, out var url))
        {
            _redirectError.Visibility = Visibility.Visible;
            return;
        }
        Keyboard.ClearFocus();
        Blocker.SetRedirect(url);
    }

    public void Refresh()
    {
        var v = typeof(SettingsPage).Assembly.GetName().Version;
        _version.Text = Loc.I.F("set.version", v is null ? "1.0" : $"{v.Major}.{v.Minor}.{v.Build}");

        var url = Blocker.S.RedirectUrl;
        bool has = !string.IsNullOrEmpty(url);
        if (!_redirectBox.IsKeyboardFocused) _redirectBox.Text = has ? Uri.UnescapeDataString(url!) : "";
        _redirectRemove.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        _redirectState.Text = has
            ? Loc.I.F("red.stateOn", Uri.UnescapeDataString(url!.Replace("https://", "")).TrimEnd('/'))
            : Loc.I["red.stateOff"];
        _redirectState.SetResourceReference(TextBlock.ForegroundProperty, has ? "B.SignalStrong" : "B.InkSoft");
        _redirectWarn.Visibility = Redirector.PortBusy ? Visibility.Visible : Visibility.Collapsed;
        _boot.IsChecked = App.Me.Settings.StartWithWindows;
    }
}
