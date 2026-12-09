# PickYourBrowser

A small Windows 11 app that stands in as your default browser. When you open a link anywhere, it pops up a
flyout styled after the Windows 11 clipboard history (Win+V) and lets you choose which browser opens it.

## What it does

- **Picker** titled "Pick your browser", with acrylic background, rounded corners and light/dark mode that follow Windows.
- Each browser shows its **shortcut number, logo and name**. Press **1–9** (and **0** for the tenth) to open the link
  in that browser, or click it. Arrow keys + Enter also work, Esc closes.
- The window **grows to fit all your browsers** (it only scrolls if the list is taller than the screen).
- **Shortened link at the bottom with a copy button** (or Ctrl+C) to copy the full link without opening it.
- **Gear icon** at the top right opens settings (or Ctrl+,).
- **First run** opens settings with the browsers it found on your PC (Firefox, Chrome, Edge, Vivaldi, Brave, Opera,
  DuckDuckGo and other Store browsers, Internet Explorer if present). Untick what you don't want, reorder, rename,
  add extra arguments (e.g. `--incognito`), or **add any app or shortcut** (`.exe` / `.lnk`, so browser-profile
  shortcuts work too).
- Settings has a **link to Windows' default apps page** to make PickYourBrowser the default.

## Install

**Easiest:** download `PickYourBrowser-Setup-<version>.exe` from [Releases](https://github.com/stilbiz-beep/PickYourBrowser/releases)
and run it. It installs for your account only and can be removed from Settings → Apps → Installed apps.

**Or from a zip:**

1. Download `PickYourBrowser-win-x64.zip` (self-contained, no extra downloads) and extract it.
   `PickYourBrowser-win-x64-small.zip` is ~200 KB but needs the .NET 10 Desktop Runtime
   (`winget install Microsoft.DotNet.DesktopRuntime.10`).
2. Double-click **install.cmd** (run it again later to update; your settings are kept). It installs for your account only (no admin rights) to
   `%LOCALAPPDATA%\Programs\PickYourBrowser`, registers the app with Windows as a browser, adds a Start menu
   shortcut and an "Installed apps" entry, then opens settings.
3. Pick your browsers and press **Save and continue**.
4. Click **Open Windows default apps settings** and choose **Set default** on the PickYourBrowser page.

The app isn't code-signed, so Windows SmartScreen may warn the first time: choose **More info → Run anyway**.

## Uninstall

Either of these removes the app, its Windows registration, the Start menu shortcut and the install folder:

- Settings → Apps → Installed apps → **PickYourBrowser** → Uninstall
- Double-click **uninstall.cmd** (in the download or in `%LOCALAPPDATA%\Programs\PickYourBrowser`)

Your settings in `%APPDATA%\PickYourBrowser` are kept so a reinstall remembers your browsers. To delete them too,
run `uninstall.ps1 -RemoveSettings`. After uninstalling, Windows asks you to choose another default browser.

## Command line

| Command | What it does |
| --- | --- |
| `PickYourBrowser.exe <link or file>` | Show the picker (this is what Windows runs) |
| `PickYourBrowser.exe` / `--settings` | Open settings |
| `PickYourBrowser.exe --register` | Register as a browser for the current user |
| `PickYourBrowser.exe --unregister` | Remove that registration |

Settings are stored in `%APPDATA%\PickYourBrowser\settings.json`.

## Build from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download). Works on Windows, and cross-compiles from macOS/Linux.

Releases are built by GitHub Actions: open **Actions → Release → Run workflow** and enter a version
(or push a tag such as `v1.0.4`), and
`.github/workflows/release.yml` builds the zips and the Inno Setup installer and publishes a pre-release.

```powershell
./build.ps1          # writes dist/PickYourBrowser-win-x64.zip and dist/PickYourBrowser-win-x64-small.zip
# or just run it:
dotnet run --project src -- https://example.com
```

## How it works

- **Stack:** WPF on .NET 10. WPF can be built anywhere and runs on every Windows 10/11 PC without packaging,
  and on Windows 11 it can use the real system acrylic backdrop (`DWMWA_SYSTEMBACKDROP_TYPE`). Settings uses WPF's
  built-in Fluent (Windows 11) theme. WinUI 3 would need MSIX packaging or the Windows App SDK runtime and only
  builds on Windows.
- **Browser detection:** `Software\Clients\StartMenuInternet` (HKCU + HKLM 32/64-bit), `RegisteredApplications`
  that claim http/https, and packaged-app https handlers (Store browsers are launched via their ProgId).
- **Registration:** HKCU only: `PickYourBrowserURL` / `PickYourBrowserHTML` ProgIds, a `StartMenuInternet` client
  with Capabilities, and a `RegisteredApplications` entry. Windows requires the user to confirm the default.
- **Safety:** links are re-encoded before being passed to a browser so a crafted link can't inject command-line
  switches.
