using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Respiro.Block;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>
/// Verification mode: `Respiro.exe --shot &lt;folder&gt;` renders every screen in both themes (and in
/// English) from synthetic demo data into PNGs, using a throwaway data folder, then exits.
/// </summary>
public static class Shots
{
    public static bool Active { get; private set; }
    private const double Scale = 1.25;

    public static async void Run(App app, string dir)
    {
        Active = true;
        dir = Path.GetFullPath(dir);
        Directory.CreateDirectory(dir);
        string log = Path.Combine(dir, "shots.log");
        try
        {
            Settings.DataDir = Path.Combine(Path.GetTempPath(), "Respiro-shots-" + Guid.NewGuid().ToString("N")[..8]);
            var s = new Settings();
            var stats = Demo.Stats();
            var e = new Engine(s, stats) { Frozen = true };
            app.Settings = s; app.Stats = stats; app.Engine = e;
            Demo.SeedEngine(e);
            // Website blocking with demo data; DryRun keeps the hosts file, certificates and extension untouched.
            Blocker.DryRun = true;
            Blocker.Init(s, sync: false);
            Demo.SeedBlock(s.Block);

            foreach (var (lang, themes) in new[] { (LangChoice.Es, new[] { ThemeChoice.Light, ThemeChoice.Dark }), (LangChoice.En, new[] { ThemeChoice.Light, ThemeChoice.Dark }) })
            {
                Loc.I.Apply(lang);
                foreach (var th in themes)
                {
                    Theme.Apply(th);
                    string tag = $"{(lang == LangChoice.Es ? "es" : "en")}-{(th == ThemeChoice.Light ? "light" : "dark")}";
                    await ShootMain(e, dir, tag);
                    await ShootFlyout(e, dir, tag);
                    await ShootBreaks(e, dir, tag);
                }
            }

            // States worth seeing: paused, a reminder waiting behind a full-screen app, one snoozed, all off.
            Loc.I.Apply(LangChoice.Es);
            foreach (var th in new[] { ThemeChoice.Light, ThemeChoice.Dark })
            {
                Theme.Apply(th);
                string tag = th == ThemeChoice.Light ? "light" : "dark";
                Demo.SeedEngine(e);
                e.Seed(ReminderKind.Water, 62 * 60);
                e.SeedStatus(false, true, false);
                s.Posture.Enabled = true;
                e.Seed(ReminderKind.Posture, 12 * 60);
                e.SnoozeBreak(new BreakRequest { Kind = BreakKind.Eyes, Covers = new[] { ReminderKind.Eyes } });
                e.SeedFocus(FocusPhase.Paused, TimeSpan.FromMinutes(9), 3);
                s.Block.ProtectionOn = false;
                await ShootMain(e, dir, $"states-{tag}", onlyToday: true);
                var wb = new MainWindow(e) { Left = -20000, Top = 0, Width = 1000, Height = 820, ShowActivated = false };
                wb.Show();
                wb.Navigate("block");
                await Settle();
                Save(wb, Path.Combine(dir, $"states-{tag}-block-off.png"), null);
                wb.Close();
                s.Block.ProtectionOn = true;
                e.Pause(TimeSpan.FromMinutes(42));
                await ShootFlyout(e, dir, $"states-{tag}");
                e.Resume();
                s.Posture.Enabled = false;

                foreach (var k in Engine.Kinds) s.For(k).Enabled = false;
                var empty = new StatsStore();
                var e2 = new Engine(s, empty) { Frozen = true };
                await ShootMain(e2, dir, $"empty-{tag}", onlyToday: true);
                s.Eyes.Enabled = s.Stretch.Enabled = s.Water.Enabled = true;
            }
            // Colour of the light: a custom violet and the Windows accent, in both themes.
            Loc.I.Apply(LangChoice.Es);
            Demo.SeedEngine(e);
            foreach (var (mode, hex, name) in new[] { (AccentChoice.Custom, "#7C5CFF", "custom"), (AccentChoice.System, "", "system") })
            {
                s.Accent = mode; s.CustomAccent = hex.Length > 0 ? hex : s.CustomAccent;
                Theme.SetAccent(s.Accent, s.CustomAccent, apply: false);
                foreach (var th in new[] { ThemeChoice.Light, ThemeChoice.Dark })
                {
                    Theme.Apply(th);
                    string tag = $"accent-{name}-{(th == ThemeChoice.Light ? "light" : "dark")}";
                    var wa = new MainWindow(e) { Left = -20000, Top = 0, Width = 1000, Height = 820, ShowActivated = false };
                    wa.Show();
                    foreach (var page in new[] { "today", "settings" })
                    {
                        wa.Navigate(page);
                        await Settle();
                        Save(wa, Path.Combine(dir, $"{tag}-{page}.png"), null);
                    }
                    wa.Close();
                }
            }
            s.Accent = AccentChoice.Boreal;
            Theme.SetAccent(AccentChoice.Boreal, s.CustomAccent, apply: false);
            File.WriteAllText(log, "OK " + DateTime.Now);
        }
        catch (Exception ex)
        {
            File.WriteAllText(log, ex.ToString());
        }
        finally
        {
            try { Directory.Delete(Settings.DataDir, true); } catch { }
            app.Shutdown();
        }
    }

