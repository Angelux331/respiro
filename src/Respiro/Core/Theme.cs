using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Respiro.Core;

/// <summary>
/// Swaps the light/dark palette dictionary, recolours the light (signal, next, accent) when the user
/// picks the Windows accent or a custom colour, and keeps title bars in step.
/// </summary>
public static class Theme
{
    public static bool IsDark { get; private set; }
    public static event Action? Changed;
    private static ThemeChoice _choice = ThemeChoice.System;
    private static AccentChoice _accent = AccentChoice.Boreal;
    private static string _customHex = "#38C8FF";
    private static bool _hooked;

    /// <summary>The colour the light is built from right now (null: Boreal's own palette).</summary>
    public static Color? AccentBase { get; private set; }
    /// <summary>The light for the tray icon (drawn on a graphite tile in any theme), or null for Boreal green.</summary>
    public static Color? IconLight { get; private set; }

    public static void SetAccent(AccentChoice accent, string customHex, bool apply = true)
    {
        _accent = accent;
        _customHex = customHex;
        if (apply) Apply(_choice);
    }

    public static void Apply(ThemeChoice choice)
    {
        _choice = choice;
        if (!_hooked)
        {
            _hooked = true;
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                // Changing the Windows theme or accent arrives as General (or Color) preferences.
                if ((e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color) &&
                    (_choice == ThemeChoice.System || _accent == AccentChoice.System))
                    Application.Current?.Dispatcher.BeginInvoke(() => Apply(_choice));
            };
        }
        bool dark = choice switch
        {
            ThemeChoice.Dark => true,
            ThemeChoice.Light => false,
            _ => SystemTheme.AppsUseDark(),
        };
        IsDark = dark;
        var app = Application.Current;
        if (app == null) return;
        var dicts = app.Resources.MergedDictionaries;
        var uri = new Uri(dark ? "pack://application:,,,/UI/Dark.xaml" : "pack://application:,,,/UI/Light.xaml");
        var existing = dicts.FirstOrDefault(d => d.Source != null &&
            (d.Source.OriginalString.EndsWith("Light.xaml") || d.Source.OriginalString.EndsWith("Dark.xaml")));
        var fresh = new ResourceDictionary { Source = uri };

        AccentBase = _accent switch
        {
            AccentChoice.System => SystemTheme.AccentColor(),
            AccentChoice.Custom => TryParse(_customHex),
            _ => null,
        };
        IconLight = null;
        if (AccentBase is { } baseColor)
        {
            Recolour(fresh, baseColor, dark);
            var (ih, isat, il) = ToHsl(baseColor);
            IconLight = FromHsl(ih, Math.Max(isat, 0.45), Math.Clamp(il, 0.58, 0.72));
        }

        if (existing != null) dicts[dicts.IndexOf(existing)] = fresh;
        else dicts.Insert(0, fresh);

        foreach (Window w in app.Windows) StyleWindow(w);
        Changed?.Invoke();
    }

    public static Color C(string key) =>
        Application.Current?.TryFindResource(key) is Color c ? c : Colors.Magenta;

    public static Brush B(string key) =>
        Application.Current?.TryFindResource(key) as Brush ?? Brushes.Magenta;

    /// <summary>Matches a normal window's title bar to its ground colour.</summary>
    public static void StyleWindow(Window w)
    {
        if (w.WindowStyle == WindowStyle.None) return;
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        Native.StyleTitleBar(hwnd, IsDark, C("C.Ground"), C("C.Ink"));
    }

    public static Color? TryParse(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var s = hex.Trim().TrimStart('#');
        if (s.Length == 3) s = string.Concat(s.Select(ch => $"{ch}{ch}"));
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return null;
        return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    // ------------------------------------------------------------------ recolouring

    /// <summary>
    /// Builds the light from one colour, the way Boreal's own palette is built: the signal at a
    /// lightness that reads on the ground, "next" a hue step away, a soft tint for the week bars, and
    /// (dark theme) the primary button. In the light theme the primary button stays ink.
    /// </summary>
    private static void Recolour(ResourceDictionary d, Color b, bool dark)
    {
        var (h, s, l) = ToHsl(b);
        s = Math.Max(s, 0.45);
        Color ground = dark ? Color.FromRgb(0x0D, 0x0F, 0x12) : Colors.White;
        Color signal, strong, soft, next, nextSoft, lime, focus;
        if (dark)
        {
            signal = FromHsl(h, s, Math.Clamp(l, 0.58, 0.72));
            strong = signal;
            soft = Mix(signal, ground, 0.28);
            next = FromHsl(h + 38, s, 0.62);
            nextSoft = Mix(next, ground, 0.22);
            lime = FromHsl(h - 40, s, 0.66);
            focus = next;
            var hover = FromHsl(h, s, Math.Min(0.82, Math.Clamp(l, 0.58, 0.72) + 0.1));
            Set(d, "Accent", signal);
            Set(d, "AccentHover", hover);
            Set(d, "AccentInk", Luminance(signal) > 0.35 ? Mix(signal, Colors.Black, 0.12) : Colors.White);
        }
        else
        {
            // In light, very high saturation at that lightness reads as electric: tone it down.
            double sl = Math.Min(s, 0.78);
            signal = FromHsl(h, sl, Math.Clamp(l, 0.36, 0.48));
            strong = signal;
            while (Contrast(strong, Colors.White) < 4.5) strong = Darken(strong, 0.04);
            soft = Mix(signal, ground, 0.25);
            next = FromHsl(h + 38, sl, 0.40);
            while (Contrast(next, Colors.White) < 3.0) next = Darken(next, 0.04);
            nextSoft = Mix(next, ground, 0.14);
            lime = FromHsl(h - 40, sl, 0.45);
            focus = next;
        }
        Set(d, "Signal", signal);
        Set(d, "SignalStrong", strong);
        Set(d, "SignalSoft", soft);
        Set(d, "Next", next);
        Set(d, "NextSoft", nextSoft);
        Set(d, "Lime", lime);
        Set(d, "FocusRing", focus);
    }

    private static void Set(ResourceDictionary d, string name, Color c)
    {
        d["C." + name] = c;
        var brush = new SolidColorBrush(c);
        brush.Freeze();
        d["B." + name] = brush;
    }

    private static Color Mix(Color a, Color b, double amountOfA) => Color.FromRgb(
        (byte)Math.Round(a.R * amountOfA + b.R * (1 - amountOfA)),
        (byte)Math.Round(a.G * amountOfA + b.G * (1 - amountOfA)),
        (byte)Math.Round(a.B * amountOfA + b.B * (1 - amountOfA)));

    private static Color Darken(Color c, double by)
    {
        var (h, s, l) = ToHsl(c);
        return FromHsl(h, s, Math.Max(0, l - by));
    }

    private static double Channel(byte v)
    {
        double x = v / 255.0;
        return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
    }

    public static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

    public static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static (double H, double S, double L) ToHsl(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, h = 0, s = 0;
        if (max - min > 1e-9)
        {
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60;
        }
        return (h, s, l);
    }

    private static Color FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360 / 360.0;
        double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
        double r, g, b;
        if (s < 1e-9) r = g = b = l;
        else
        {
            double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            r = Hue(p, q, h + 1.0 / 3); g = Hue(p, q, h); b = Hue(p, q, h - 1.0 / 3);
        }
        return Color.FromRgb((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));
    }
}
