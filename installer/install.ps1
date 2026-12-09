# Installs "PickYourBrowser" for the current user (no admin rights needed).
#   - copies the app to %LOCALAPPDATA%\Programs\PickYourBrowser
#   - registers it with Windows as a browser (HKCU only)
#   - adds a Start menu shortcut and an entry in Settings > Apps > Installed apps
#   - opens the app's settings so you can pick your browsers
$ErrorActionPreference = 'Stop'
$src  = $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\PickYourBrowser'
$exe  = Join-Path $dest 'PickYourBrowser.exe'

if (-not (Test-Path (Join-Path $src 'PickYourBrowser.exe'))) { throw "Run this script from the extracted PickYourBrowser folder." }

# The small build needs the .NET 10 Desktop Runtime; the full build carries its own.
if (-not (Test-Path (Join-Path $src 'coreclr.dll'))) {
    $hasRuntime = $false
    try { $hasRuntime = (& dotnet --list-runtimes 2>$null) -match 'Microsoft\.WindowsDesktop\.App 10\.' } catch {}
    if (-not $hasRuntime) {
        Write-Host "This build needs the .NET 10 Desktop Runtime. Install it with:" -ForegroundColor Yellow
        Write-Host "  winget install Microsoft.DotNet.DesktopRuntime.10"
        Write-Host "or use the full (self-contained) download instead."
        exit 1
    }
}

Get-Process PickYourBrowser -ErrorAction SilentlyContinue | Stop-Process -Force
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -Path (Join-Path $src '*') -Destination $dest -Recurse -Force -Exclude 'install.ps1','install.cmd'

Write-Host "Registering with Windows..."
Start-Process -FilePath $exe -ArgumentList '--register' -Wait

# Start menu shortcut (opens settings); drop the one older versions created
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Pick your browser.lnk') -ErrorAction SilentlyContinue
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'PickYourBrowser.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.Arguments = '--settings'
$s.WorkingDirectory = $dest
$s.IconLocation = "$exe,0"
$s.Description = 'Choose which browser opens each link'
$s.Save()

# Entry in Settings > Apps > Installed apps, so it can be uninstalled like any other app
$un = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PickYourBrowser'
New-Item -Path $un -Force | Out-Null
$ver = (Get-Item $exe).VersionInfo.ProductVersion
Set-ItemProperty $un DisplayName 'PickYourBrowser'
Set-ItemProperty $un DisplayVersion $ver
Set-ItemProperty $un Publisher 'PickYourBrowser'
Set-ItemProperty $un DisplayIcon "$exe,0"
Set-ItemProperty $un InstallLocation $dest
Set-ItemProperty $un UninstallString "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dest\uninstall.ps1`""
Set-ItemProperty $un NoModify 1 -Type DWord
Set-ItemProperty $un NoRepair 1 -Type DWord

Write-Host "Installed to $dest" -ForegroundColor Green
Write-Host "Next: pick your browsers, then use 'Open Windows default apps settings' in the app to make it your default browser."
Start-Process -FilePath $exe -ArgumentList '--settings'
