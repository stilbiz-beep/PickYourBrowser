# Builds both downloads into .\dist (works on Windows, macOS or Linux with the .NET 10 SDK).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
$full  = Join-Path $dist 'PickYourBrowser'
$small = Join-Path $dist 'PickYourBrowser-small'
dotnet publish "$root/src/PickYourBrowser.csproj" -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -p:DebugType=none -o $full
dotnet publish "$root/src/PickYourBrowser.csproj" -c Release -r win-x64 --self-contained false -p:DebugType=none -o $small
foreach ($d in $full, $small) { Copy-Item "$root/installer/*" $d }
Compress-Archive "$full/*"  "$dist/PickYourBrowser-win-x64.zip" -Force
Compress-Archive "$small/*" "$dist/PickYourBrowser-win-x64-small.zip" -Force