    private static async Task Settle()
    {
        await Task.Delay(120);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(60);
    }

    private static async Task ShootMain(Engine e, string dir, string tag, bool onlyToday = false)
    {
        var w = new MainWindow(e) { Left = -20000, Top = 0, Width = 1000, Height = 820, ShowActivated = false };
        w.Show();
        foreach (var page in onlyToday ? new[] { "today" } : new[] { "today", "reminders", "block", "settings" })
        {
            w.Navigate(page);
            await Settle();
            Save(w, Path.Combine(dir, $"{tag}-{page}.png"), null);
            if (page == "block")
            {
                // The unlock sentence over the window, half typed.
                w.Ask(Loc.I.F("confirm.unblock", "youtube.com"), () => { });
                await Settle();
                Save(w, Path.Combine(dir, $"{tag}-confirm.png"), null);
                w.HideConfirm();
                // The inline editor and the extension guide, scrolled to the lists.
                // Search: only matching sites in each section, counts as "shown of total".
                w.BlockPageForShots?.DemoSearch("you", false);
                await Settle();
                if (FindScroll((DependencyObject)w.Content) is { } svs) { svs.ScrollToVerticalOffset(560); await Settle(); }
                Save(w, Path.Combine(dir, $"{tag}-block-search.png"), null);
                w.BlockPageForShots?.DemoSearch("", true);
                await Settle();
                Save(w, Path.Combine(dir, $"{tag}-block-folded.png"), null);
                w.BlockPageForShots?.DemoSearch("", false);
                w.BlockPageForShots?.Demo("reddit.com", true);
                await Settle();
            }
            if (page == "reminders" || page == "settings" || page == "block")
            {
                // Long pages: capture the scrolled-down state too.
                if (FindScroll((DependencyObject)w.Content) is { } sv)
                {
                    sv.ScrollToEnd();
                    await Settle();
                    Save(w, Path.Combine(dir, $"{tag}-{page}-end.png"), null);
                }
            }
        }
        w.Close();
    }

