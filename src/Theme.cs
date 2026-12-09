using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace PickYourBrowser;

/// <summary>Light/dark palette that follows Windows, plus the Win11 acrylic/Mica backdrop.</summary>
public static class Theme
{
    public static bool IsDark
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
    }

    public static Color Accent
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (k?.GetValue("AccentColor") is int abgr)
                return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
            return Color.FromRgb(0x00, 0x67, 0xC0);
        }
    }

    /// <summary>Acrylic/Mica needs Windows 11 22H2 (build 22621) or later.</summary>
    public static bool SupportsBackdrop => Environment.OSVersion.Version.Build >= 22621;

    private static SolidColorBrush B(uint argb) =>
        new(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));

    /// <summary>Puts the palette into the application resources. Colors mirror the Win11 Fluent tokens
    /// used by the clipboard history flyout (card fill, card stroke, subtle fill, text tiers).</summary>
    public static void Apply(ResourceDictionary r)
    {
        var dark = IsDark;
        var accent = Accent;
        r["AccentBrush"] = new SolidColorBrush(accent);
        r["TextPrimary"] = dark ? B(0xFFFFFFFF) : B(0xE4000000);
        r["TextSecondary"] = dark ? B(0xC5FFFFFF) : B(0x9E000000);
        r["TextTertiary"] = dark ? B(0x87FFFFFF) : B(0x72000000);
        r["CardBg"] = dark ? B(0x0DFFFFFF) : B(0xB3FFFFFF);
        r["CardHover"] = dark ? B(0x15FFFFFF) : B(0xD9FFFFFF);
        r["CardPressed"] = dark ? B(0x08FFFFFF) : B(0x80F9F9F9);
        r["CardBorder"] = dark ? B(0x19000000) : B(0x0F000000);
        r["CardBorderHover"] = dark ? B(0x24FFFFFF) : B(0x1A000000);
        r["SubtleHover"] = dark ? B(0x0FFFFFFF) : B(0x09000000);
        r["SubtlePressed"] = dark ? B(0x0AFFFFFF) : B(0x06000000);
        r["BadgeBg"] = dark ? B(0x14FFFFFF) : B(0x0A000000);
        r["BadgeBorder"] = dark ? B(0x1FFFFFFF) : B(0x14000000);
        r["Divider"] = dark ? B(0x15FFFFFF) : B(0x0F000000);
        r["FocusStroke"] = dark ? B(0xFFFFFFFF) : B(0xE4000000);
        // Used when the acrylic backdrop is unavailable (Windows 10 / early Windows 11).
        r["FallbackBg"] = dark ? B(0xFF202020) : B(0xFFF3F3F3);
        r["LayerBg"] = dark ? B(0x4D3A3A3A) : B(0x40FFFFFF);
    }

    /// <summary>Gives a borderless window the native Win11 look: acrylic (or Mica), rounded corners, shadow, dark frame.</summary>
    public static void ApplyBackdrop(Window w, int backdropType)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;

        int dark = IsDark ? 1 : 0;
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        int corner = Native.DWMWCP_ROUND;
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

        if (!SupportsBackdrop)
        {
            w.SetResourceReference(Window.BackgroundProperty, "FallbackBg");
            return;
        }

        if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: not null } src)
            src.CompositionTarget.BackgroundColor = Colors.Transparent;
        w.Background = Brushes.Transparent;
        var margins = new Native.MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        Native.DwmExtendFrameIntoClientArea(hwnd, ref margins);
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));
    }
}
