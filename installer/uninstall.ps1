# Removes "PickYourBrowser" for the current user. Your settings in %APPDATA%\PickYourBrowser are kept
# unless you pass -RemoveSettings.
param([switch]$RemoveSettings)
$ErrorActionPreference = 'Continue'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\PickYourBrowser'
$exe  = Join-Path $dest 'PickYourBrowser.exe'

Get-Process PickYourBrowser -ErrorAction SilentlyContinue | Stop-Process -Force
if (Test-Path $exe) { Start-Process -FilePath $exe -ArgumentList '--unregister' -Wait }
foreach ($n in 'PickYourBrowser.lnk','Pick your browser.lnk') { Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) $n) -ErrorAction SilentlyContinue }
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PickYourBrowser' -Recurse -ErrorAction SilentlyContinue
if ($RemoveSettings) { Remove-Item (Join-Path $env:APPDATA 'PickYourBrowser') -Recurse -Force -ErrorAction SilentlyContinue }

# The script lives inside the folder it deletes, so remove the folder from a separate process once we exit.
Start-Process -WindowStyle Hidden -FilePath cmd.exe -ArgumentList "/c timeout /t 2 >nul & rmdir /s /q `"$dest`""
Write-Host "PickYourBrowser was removed. Windows will ask you to pick another default browser the next time you open a link."
