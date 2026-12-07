using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Respiro.Core;

namespace Respiro.UI;

/// <summary>
/// Base for the borderless cards (tray flyout, break card, nudge): a rounded surface with a soft
/// shadow, never in the taskbar, created on demand and released when closed.
/// </summary>
public class FloatWindow : Window
{
    protected const double ShadowPad = 16;
    protected readonly Border Card;

    public FloatWindow(double width)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
        Width = width + ShadowPad * 2;
        UseLayoutRounding = true;
        SetResourceReference(FontFamilyProperty, "F.Body");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        Card = new Border
        {
            Margin = new Thickness(ShadowPad, ShadowPad - 4, ShadowPad, ShadowPad + 4),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            SnapsToDevicePixels = true,
            Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = 0.28, Color = Color.FromRgb(0, 0, 0) },
        };
        Card.SetResourceReference(Border.BackgroundProperty, "B.Surface");
        Card.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        Content = Card;
    }

    /// <summary>Bottom-right of the primary work area (above the taskbar), or top-right if the taskbar is on top.</summary>
    protected void PlaceBottomRight(double gap = 4)
    {
        var wa = SystemParameters.WorkArea;
        UpdateLayout();
        double h = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;
        Left = wa.Right - Width - gap + ShadowPad - 12;
        bool taskbarTop = wa.Top > 0 && wa.Bottom >= SystemParameters.PrimaryScreenHeight - 1;
        Top = taskbarTop ? wa.Top + gap - ShadowPad + 12 : wa.Bottom - h - gap + ShadowPad - 8;
    }
}
