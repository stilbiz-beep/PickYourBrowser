using Microsoft.Win32;

namespace PickYourBrowser;

/// <summary>
/// Registers the app as a browser for the current user only (HKCU, no admin rights), so it shows up in
/// Settings &gt; Apps &gt; Default apps. Windows does not let apps make themselves the default browser; the
/// person confirms that in Settings, which <see cref="OpenDefaultAppsSettings"/> opens.
/// </summary>
public static class Registration
{
    public const string AppName = "PickYourBrowser";
    public const string ClientKeyName = "PickYourBrowser";
    public const string UrlProgId = "PickYourBrowserURL";
    public const string HtmlProgId = "PickYourBrowserHTML";

    private const string ClientKey = @"Software\Clients\StartMenuInternet\" + ClientKeyName;
    private const string CapabilitiesKey = ClientKey + @"\Capabilities";

    private static string Exe => Environment.ProcessPath!;
    private static string OpenCommand => $"\"{Exe}\" \"%1\"";

    public static bool IsRegistered
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{UrlProgId}\shell\open\command");
            return string.Equals(k?.GetValue(null) as string, OpenCommand, StringComparison.OrdinalIgnoreCase)
                && Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications")?.GetValue(ClientKeyName) != null;
        }
    }

    public static bool IsDefaultBrowser
    {
        get
        {
            static string? Choice(string scheme)
            {
                // Ask the shell for the effective handler first; it knows every place Windows stores the choice.
                var viaShell = Native.DefaultProgIdForProtocol(scheme);
                if (!string.IsNullOrEmpty(viaShell)) return viaShell;
                // Fallback: newer Windows 11 builds write UserChoiceLatest\ProgId, older ones write UserChoice.
                var root = $@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\{scheme}";
                using var latest = Registry.CurrentUser.OpenSubKey(root + @"\UserChoiceLatest\ProgId");
                if (latest?.GetValue("ProgId") is string p && p.Length > 0) return p;
                using var k = Registry.CurrentUser.OpenSubKey(root + @"\UserChoice");
                return k?.GetValue("ProgId") as string;
            }
            return Choice("http") == UrlProgId && Choice("https") == UrlProgId;
        }
    }

    public static void Register()
    {
        var icon = $"\"{Exe}\",0";
        var cu = Registry.CurrentUser;

        void ProgId(string id, string description)
        {
            using var k = cu.CreateSubKey($@"Software\Classes\{id}");
            k.SetValue(null, description);
            k.SetValue("FriendlyTypeName", description);
            if (id == UrlProgId) k.SetValue("URL Protocol", "");
            using (var di = k.CreateSubKey("DefaultIcon")) di.SetValue(null, icon);
            using (var app = k.CreateSubKey("Application"))
            {
                app.SetValue("ApplicationName", AppName);
                app.SetValue("ApplicationIcon", icon);
                app.SetValue("ApplicationDescription", "Choose which browser opens each link.");
            }
            using var cmd = k.CreateSubKey(@"shell\open\command");
            cmd.SetValue(null, OpenCommand);
        }

        ProgId(UrlProgId, "PickYourBrowser URL");
        ProgId(HtmlProgId, "PickYourBrowser HTML document");

        using (var client = cu.CreateSubKey(ClientKey))
        {
            client.SetValue(null, AppName);
            using (var di = client.CreateSubKey("DefaultIcon")) di.SetValue(null, icon);
            using (var cmd = client.CreateSubKey(@"shell\open\command")) cmd.SetValue(null, $"\"{Exe}\"");
        }

        using (var cap = cu.CreateSubKey(CapabilitiesKey))
        {
            cap.SetValue("ApplicationName", AppName);
            cap.SetValue("ApplicationIcon", icon);
            cap.SetValue("ApplicationDescription", "Choose which browser opens each link.");
            using (var sm = cap.CreateSubKey("StartMenu")) sm.SetValue("StartMenuInternet", ClientKeyName);
            using (var urls = cap.CreateSubKey("URLAssociations"))
            {
                urls.SetValue("http", UrlProgId);
                urls.SetValue("https", UrlProgId);
            }
            using (var files = cap.CreateSubKey("FileAssociations"))
            {
                foreach (var ext in new[] { ".htm", ".html", ".shtml", ".xht", ".xhtml" })
                    files.SetValue(ext, HtmlProgId);
            }
        }

        using (var ra = cu.CreateSubKey(@"Software\RegisteredApplications"))
            ra.SetValue(ClientKeyName, CapabilitiesKey);

        Native.SHChangeNotify(Native.SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static void Unregister()
    {
        var cu = Registry.CurrentUser;
        using (var ra = cu.OpenSubKey(@"Software\RegisteredApplications", writable: true))
            ra?.DeleteValue(ClientKeyName, throwOnMissingValue: false);
        cu.DeleteSubKeyTree(ClientKey, throwOnMissingSubKey: false);
        cu.DeleteSubKeyTree($@"Software\Classes\{UrlProgId}", throwOnMissingSubKey: false);
        cu.DeleteSubKeyTree($@"Software\Classes\{HtmlProgId}", throwOnMissingSubKey: false);
        Native.SHChangeNotify(Native.SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>Opens Settings &gt; Apps &gt; Default apps on this app's page (falls back to the general page).</summary>
    public static void OpenDefaultAppsSettings()
    {
        var uri = IsRegistered ? $"ms-settings:defaultapps?registeredAppUser={ClientKeyName}" : "ms-settings:defaultapps";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();
    }
}
