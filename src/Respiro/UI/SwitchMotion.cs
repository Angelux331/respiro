using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Respiro.UI;

/// <summary>
/// Slides a switch's knob only when the user clicks it (mouse or Space). Switches created or set in
/// code are drawn in place, so rebuilding a list never makes the other switches move.
/// If the click is reverted (the unlock sentence keeps a site blocked), nothing moves.
/// </summary>
public static class SwitchMotion
{
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(140);

    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(CheckBox), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb || cb.Template?.FindName("tx", cb) is not TranslateTransform tx) return;
        bool before = cb.IsChecked != true; // the click has already toggled it
        // Wait for the click's own handlers: they may put the switch back.
        cb.Dispatcher.BeginInvoke(() =>
        {
            bool now = cb.IsChecked == true;
            if (now == before || !SystemParameters.ClientAreaAnimation || !cb.IsLoaded) return;
            // The knob has jumped to its new side; start it from the old one and let it slide home.
            tx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(now ? -20 : 20, 0, Duration)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
        }, DispatcherPriority.Input);
    }
}
