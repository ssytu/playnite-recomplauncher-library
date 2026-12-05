# Builds the plugin and packs it as a .pext with Playnite's Toolbox.
# Uses the C# compiler that ships with Windows (.NET Framework 4.x): no SDK needed.
#   .\build.ps1             -> dist\RecompLauncherLibrary_<id>_<version>.pext
#   .\build.ps1 -Install    -> also copies the plugin into %APPDATA%\Playnite\Extensions (Playnite must be closed)
param(
    [string]$PlayniteDir = "$env:LOCALAPPDATA\Playnite",
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$out  = Join-Path $dist 'RecompLauncherLibrary'
$fx   = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319"
$csc  = "$fx\csc.exe"
$wpf  = "$fx\WPF"

if (-not (Test-Path "$PlayniteDir\Playnite.SDK.dll")) { throw "Playnite.SDK.dll not found in $PlayniteDir (use -PlayniteDir)." }
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null

$refs = @(
    "$PlayniteDir\Playnite.SDK.dll",
    "$PlayniteDir\Newtonsoft.Json.dll",
    "$PlayniteDir\netstandard.dll",
    "$fx\System.dll", "$fx\System.Core.dll", "$fx\System.Xaml.dll", "$fx\Microsoft.CSharp.dll",
    "$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll"
) | ForEach-Object { "/r:$_" }

& $csc /nologo /target:library /optimize+ /platform:anycpu /nowarn:1702 `
    "/out:$out\RecompLauncherLibrary.dll" @refs (Get-ChildItem "$root\src\*.cs").FullName
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

Copy-Item "$root\extension.yaml", "$root\icon.png", "$root\LICENSE" $out

# Pack with the official Toolbox (names the file <Id>_<version>.pext)
$toolbox = Join-Path $PlayniteDir 'Toolbox.exe'
Get-ChildItem $dist -Filter *.pext -ErrorAction SilentlyContinue | Remove-Item -Force
if (Test-Path $toolbox) {
    & $toolbox pack $out $dist
    if ($LASTEXITCODE -ne 0) { throw "Toolbox pack failed." }
} else {
    Write-Warning "Toolbox.exe not found, falling back to a plain zip."
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($out, (Join-Path $dist 'RecompLauncherLibrary.pext'))
}
Get-ChildItem $dist -Filter *.pext | ForEach-Object { Write-Host "OK -> $($_.FullName)" }

if ($Install) {
    $id   = (Select-String -Path "$root\extension.yaml" -Pattern '^Id:\s*(.+)$').Matches[0].Groups[1].Value.Trim()
    $dest = "$env:APPDATA\Playnite\Extensions\$id"
    if (Get-Process Playnite.DesktopApp, Playnite.FullscreenApp -ErrorAction SilentlyContinue) {
        throw "Close Playnite before installing."
    }
    New-Item -ItemType Directory -Force $dest | Out-Null
    Copy-Item "$out\*" $dest -Force
    Write-Host "Installed to $dest"
}
