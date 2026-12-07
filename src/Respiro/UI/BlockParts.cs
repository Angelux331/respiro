using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Respiro.Block;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>Something that can ask for the unlock sentence before removing a block (main window, flyout).</summary>
public interface IConfirmHost
{
    void Ask(string subject, Action onConfirm);
}

/// <summary>
/// The sentence to type before removing any block (from Umbral). It can't be pasted; case and
/// accents don't matter. A progress line fills letter by letter and turns pink on a wrong letter.
/// </summary>
public sealed class ConfirmPanel : UserControl
{
    private static readonly CompareInfo Cmp = CultureInfo.InvariantCulture.CompareInfo;
    private const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private readonly TextBlock _sub = new(), _phrase = new(), _pasteNote;
    private readonly TextBox _input = new();
    private readonly Border _progress = new() { HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(1) };
    private readonly Button _ok = new(), _cancel = new();
    private string _text = "";
    private Action? _onConfirm;
    public event Action? Closed;

    public ConfirmPanel()
    {
        var root = new StackPanel();
        var title = Ui.Text("confirm.title", "T.H2", 17);
        root.Children.Add(title);
        _sub.SetResourceReference(StyleProperty, "T.Soft");
        _sub.Margin = new Thickness(0, 4, 0, 14);
        root.Children.Add(_sub);
        var body = Ui.Text("confirm.body", "T.Soft");
        body.Margin = new Thickness(0, 0, 0, 8);
        root.Children.Add(body);

        // The sentence: plain text, not selectable.
        var box = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(14, 12, 14, 12) };
        box.SetResourceReference(Border.BackgroundProperty, "B.Sunken");
        box.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        _phrase.FontSize = 16;
        _phrase.FontWeight = FontWeights.SemiBold;
        _phrase.TextWrapping = TextWrapping.Wrap;
        _phrase.SetResourceReference(TextBlock.ForegroundProperty, "B.Ink");
        box.Child = _phrase;
        root.Children.Add(box);

        _input.SetResourceReference(StyleProperty, "Field");
        _input.Margin = new Thickness(0, 12, 0, 0);
        _input.FontSize = 15;
        _input.ContextMenu = null;
        _input.TextChanged += (_, _) => Check();
        _input.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && _ok.IsEnabled) { Confirm(); e.Handled = true; } };
        System.Windows.Automation.AutomationProperties.SetName(_input, Loc.I["confirm.body"]);
        DataObject.AddPastingHandler(_input, (_, e) => { e.CancelCommand(); _pasteNote!.Visibility = Visibility.Visible; });
        CommandManager.AddPreviewExecutedHandler(_input, (_, e) =>
        {
            if (e.Command == ApplicationCommands.Paste) { e.Handled = true; _pasteNote!.Visibility = Visibility.Visible; }
        });
        root.Children.Add(_input);

        var track = new Grid { Height = 2, Margin = new Thickness(1, 6, 1, 0), ClipToBounds = true };
        var rail = new Border { CornerRadius = new CornerRadius(1) };
        rail.SetResourceReference(Border.BackgroundProperty, "B.Line");
        track.Children.Add(rail);
        _progress.SetResourceReference(Border.BackgroundProperty, "B.Signal");
        track.Children.Add(_progress);
        root.Children.Add(track);

        _pasteNote = Ui.Text("confirm.noPaste", "T.Soft");
        _pasteNote.SetResourceReference(TextBlock.ForegroundProperty, "B.Due");
        _pasteNote.Margin = new Thickness(0, 6, 0, 0);
        _pasteNote.Visibility = Visibility.Collapsed;
        root.Children.Add(_pasteNote);

        var buttons = new Grid { Margin = new Thickness(0, 22, 0, 0) };
        _cancel.SetResourceReference(StyleProperty, "Btn.Primary");
        _cancel.SetBinding(ContentProperty, new System.Windows.Data.Binding("[confirm.cancel]") { Source = Loc.I });
        _cancel.HorizontalAlignment = HorizontalAlignment.Left;
        _cancel.IsCancel = true;
        _cancel.Click += (_, _) => { _onConfirm = null; Closed?.Invoke(); };
        // Unblock sits apart on the right, outlined, and only works once the sentence is right.
        _ok.SetResourceReference(StyleProperty, "Btn.Danger");
        _ok.SetBinding(ContentProperty, new System.Windows.Data.Binding("[confirm.ok]") { Source = Loc.I });
        _ok.HorizontalAlignment = HorizontalAlignment.Right;
        _ok.IsEnabled = false;
        _ok.Click += (_, _) => Confirm();
        buttons.Children.Add(_cancel);
        buttons.Children.Add(_ok);
        root.Children.Add(buttons);
        Content = root;
    }

    public void Start(string subject, Action onConfirm)
    {
        _text = Loc.I.RandomPhrase();
        _onConfirm = onConfirm;
        _phrase.Text = _text;
        _sub.Text = subject;
        _input.Text = "";
        _pasteNote.Visibility = Visibility.Collapsed;
        _ok.IsEnabled = false;
        _progress.BeginAnimation(WidthProperty, null);
        _progress.Width = 0;
        Dispatcher.BeginInvoke(() => _input.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void Check()
    {
        var typed = _input.Text;
        // How many characters in a row match the sentence (ignoring case and accents).
        int ok = 0;
        while (ok < typed.Length && ok < _text.Length && Cmp.Compare(typed, ok, 1, _text, ok, 1, Loose) == 0) ok++;
        bool wrong = ok < typed.Length;
        bool done = !wrong && Cmp.Compare(typed.Trim(), _text, Loose) == 0;

        double full = ((FrameworkElement)_progress.Parent).ActualWidth;
        double target = _text.Length == 0 ? 0 : full * Math.Min(1, (double)ok / _text.Length);
        _progress.BeginAnimation(WidthProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(120))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        _progress.SetResourceReference(Border.BackgroundProperty, wrong ? "B.Due" : "B.Signal");
        _input.SetResourceReference(Control.BorderBrushProperty, wrong ? "B.Due" : done ? "B.Signal" : "B.Line");
        _ok.IsEnabled = done;
    }

    private void Confirm()
    {
        var act = _onConfirm;
        _onConfirm = null;
        Closed?.Invoke();
        act?.Invoke();
    }
}

/// <summary>A site's own icon (downloaded once); its initial while it arrives, or if it has none.</summary>
public static class SiteIcon
{
    public static FrameworkElement Create(Site site, double size = 20)
    {
        var host = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        var mono = new Border { CornerRadius = new CornerRadius(size * 0.25), BorderThickness = new Thickness(1) };
        mono.SetResourceReference(Border.BackgroundProperty, "B.Sunken");
        mono.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        var label = string.IsNullOrEmpty(site.Name) ? site.Domain : site.Name;
        var letter = new TextBlock
        {
            Text = label[..1].ToUpperInvariant(),
            FontSize = size * 0.55,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        letter.SetResourceReference(TextBlock.ForegroundProperty, "B.InkSoft");
        mono.Child = letter;
        host.Children.Add(mono);

        var img = new Image { Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        img.Clip = new RectangleGeometry(new Rect(0, 0, size, size), size * 0.22, size * 0.22);
        host.Children.Add(img);

        void Show(ImageSource s) { img.Source = s; mono.Visibility = Visibility.Collapsed; }
        if (!Shots.Active)
        {
            var ready = Favicons.TryGet(site.Domain, Show);
            if (ready != null) Show(ready);
        }
        if (!site.Enabled) host.Opacity = 0.55;
        return host;
    }
}
