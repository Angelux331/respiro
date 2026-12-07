using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using Respiro.Block;
using Respiro.Core;
using Respiro.UI;

namespace Respiro;

public partial class MainWindow : Window, IConfirmHost
{
    private readonly Engine _engine;
    private TodayPage? _today;
    private RemindersPage? _reminders;
    private SettingsPage? _settings;
    private BlockPage? _block;
    private readonly ConfirmPanel _confirm = new();
    private string _page = "today";

    public MainWindow(Engine engine)
    {
        _engine = engine;
        InitializeComponent();
        Height = Math.Min(820, SystemParameters.WorkArea.Height - 40);
        Width = Math.Min(1040, SystemParameters.WorkArea.Width - 40);
        ConfirmHost.Content = _confirm;
        _confirm.Closed += () => ConfirmLayer.Visibility = Visibility.Collapsed;
        Navigate("today");
        _engine.Ticked += Refresh;
        Loc.I.Changed += Refresh;
        Blocker.Changed += Refresh;
        Closed += (_, _) =>
        {
            _engine.Ticked -= Refresh;
            Loc.I.Changed -= Refresh;
            Blocker.Changed -= Refresh;
        };
        // "Minimize to the tray when closing" off: closing the window quits Respiro.
        Closing += (_, e) =>
        {
            if (!App.Me.Quitting && !App.Me.Settings.CloseToTray && !Shots.Active) { e.Cancel = true; App.Me.Quit(); }
        };
        StateChanged += (_, _) => FitMaximized();
        SourceInitialized += (_, _) =>
        {
            Theme.StyleWindow(this);
            Native.RoundCorners(new WindowInteropHelper(this).Handle);
        };
        Refresh();
    }

    private void FitMaximized()
    {
        // A WindowChrome window overhangs the screen by its resize border when maximised.
        Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        MaxBtn.Content = WindowState == WindowState.Maximized ? "" : "";
    }

    public void Navigate(string page)
    {
        _page = page;
        switch (page)
        {
            case "reminders":
                _reminders ??= new RemindersPage(_engine);
                PageHost.Content = _reminders;
                NavReminders.IsChecked = true;
                break;
            case "block":
                _block ??= new BlockPage(this);
                PageHost.Content = _block;
                NavBlock.IsChecked = true;
                break;
            case "settings":
                _settings ??= new SettingsPage(_engine);
                PageHost.Content = _settings;
                NavSettings.IsChecked = true;
                break;
            default:
                _today ??= new TodayPage(_engine);
                PageHost.Content = _today;
                NavToday.IsChecked = true;
                break;
        }
        Refresh();
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        string page = sender == NavReminders ? "reminders" : sender == NavSettings ? "settings" : sender == NavBlock ? "block" : "today";
        if (page != _page) Navigate(page);
    }

    public void Refresh()
    {
        var L = Loc.I;
        switch (_engine.Status)
        {
            case EngineStatus.Paused:
                StatusText.Text = _engine.PausedUntil is { } u ? L.F("status.paused", Fmt.Time(u)) : L["status.pausedIndef"];
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.RailInkSoft");
                break;
            case EngineStatus.Quiet:
                StatusText.Text = L.F("status.quiet", Fmt.Time(_engine.QuietEndsAt()));
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.RailInkSoft");
                break;
            case EngineStatus.FullScreen:
                StatusText.Text = L["status.fullscreen"];
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.Next");
                break;
            case EngineStatus.Away:
                StatusText.Text = L["status.away"];
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.RailInkSoft");
                break;
            default:
                StatusText.Text = L["status.running"];
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.Signal");
                break;
        }
        PauseBtn.Content = _engine.IsPaused ? L["status.resume"] : L["status.pause"];
        bool blocking = Blocker.S.ProtectionOn;
        BlockText.Text = L[blocking ? "blk.on" : "blk.off"];
        BlockDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, blocking ? "B.Signal" : "B.RailInkSoft");
        BlockText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, blocking ? "B.RailInk" : "B.RailInkSoft");

        if (PageHost.Content is IPage p) p.Refresh();
    }

    private void PauseBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_engine.IsPaused) _engine.Resume();
        else
        {
            var menu = new ContextMenu { PlacementTarget = PauseBtn, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
            void Add(string text, TimeSpan? span)
            {
                var mi = new MenuItem { Header = text };
                mi.Click += (_, _) => _engine.Pause(span);
                menu.Items.Add(mi);
            }
            Add(Loc.I["menu.pause30"], TimeSpan.FromMinutes(30));
            Add(Loc.I["menu.pause60"], TimeSpan.FromHours(1));
            Add(Loc.I["fly.pInf"], null);
            menu.IsOpen = true;
        }
    }

    /// <summary>Shows the unlock sentence over the whole window; the action runs only once it is typed.</summary>
    public void Ask(string subject, Action onConfirm)
    {
        ConfirmLayer.Visibility = Visibility.Visible;
        ConfirmLayer.Opacity = 0;
        ConfirmLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
        _confirm.Start(subject, onConfirm);
    }

    internal BlockPage? BlockPageForShots => _block;
    internal void HideConfirm() => ConfirmLayer.Visibility = Visibility.Collapsed;

    private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Max_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

public interface IPage
{
    void Refresh();
}
