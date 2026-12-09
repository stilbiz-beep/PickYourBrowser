using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PickYourBrowser;

public static class IconLoader
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource? Load(BrowserEntry b)
    {
        var key = b.Icon + "|" + b.Path;
        if (Cache.TryGetValue(key, out var cached)) return cached;
        ImageSource? img = null;
        try
        {
            img = FromSpec(b.Icon) ?? FromFile(b.Path);
        }
        catch
        {
            // Fall back to the generic globe glyph in the UI.
        }
        img?.Freeze();
        Cache[key] = img;
        return img;
    }

    private static ImageSource? FromSpec(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return null;
        spec = spec.Trim();

        // Packaged apps: "@{Package?ms-resource://...}" resolves to a .png path.
        if (spec.StartsWith('@'))
        {
            var resolved = Native.LoadIndirectString(spec);
            return resolved != null && File.Exists(resolved) ? FromImageFile(resolved) : null;
        }

        var path = spec;
        var index = 0;
        var comma = spec.LastIndexOf(',');
        if (comma > 0 && int.TryParse(spec[(comma + 1)..].Trim(), out var i))
        {
            path = spec[..comma];
            index = i;
        }
        path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if (!File.Exists(path)) return null;

        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp") return FromImageFile(path);
        return Extract(path, index);
    }

    private static ImageSource? FromImageFile(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path);
        bmp.DecodePixelWidth = 64;
        bmp.EndInit();
        return bmp;
    }

    private static ImageSource? Extract(string path, int index)
    {
        var icons = new IntPtr[1];
        var n = Native.PrivateExtractIcons(path, index, 64, 64, icons, null, 1, 0);
        if (n == 0 || n == 0xFFFFFFFF || icons[0] == IntPtr.Zero)
        {
            if (index == 0) return null;
            n = Native.PrivateExtractIcons(path, 0, 64, 64, icons, null, 1, 0);
            if (n == 0 || n == 0xFFFFFFFF || icons[0] == IntPtr.Zero) return null;
        }
        try
        {
            return Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        finally
        {
            Native.DestroyIcon(icons[0]);
        }
    }

    private static ImageSource? FromFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var info = new Native.SHFILEINFO();
        var r = Native.SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<Native.SHFILEINFO>(), Native.SHGFI_ICON | Native.SHGFI_LARGEICON);
        if (r == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
        try
        {
            return Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        finally
        {
            Native.DestroyIcon(info.hIcon);
        }
    }
}
