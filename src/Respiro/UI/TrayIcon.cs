using System;
using System.Drawing;
using Respiro.Block;
using Respiro.Core;
using WF = System.Windows.Forms;

namespace Respiro.UI;

/// <summary>
/// The tray tile. Its water level rises toward the next break and turns red when one is waiting.
/// Left click opens the flyout widget; right click shows a short native menu.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly App _app;
    private readonly WF.NotifyIcon _icon;
    private IntPtr _hIcon = IntPtr.Zero;
    private string _lastKey = "";

    public TrayIcon(App app, bool visible = true)
    {
        _app = app;
        _icon = new WF.NotifyIcon { Visible = visible, Text = "Respiro" };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == WF.MouseButtons.Left) _app.Dispatcher.BeginInvoke(_app.ToggleFlyout);
            else if (e.Button == WF.MouseButtons.Right) _app.Dispatcher.BeginInvoke(ShowMenu);
        };
        _icon.DoubleClick += (_, _) => _app.Dispatcher.BeginInvoke(_app.ShowMain);
        RebuildMenu();
        Update();
    }

    /// <summary>The menu is built each time it opens, in the current language and theme.</summary>
    public void RebuildMenu() { }

    private System.Windows.Window? _menuHost;

    /// <summary>
    /// The right-click menu, drawn with the app's own styles (a Boreal card), not the native Windows menu:
    /// a status line, open, pause or resume, blocking on or off, and Quit set apart in pink.
    /// </summary>
    public System.Windows.Controls.ContextMenu BuildMenu()
    {
        var L = Loc.I;
        var e = _app.Engine;
        var menu = new System.Windows.Controls.ContextMenu();
        System.Windows.Controls.MenuItem Item(string text, string glyph, Action click, string? style = null)
        {
            var mi = new System.Windows.Controls.MenuItem { Header = text, Tag = glyph };
            if (style != null) mi.SetResourceReference(System.Windows.FrameworkElement.StyleProperty, style);
            mi.Click += (_, _) => click();
            menu.Items.Add(mi);
            return mi;
        }

        string head;
        if (e.IsPaused) head = e.PausedUntil is { } u ? L.F("status.paused", Fmt.Time(u)) : L["status.pausedIndef"];
        else if (e.NextKind is { } k) head = e.IsDue(k) ? $"{L[$"rem.{k}"]}: {L["today.now"].ToLowerInvariant()}" : L.F("fly.in", L[$"rem.{k}"], Fmt.Minutes(e.RemainingSec(k)));
        else head = L["fly.allOff"];
        head += " · " + L[Blocker.S.ProtectionOn ? "blk.on" : "blk.off"];
        var header = new System.Windows.Controls.MenuItem { Header = head };
        header.SetResourceReference(System.Windows.FrameworkElement.StyleProperty, "Menu.Header");
        menu.Items.Add(header);
        menu.Items.Add(new System.Windows.Controls.Separator());

        var open = Item(L["menu.open"], "\uE8A7", () => _app.ShowMain());
        open.FontWeight = System.Windows.FontWeights.SemiBold;
        menu.Items.Add(new System.Windows.Controls.Separator());
        if (e.IsPaused) Item(L["menu.resume"], "\uE768", () => e.Resume());
        else
        {
            Item(L["menu.pause30"], "\uE769", () => e.Pause(TimeSpan.FromMinutes(30)));
            Item(L["menu.pause60"], "\uE769", () => e.Pause(TimeSpan.FromHours(1)));
        }
        menu.Items.Add(new System.Windows.Controls.Separator());
        // Turning blocking on is instant; turning it off asks for the sentence in the main window.
        if (Blocker.S.ProtectionOn) Item(L["menu.blockOff"], "\uE785", () => _app.AskBlockingOff());
        else Item(L["menu.blockOn"], "\uE72E", () => Blocker.SetProtection(true));
        menu.Items.Add(new System.Windows.Controls.Separator());
        Item(L["menu.quit"], "\uE7E8", () => _app.Quit(), "Menu.Danger");
        return menu;
    }

    private void ShowMenu()
    {
        _app.CloseFlyout();
        // A tiny invisible window owns the menu, so clicking anywhere else closes it (as a native tray menu does).
        if (_menuHost == null)
        {
            _menuHost = new System.Windows.Window
            {
                WindowStyle = System.Windows.WindowStyle.None, AllowsTransparency = true,
                Background = System.Windows.Media.Brushes.Transparent, ShowInTaskbar = false, Topmost = true,
                ResizeMode = System.Windows.ResizeMode.NoResize, Width = 1, Height = 1, Left = -10000, Top = -10000,
            };
        }
        var menu = BuildMenu();
        _menuHost.Show();
        _menuHost.Activate();
        Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(_menuHost).Handle);
        menu.PlacementTarget = _menuHost;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.Closed += (_, _) => _menuHost?.Hide();
        menu.IsOpen = true;
    }
    public void Update(bool force = false)
    {
        if (force) _lastKey = "";
        var e = _app.Engine;
        var next = e.NextKind;
        IconState state = IconState.Normal;
        double level = 0;
        string tip;
        if (e.IsPaused)
        {
            state = IconState.Paused;
            tip = Loc.I["tray.tipPaused"];
        }
        else if (next is { } k)
        {
            level = e.Progress(k);
            if (e.IsDue(k)) state = IconState.Due;
            tip = Loc.I.F("tray.tip", Loc.I[$"rem.{k}"], Fmt.Minutes(e.RemainingSec(k)));
        }
        else tip = Loc.I["tray.tipOff"];

        if (e.Phase == FocusPhase.Focus)
            tip += $"\n{Loc.I["focus.title"]} · {Fmt.Clock(e.FocusRemaining.TotalSeconds)}";
        tip += "\n" + Loc.I[Blocker.S.ProtectionOn ? "blk.on" : "blk.off"];

        _icon.Text = tip.Length > 120 ? tip[..120] : tip;

        // Redraw only when the visible water level changes (16 steps).
        int step = (int)Math.Round(level * 16);
        string key = $"{state}:{step}";
        if (key == _lastKey) return;
        _lastKey = key;
        SetIcon(step / 16.0, state);
    }

    private void SetIcon(double level, IconState state)
    {
        int size = WF.SystemInformation.SmallIconSize.Width;
        if (size < 16) size = 16;
        IconPainter.LightOverride = Theme.IconLight is { } c ? Color.FromArgb(255, c.R, c.G, c.B) : Color.Empty;
        using var bmp = IconPainter.Render(size, level, state);
        IntPtr h = bmp.GetHicon();
        var icon = Icon.FromHandle(h);
        _icon.Icon = icon;
        if (_hIcon != IntPtr.Zero) Native.DestroyIcon(_hIcon);
        _hIcon = h;
    }

    public void Balloon(string text)
    {
        try { _icon.ShowBalloonTip(6000, "Respiro", text, WF.ToolTipIcon.None); } catch { }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menuHost?.Close();
        if (_hIcon != IntPtr.Zero) { Native.DestroyIcon(_hIcon); _hIcon = IntPtr.Zero; }
    }
}
