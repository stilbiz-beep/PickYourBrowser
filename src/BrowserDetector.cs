using System.IO;
using Microsoft.Win32;

namespace PickYourBrowser;

/// <summary>Finds browsers installed on this PC.</summary>
/// <remarks>
/// Looks in three places, which together cover classic installers (Firefox, Chrome, Edge, Vivaldi, Brave, Opera),
/// per-user installs, and Microsoft Store / MSIX browsers (for example DuckDuckGo):
///   1. Software\Clients\StartMenuInternet (HKCU, HKLM 64-bit, HKLM 32-bit)
///   2. Software\RegisteredApplications whose capabilities claim http/https
///   3. Packaged-app protocol handlers for https
/// Internet Explorer is added if iexplore.exe exists (on Windows 11 it opens Microsoft Edge).
/// </remarks>
public static class BrowserDetector
{
    private const string PackagedHttpsKey =
        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\PackageRepository\Extensions\windows.protocol\https";

    public static List<BrowserEntry> Detect()
    {
        var found = new Dictionary<string, BrowserEntry>(StringComparer.OrdinalIgnoreCase);

        void Add(BrowserEntry e)
        {
            if (string.IsNullOrWhiteSpace(e.Name)) return;
            if (e.Name.Contains(Registration.AppName, StringComparison.OrdinalIgnoreCase)) return;
            if (!string.IsNullOrEmpty(e.Path) &&
                string.Equals(System.IO.Path.GetFullPath(e.Path), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return;
            if (!string.IsNullOrEmpty(e.Path) && !File.Exists(e.Path)) return;
            found.TryAdd(e.Key, e);
        }

        foreach (var root in Roots())
        {
            using (root.hive)
            {
                foreach (var e in FromStartMenuInternet(root.hive)) Add(e);
            }
        }
        foreach (var root in Roots())
        {
            using (root.hive)
            {
                foreach (var e in FromRegisteredApplications(root.hive)) Add(e);
            }
        }
        foreach (var e in FromPackagedApps()) Add(e);

        var ie = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Internet Explorer", "iexplore.exe");
        if (File.Exists(ie))
            Add(new BrowserEntry { Name = "Internet Explorer", Path = ie, Icon = ie + ",0" });

        return found.Values.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static IEnumerable<(RegistryKey hive, string label)> Roots()
    {
        yield return (RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default), "HKCU");
        yield return (RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64), "HKLM64");
        yield return (RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32), "HKLM32");
    }

    private static IEnumerable<BrowserEntry> FromStartMenuInternet(RegistryKey hive)
    {
        using var smi = hive.OpenSubKey(@"Software\Clients\StartMenuInternet");
        if (smi == null) yield break;
        foreach (var sub in smi.GetSubKeyNames())
        {
            using var k = smi.OpenSubKey(sub);
            if (k == null) continue;
            var name = ResolveString(k.GetValue("LocalizedString") as string) ?? k.GetValue(null) as string ?? sub;
            var cmd = k.OpenSubKey(@"shell\open\command")?.GetValue(null) as string;
            var exe = ExeFromCommand(cmd);
            if (exe == null || IsPackagedPath(exe)) continue; // Store apps are picked up (with their ProgId) below
            var icon = k.OpenSubKey("DefaultIcon")?.GetValue(null) as string;
            yield return new BrowserEntry { Name = name.Trim(), Path = exe, Icon = icon ?? exe + ",0" };
        }
    }

