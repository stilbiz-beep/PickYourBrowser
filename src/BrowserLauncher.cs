using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace PickYourBrowser;

public static class BrowserLauncher
{
    /// <summary>
    /// Makes the link safe to put on a command line. A link with a stray quote could otherwise smuggle extra
    /// switches into the browser (for example Chrome's --gpu-launcher), so web links are re-encoded by Uri
    /// (quotes and spaces become %22 / %20) and local file paths are only accepted if they exist.
    /// </summary>
    public static string? SanitizeTarget(string raw)
    {
        raw = raw.Trim();
        if (raw.Length == 0) return null;
        if (File.Exists(raw)) return System.IO.Path.GetFullPath(raw);
        if (Uri.TryCreate(raw, UriKind.Absolute, out var uri))
            return uri.AbsoluteUri.Replace("\"", "%22");
        return null;
    }

    public static void Open(BrowserEntry b, string? target)
    {
        var quoted = target == null ? "" : $"\"{target}\"";

        if (!string.IsNullOrEmpty(b.Path) && b.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            var lnk = Native.ReadShortcut(b.Path);
            if (lnk != null && lnk.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(lnk.Target))
            {
                Start(lnk.Target, Join(lnk.Arguments, b.Arguments, quoted), lnk.WorkingDirectory);
                return;
            }
            // Shortcuts to Store apps have no exe target; let the shell run the shortcut with the link appended.
            ShellExecute(b.Path, Join(b.Arguments, quoted), null);
            return;
        }

        if (!string.IsNullOrEmpty(b.Path))
        {
            Start(b.Path, Join(b.Arguments, quoted), System.IO.Path.GetDirectoryName(b.Path));
            return;
        }

        if (!string.IsNullOrEmpty(b.ProgId))
        {
            // Packaged browser: ask the shell to open the link with that browser's URL ProgId.
            ShellExecute(target ?? "about:blank", null, b.ProgId);
            return;
        }

        throw new InvalidOperationException($"\"{b.Name}\" has no program to start.");
    }

    private static string Join(params string?[] parts) =>
        string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    private static void Start(string exe, string args, string? workDir)
    {
        var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false };
        if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir)) psi.WorkingDirectory = workDir;
        Process.Start(psi)?.Dispose();
    }

    private static void ShellExecute(string file, string? parameters, string? progId)
    {
        var info = new Native.SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<Native.SHELLEXECUTEINFO>(),
            fMask = Native.SEE_MASK_NOASYNC | (progId != null ? Native.SEE_MASK_CLASSNAME : 0),
            lpVerb = "open",
            lpFile = file,
            lpParameters = parameters,
            lpClass = progId,
            nShow = Native.SW_SHOWNORMAL,
        };
        if (!Native.ShellExecuteEx(ref info))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
}
