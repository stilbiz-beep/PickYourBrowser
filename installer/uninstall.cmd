@echo off
rem Removes PickYourBrowser. Add -RemoveSettings after the script name to also delete your settings.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
pause
