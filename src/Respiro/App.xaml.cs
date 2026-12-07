using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Respiro.Block;
using Respiro.Core;
using Respiro.UI;

namespace Respiro;

public partial class App : Application
{
    public static App Me => (App)Current;

    public Settings Settings { get; internal set; } = null!;
    public StatsStore Stats { get; internal set; } = null!;
    public Engine Engine { get; internal set; } = null!;

    private Mutex? _mutex;
    private EventWaitHandle? _showSignal;
    private DispatcherTimer? _timer;
    private TrayIcon? _tray;
    private MainWindow? _main;
    private FlyoutWindow? _flyout;
    private DateTime _flyoutClosedAt;
    private Window? _presenting;
    public bool Quitting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SwitchMotion.Register();
        var args = e.Args;
        int shotIdx = Array.IndexOf(args, "--shot");
        if (shotIdx >= 0)
        {
            string dir = shotIdx + 1 < args.Length ? args[shotIdx + 1] : "shots";
            Shots.Run(this, dir);
            return;
        }

#if PREVIEW
        // Preview build only: tests the redirect end to end without installing anything (from Umbral).
        int testIdx = Array.IndexOf(args, "--selftest-redirect");
        if (testIdx >= 0 && testIdx + 1 < args.Length)
        {
            var outFile = args[testIdx + 1];
            _ = Respiro.Block.SelfTest.Redirect(outFile).ContinueWith(t =>
            {
                if (t.Exception != null) System.IO.File.WriteAllText(outFile, "EXCEPCIÓN\n" + t.Exception);
                Dispatcher.Invoke(Shutdown);
            });
            return;
        }
#endif
        string user = Environment.UserName.Replace('\\', '_');
#if PREVIEW
        user += ".Preview"; // the preview build runs beside the real app instead of handing over to it
#endif
        _mutex = new Mutex(true, $"Respiro.Single.{user}", out bool first);
        if (!first)
        {
            try { EventWaitHandle.OpenExisting($"Respiro.Show.{user}").Set(); } catch { }
            Shutdown();
            return;
        }
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, $"Respiro.Show.{user}");
        var listener = new Thread(() =>
        {
            while (_showSignal.WaitOne())
                Dispatcher.BeginInvoke(ShowMain);
        }) { IsBackground = true, Name = "Respiro.ShowSignal" };
        listener.Start();

        // RESPIRO_DATA points the app at another data folder (portable use, testing).
        if (Environment.GetEnvironmentVariable("RESPIRO_DATA") is { Length: > 0 } dataDir)
            Settings.DataDir = dataDir;
        // Any error that escapes a handler is written to error.log in the data folder instead of failing silently.
        DispatcherUnhandledException += (_, ex) =>
        {
            LogError(ex.Exception);
            ex.Handled = true;
        };
        Settings = Settings.Load();
        Stats = StatsStore.Load();
        Theme.SetAccent(Settings.Accent, Settings.CustomAccent, apply: false);
        Theme.Apply(Settings.Theme);
        Loc.I.Apply(Settings.Language);

        // Website blocking (merged from Umbral): imports Umbral's list once, then keeps hosts in step.
        Blocker.Init(Settings);
        // Before the merge, autostart used the Run key; an elevated app needs a scheduled task instead.
        if (Autostart.HadLegacyRunKey()) { Settings.StartWithWindows = true; Settings.Save(); }
        if (Settings.StartWithWindows != Autostart.IsRegistered()) Settings.StartWithWindows = Autostart.Set(Settings.StartWithWindows) && Settings.StartWithWindows;

        Engine = new Engine(Settings, Stats);
        Engine.BreakDue += OnBreakDue;
        Engine.NudgeDue += OnNudgeDue;

        _tray = new TrayIcon(this);
        Engine.Ticked += () => _tray?.Update();
        Blocker.Changed += () => _tray?.Update(force: true);
        Theme.Changed += () => _tray?.Update(force: true);

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Engine.Tick();
        _timer.Start();

        bool tray = args.Contains("--tray");
        if (!Settings.FirstRunDone)
        {
            Settings.FirstRunDone = true;
            Settings.Save();
            ShowMain();
            _tray.Balloon(Loc.I["welcome"]);
        }
        else if (!tray)
        {
            ShowMain();
        }
        else
        {
            Dispatcher.BeginInvoke(Native.TrimMemory, DispatcherPriority.ApplicationIdle);
        }

        // --try eyes|stretch|water|posture: show that reminder now (to preview how it looks).
        int tryIdx = Array.IndexOf(args, "--try");
        if (tryIdx >= 0 && tryIdx + 1 < args.Length && Enum.TryParse<ReminderKind>(args[tryIdx + 1], true, out var kind))
            Dispatcher.BeginInvoke(() => Engine.TriggerNow(kind), DispatcherPriority.ApplicationIdle);
        if (args.Contains("--flyout"))
            Dispatcher.BeginInvoke(ToggleFlyout, DispatcherPriority.ApplicationIdle);
    }

    // ------------------------------------------------------------- windows

    public void ShowMain()
    {
        CloseFlyout();
        if (_main == null)
        {
            _main = new MainWindow(Engine);
            _main.Closed += (_, _) =>
            {
                _main = null;
                Dispatcher.BeginInvoke(Native.TrimMemory, DispatcherPriority.ApplicationIdle);
            };
            _main.Show();
        }
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
        _main.Topmost = true;
        _main.Topmost = false;
        _main.Focus();
    }

    public static void LogError(Exception ex)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Settings.DataDir);
            System.IO.File.AppendAllText(System.IO.Path.Combine(Settings.DataDir, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { }
    }

    public void ShowPage(string page)
    {
        ShowMain();
        _main?.Navigate(page);
    }

    public void ToggleFlyout()
    {
        if (_flyout != null) { CloseFlyout(); return; }
        // A click on the tray icon deactivates the flyout first; don't reopen it on the same click.
        if ((DateTime.Now - _flyoutClosedAt).TotalMilliseconds < 350) return;
        _flyout = new FlyoutWindow(Engine);
        _flyout.Closed += (_, _) =>
        {
            _flyout = null;
            _flyoutClosedAt = DateTime.Now;
            Dispatcher.BeginInvoke(Native.TrimMemory, DispatcherPriority.ApplicationIdle);
        };
        _flyout.ShowNearTray();
    }

    public void CloseFlyout() => _flyout?.Close();

    private void OnBreakDue(BreakRequest req)
    {
        if (_presenting != null) return;
        CloseFlyout();
        if (Settings.Sound) Chime.Play();
        Engine.Presenting = true;
        var w = new BreakWindow(Engine, req);
        _presenting = w;
        w.Closed += (_, _) => EndPresenting();
        w.Present();
    }

    private void OnNudgeDue(ReminderKind kind)
    {
        if (_presenting != null) return;
        if (Settings.Sound) Chime.Play();
        Engine.Presenting = true;
        var w = new NudgeWindow(Engine, kind);
        _presenting = w;
        w.Closed += (_, _) => EndPresenting();
        w.ShowCard();
    }

    private void EndPresenting()
    {
        _presenting = null;
        Engine.Presenting = false;
        Dispatcher.BeginInvoke(Native.TrimMemory, DispatcherPriority.ApplicationIdle);
    }

    // ------------------------------------------------------------- settings

    public void SaveSettings() => Settings.Save();

    public void SetTheme(ThemeChoice t)
    {
        Settings.Theme = t;
        Settings.Save();
        Theme.Apply(t);
    }

    public void SetAccent(AccentChoice accent, string? customHex = null)
    {
        Settings.Accent = accent;
        if (customHex != null) Settings.CustomAccent = customHex;
        Settings.Save();
        Theme.SetAccent(Settings.Accent, Settings.CustomAccent);
    }

    public void SetLanguage(LangChoice l)
    {
        Settings.Language = l;
        Settings.Save();
        Loc.I.Apply(l);
        Blocker.SyncExtension(); // the extension's "blocked" page follows the language
        _tray?.RebuildMenu();
        _tray?.Update();
    }

    public void SetStartWithWindows(bool on)
    {
        Settings.StartWithWindows = Autostart.Set(on) && on;
        if (!on) Autostart.Set(false);
        Settings.Save();
    }

    /// <summary>Turning blocking off from the tray asks for the sentence in the main window.</summary>
    public void AskBlockingOff()
    {
        ShowPage("block");
        _main?.Ask(Loc.I["confirm.offAll"], () => Blocker.SetProtection(false));
    }

    public void Quit()
    {
        Quitting = true;
        try { Stats?.Save(); Settings?.Save(); } catch { }
        Blocker.Shutdown();
        _tray?.Dispose();
        _timer?.Stop();
        foreach (Window w in Windows.Cast<Window>().ToList()) w.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        try { Stats?.Save(); } catch { }
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
