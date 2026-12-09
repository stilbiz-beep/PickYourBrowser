; Inno Setup script for PickYourBrowser. Built by .github/workflows/release.yml:
;   ISCC /DAppVersion=1.0.3 /DSourceDir=<publish folder> installer\PickYourBrowser.iss
; Per-user install (no admin), same folder as install.ps1 uses, so the two can replace each other.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\PickYourBrowser"
#endif

[Setup]
AppId={{D2876FBA-F01B-40BF-9678-9A10FE7CEDA6}
AppName=PickYourBrowser
AppVersion={#AppVersion}
AppVerName=PickYourBrowser {#AppVersion}
AppPublisher=stilbiz-beep
AppPublisherURL=https://github.com/stilbiz-beep/PickYourBrowser
AppSupportURL=https://github.com/stilbiz-beep/PickYourBrowser/issues
DefaultDirName={localappdata}\Programs\PickYourBrowser
DisableDirPage=auto
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=PickYourBrowser-Setup-{#AppVersion}
SetupIconFile=..\src\Assets\app.ico
UninstallDisplayIcon={app}\PickYourBrowser.exe
UninstallDisplayName=PickYourBrowser
LicenseFile=..\LICENSE
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[InstallDelete]
; Leftovers from older script-based installs
Type: files; Name: "{userprograms}\Pick your browser.lnk"
Type: files; Name: "{app}\install.ps1"
Type: files; Name: "{app}\install.cmd"
Type: files; Name: "{app}\uninstall.ps1"
Type: files; Name: "{app}\uninstall.cmd"

[Registry]
; Remove the "Installed apps" entry written by install.ps1 so only this installer's entry remains
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\PickYourBrowser"; Flags: deletekey

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "install.ps1,install.cmd,uninstall.ps1,uninstall.cmd"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\PickYourBrowser"; Filename: "{app}\PickYourBrowser.exe"; Parameters: "--settings"; Comment: "Choose which browser opens each link"

[Run]
Filename: "{app}\PickYourBrowser.exe"; Parameters: "--register"; StatusMsg: "Registering PickYourBrowser with Windows..."; Flags: runhidden waituntilterminated
Filename: "{app}\PickYourBrowser.exe"; Parameters: "--settings"; Description: "Open PickYourBrowser settings to choose your browsers"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{app}\PickYourBrowser.exe"; Parameters: "--unregister"; RunOnceId: "Unregister"; Flags: runhidden waituntilterminated