    private static async Task ShootFlyout(Engine e, string dir, string tag)
    {
        var f = new FlyoutWindow(e) { Left = -20000, Top = 0, ShowActivated = false };
        f.Show();
        await Settle();
        Save(f, Path.Combine(dir, $"{tag}-flyout.png"), Backdrop());
        f.OpenSitesForShots();
        await Settle();
        Save(f, Path.Combine(dir, $"{tag}-flyout-sites.png"), Backdrop());
        f.Close();
        // The tray menu, hosted in a window so it can be captured.
        var mw = new Window { Left = -20000, Top = 0, ShowActivated = false, WindowStyle = WindowStyle.None, AllowsTransparency = true,
                              Background = Brushes.Transparent, SizeToContent = SizeToContent.WidthAndHeight };
        var tray = new TrayIcon(App.Me, visible: false);
        // A ContextMenu can't sit inside a window: move its items into a Menu inside the same card.
        var cm = tray.BuildMenu();
        var items = new System.Collections.Generic.List<object>();
        foreach (var it in cm.Items) items.Add(it);
        cm.Items.Clear();
        var list = new System.Windows.Controls.Menu
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0),
            ItemsPanel = new System.Windows.Controls.ItemsPanelTemplate(new FrameworkElementFactory(typeof(System.Windows.Controls.StackPanel))),
        };
        foreach (var it in items) list.Items.Add(it);
        var card = new System.Windows.Controls.Border
        {
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(5), MinWidth = 232,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Direction = 270, Opacity = 0.3, Color = Colors.Black },
            Child = list,
        };
        card.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "B.Surface");
        card.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty, "B.LineStrong");
        mw.Content = new System.Windows.Controls.Border { Padding = new Thickness(16), Child = card };
        mw.Show();
        await Settle();
        Save(mw, Path.Combine(dir, $"{tag}-tray-menu.png"), Backdrop());
        mw.Close();
        tray.Dispose();
    }

    private static async Task ShootBreaks(Engine e, string dir, string tag)
    {
        var full = new BreakWindow(e, new BreakRequest { Kind = BreakKind.Stretch, DurationSec = 120, Style = BreakStyle.FullScreen, Covers = new[] { ReminderKind.Stretch } }, true)
        { Left = -20000, Top = 0, Width = 1280, Height = 800, ShowActivated = false, FrozenRemaining = 83 };
        full.Show();
        await Settle();
        Save(full, Path.Combine(dir, $"{tag}-break-full.png"), Backdrop());
        full.Close();

        var card = new BreakWindow(e, new BreakRequest { Kind = BreakKind.Eyes, DurationSec = 20, Style = BreakStyle.Card, Covers = new[] { ReminderKind.Eyes } }, false)
        { Left = -20000, Top = 0, FrozenRemaining = 14 };
        card.Show();
        await Settle();
        Save(card, Path.Combine(dir, $"{tag}-break-card.png"), Backdrop());
        card.Close();

        var nudge = new NudgeWindow(e, ReminderKind.Water) { Left = -20000, Top = 0 };
        nudge.Show();
        await Settle();
        Save(nudge, Path.Combine(dir, $"{tag}-nudge.png"), Backdrop());
        nudge.Close();
    }

    private static Brush Backdrop() => new SolidColorBrush(Theme.IsDark ? Color.FromRgb(0x24, 0x2B, 0x30) : Color.FromRgb(0xC9, 0xD3, 0xD6));

    private static System.Windows.Controls.ScrollViewer? FindScroll(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is System.Windows.Controls.ScrollViewer sv && sv.ScrollableHeight > 0) return sv;
            if (FindScroll(c) is { } found) return found;
        }
        return null;
    }

    private static void Save(Window win, string path, Brush? backdrop)
    {
        var el = (FrameworkElement)win.Content;
        double w = el.ActualWidth + el.Margin.Left + el.Margin.Right;
        double h = el.ActualHeight + el.Margin.Top + el.Margin.Bottom;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
            dc.DrawRectangle(backdrop ?? Theme.B("B.Ground"), null, new Rect(0, 0, w, h));
        var rtb = new RenderTargetBitmap((int)Math.Ceiling(w * Scale), (int)Math.Ceiling(h * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Render(win);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}

internal static class Demo
{
    public static StatsStore Stats()
    {
        var st = new StatsStore();
        int[] focusMin = { 95, 140, 60, 0, 120, 175 };
        int[] breaks = { 8, 11, 6, 0, 10, 13 };
        for (int i = 0; i < 6; i++)
        {
            var d = st.For(DateTime.Today.AddDays(-(6 - i)));
            d.FocusSeconds = focusMin[i] * 60;
            d.ActiveSeconds = (focusMin[i] * 2 + 60) * 60;
            d.BreaksTaken = breaks[i];
            d.FocusBlocks = focusMin[i] / 25;
            d.Water = breaks[i] / 3;
        }
        var t = st.Today;
        t.ActiveSeconds = 4 * 3600 + 12 * 60;
        t.FocusSeconds = 100 * 60;
        t.FocusBlocks = 4;
        t.BreaksTaken = 9;
        t.BreaksSkipped = 1;
        t.Water = 3;
        return st;
    }

    public static void SeedBlock(BlockSettings b)
    {
        b.ProtectionOn = true;
        b.ProtectedSince = DateTime.Today.AddHours(9).AddMinutes(12);
        b.Sites.Add(new Site { Domain = "news.ycombinator.com", Name = "Hacker News", Enabled = true });
        b.Sites.Add(new Site { Domain = "marca.com", Name = "marca.com", Enabled = true });
        b.Sites.Add(new Site { Domain = "youtube.com", Path = "/shorts", Name = "youtube.com", Enabled = true });
        var netflix = b.Sites.Find(x => x.Domain == "netflix.com");
        if (netflix != null) netflix.Enabled = false;
    }

    public static void SeedEngine(Engine e)
    {
        foreach (var k in Engine.Kinds) e.ResetCounter(k);
        e.Resume();
        e.SeedStatus(false, false, false);
        e.Seed(ReminderKind.Eyes, 14 * 60 + 23);
        e.Seed(ReminderKind.Stretch, 31 * 60 + 5);
        e.Seed(ReminderKind.Water, 38 * 60 + 40);
        e.Seed(ReminderKind.Posture, 0);
        e.SeedFocus(FocusPhase.Focus, TimeSpan.FromSeconds(14 * 60 + 32), 2);
    }
}