    private static IEnumerable<BrowserEntry> FromRegisteredApplications(RegistryKey hive)
    {
        using var ra = hive.OpenSubKey(@"Software\RegisteredApplications");
        if (ra == null) yield break;
        foreach (var appName in ra.GetValueNames())
        {
            if (ra.GetValue(appName) is not string capPath) continue;
            using var cap = hive.OpenSubKey(capPath);
            if (cap == null) continue;
            using var urls = cap.OpenSubKey("URLAssociations");
            var progId = urls?.GetValue("https") as string ?? urls?.GetValue("http") as string;
            if (string.IsNullOrEmpty(progId)) continue;

            var name = ResolveString(cap.GetValue("ApplicationName") as string) ?? appName;
            var icon = cap.GetValue("ApplicationIcon") as string;
            var entry = FromProgId(progId, name, icon);
            if (entry != null) yield return entry;
        }
    }

    private static IEnumerable<BrowserEntry> FromPackagedApps()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PackagedHttpsKey);
        if (key == null) yield break;
        foreach (var progId in key.GetSubKeyNames())
        {
            using var app = Registry.ClassesRoot.OpenSubKey(progId + @"\Application");
            var name = ResolveString(app?.GetValue("ApplicationName") as string);
            if (name == null) continue;
            var icon = app?.GetValue("ApplicationIcon") as string;
            var entry = FromProgId(progId, name, icon);
            if (entry != null) yield return entry;
        }
    }

    private static BrowserEntry? FromProgId(string progId, string name, string? icon)
    {
        using var pk = Registry.ClassesRoot.OpenSubKey(progId);
        if (pk == null) return null;
        var cmd = pk.OpenSubKey(@"shell\open\command")?.GetValue(null) as string;
        var exe = ExeFromCommand(cmd);
        icon ??= pk.OpenSubKey("DefaultIcon")?.GetValue(null) as string;
        if (exe != null && File.Exists(exe) && !IsPackagedPath(exe))
            return new BrowserEntry { Name = name.Trim(), Path = exe, Icon = icon ?? exe + ",0" };
        // Packaged apps often have no plain command (and their exe under WindowsApps can't be started directly):
        // hand the link to the ProgId through the shell instead.
        if (string.IsNullOrEmpty(icon) && exe != null) icon = exe + ",0";
        return new BrowserEntry { Name = name.Trim(), ProgId = progId, Icon = icon ?? "" };
    }

    private static bool IsPackagedPath(string path) =>
        path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Resolves "@{...}" and "@file,-id" resource strings. Returns null for empty input.</summary>
    public static string? ResolveString(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (!s.StartsWith('@')) return s;
        var r = Native.LoadIndirectString(s);
        return string.IsNullOrWhiteSpace(r) ? null : r;
    }

    /// <summary>Pulls the executable path out of a registry command line such as "C:\x\chrome.exe" --single-argument %1.</summary>
    public static string? ExeFromCommand(string? cmd)
    {
        if (string.IsNullOrWhiteSpace(cmd)) return null;
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        string exe;
        if (cmd.StartsWith('"'))
        {
            var end = cmd.IndexOf('"', 1);
            if (end < 0) return null;
            exe = cmd[1..end];
        }
        else
        {
            var idx = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            exe = idx < 0 ? cmd.Split(' ')[0] : cmd[..(idx + 4)];
        }
        return exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exe : null;
    }

    /// <summary>Builds an entry for a user-picked .exe or .lnk.</summary>
    public static BrowserEntry FromFile(string path)
    {
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        var icon = path + ",0";
        if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
                var desc = !string.IsNullOrWhiteSpace(vi.FileDescription) ? vi.FileDescription : vi.ProductName;
                if (!string.IsNullOrWhiteSpace(desc)) name = desc.Trim();
            }
            catch { /* keep file name */ }
        }
        else if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            var lnk = Native.ReadShortcut(path);
            if (lnk != null)
            {
                if (!string.IsNullOrWhiteSpace(lnk.IconPath)) icon = $"{lnk.IconPath},{lnk.IconIndex}";
                else if (!string.IsNullOrWhiteSpace(lnk.Target)) icon = lnk.Target + ",0";
                else icon = "";
            }
        }
        return new BrowserEntry { Name = name, Path = path, Icon = icon, IsCustom = true };
    }
}
