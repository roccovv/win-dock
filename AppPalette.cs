using System;
using System.Windows;
using System.Windows.Media;

namespace PebbleDock;

internal static class AppPalette
{
    private static Color? applied;

    public static void Apply(Color tint)
    {
        if (applied == tint) return;
        applied = tint;
        var ink = ReadableInk(tint);
        var accent = Mix(tint, ink, 0.75);
        Set("ThemeSurface", tint);
        Set("ThemeText", ink);
        Set("ThemeMuted", Mix(tint, ink, 0.77));
        Set("ThemeLine", Mix(tint, ink, 0.34));
        var rim = Mix(tint, Colors.White, 0.55);
        Set("DockRim", Color.FromArgb(46, rim.R, rim.G, rim.B));
        Set("ThemeControl", Mix(tint, ink, 0.11));
        Set("ThemeHover", Mix(tint, ink, 0.2));
        Set("ThemePressed", Mix(tint, ink, 0.28));
        Set("ThemeAccent", accent);
        Set("ThemeOnAccent", ReadableInk(accent));
        ApplySettings(tint, ink == Colors.White);
    }

    private static void ApplySettings(Color tint, bool dark)
    {
        var canvas = Mix(dark ? Color.FromRgb(22, 26, 36) : Color.FromRgb(242, 244, 249), tint, 0.17);
        var card = Mix(dark ? Color.FromRgb(32, 39, 53) : Colors.White, tint, 0.10);
        var text = dark ? Color.FromRgb(238, 242, 251) : Color.FromRgb(25, 35, 53);
        var action = Mix(dark ? Color.FromRgb(168, 183, 255) : Color.FromRgb(48, 70, 171), tint, 0.15);
        Set("SettingsCanvas", canvas);
        Set("SettingsCard", card);
        Set("SettingsText", text);
        Set("SettingsMuted", Mix(card, text, 0.70));
        Set("SettingsLine", Mix(card, text, 0.13));
        Set("SettingsWell", Mix(card, text, 0.055));
        Set("SettingsTrack", Mix(card, text, 0.51));
        Set("SettingsAccent", action);
        Set("SettingsOnAccent", ReadableInk(action));
        Set("SettingsInvalid", dark ? Color.FromRgb(255, 157, 153) : Color.FromRgb(181, 51, 69));
    }

    private static Color ReadableInk(Color surface)
    {
        double Linear(byte value)
        {
            double x = value / 255.0;
            return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }
        var luminance = 0.2126 * Linear(surface.R) + 0.7152 * Linear(surface.G) + 0.0722 * Linear(surface.B);
        return luminance > 0.179 ? Colors.Black : Colors.White;
    }

    public static Color Mix(Color a, Color b, double weight)
    {
        byte Channel(byte x, byte y) => (byte)Math.Round(x + (y - x) * weight);
        return Color.FromRgb(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));
    }

    private static void Set(string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Application.Current.Resources[key] = brush;
    }
}
