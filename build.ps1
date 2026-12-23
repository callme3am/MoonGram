# Makes MoonGram from an official AyuGram.zip: own name, icon and glass theme. Uses only what ships with Windows.
param([string]$Source = "$env:USERPROFILE\Desktop\AyuGram.zip", [switch]$HideAbout, [switch]$BuiltInTheme)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$exe = Join-Path $PSScriptRoot 'MoonGram.exe'
if (Get-Process MoonGram -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) { throw 'Close MoonGram first' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# program files; the login in TelegramForcePortable is never touched
$zip = [IO.Compression.ZipFile]::OpenRead($Source)
foreach ($pair in @('AyuGram.exe', 'MoonGram.exe'), @('modules/x64/d3d/d3dcompiler_47.dll', 'modules\x64\d3d\d3dcompiler_47.dll')) {
    $to = Join-Path $PSScriptRoot $pair[1]
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($pair[0]), $to, $true)
}
$zip.Dispose()
New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'TelegramForcePortable') | Out-Null

Add-Type -TypeDefinition ([IO.File]::ReadAllText("$src\Patch.cs")) -ReferencedAssemblies System.Drawing
$icons = [MoonPatch]::WindowIcon($exe, "$src\app.ico", 30478, '19fc2fcfe1dd2af95c726b2d7195635b1d857ee2b77e3393210c8b2e2328b8f7', 9976, 'be7d2f6c20065eff8c9b7cbbee4d1cbb9598464746d5498683983b2c60689022', "$src\app.svg", 2218, '0419a89f1107fae21fa569a054698e7f7f5468fceb25f6b331b5dabf4af05024')
if ($icons -ne 3) { Write-Warning "Window icon: replaced $icons of 3, this AyuGram version has other pictures" }
$texts = [MoonPatch]::Texts($exe)
"Texts replaced: $texts"
"Settings page (2 expected): $([MoonPatch]::Page($exe))"
"Logo in the title bar: $([MoonPatch]::Header($exe, "$src\header.png"))"
"Moon in the tray: $([MoonPatch]::ColorTray($exe))"
"Quiet defaults: $([MoonPatch]::QuietDefaults($exe))"
# About shows the authors and the licence: hide it only in a personal copy, not in one given to others
if ($HideAbout) { "About hidden: $([MoonPatch]::HideAbout($exe))" }
"Footer is plain text: $([MoonPatch]::PlainFooter($exe))"
$names = [MoonPatch]::Rename($exe)
"Names replaced: $names"
if ($names -lt 21) { Write-Warning 'Some places still say AyuGram, this version keeps the name differently' }
[MoonPatch]::Apply($exe, "$src\app.ico", (Get-Item $exe).VersionInfo.LegalCopyright)

Add-Type -TypeDefinition ([IO.File]::ReadAllText("$src\Theme.cs")) -ReferencedAssemblies System.Drawing
$theme = Join-Path $PSScriptRoot 'MoonGram.tdesktop-theme'
$parts = @{
    'colors.tdesktop-theme' = [Text.Encoding]::UTF8.GetBytes([MoonTheme]::Palette([IO.File]::ReadAllText("$src\night.palette")))
    'background.png'        = [MoonTheme]::Background(1600, 1000)
}
$file = [IO.File]::Create($theme)
$out = New-Object IO.Compression.ZipArchive $file, 'Create'
foreach ($name in $parts.Keys) { $e = $out.CreateEntry($name).Open(); $e.Write($parts[$name], 0, $parts[$name].Length); $e.Dispose() }
$out.Dispose(); $file.Dispose()
# the glass theme from the very first start, for a copy given to others
if ($BuiltInTheme) { "Theme built in: $([MoonPatch]::BuiltInTheme($exe, $theme))" }
Get-Item $exe, $theme | Select-Object FullName, Length
# translations with the MoonGram name; the program looks for them from its data folder,
# which is TelegramForcePortable when that folder exists and the program folder otherwise
foreach ($to in "$PSScriptRoot\modules\lang", "$PSScriptRoot\TelegramForcePortable\modules\lang") {
    New-Item -ItemType Directory -Force $to | Out-Null
    Copy-Item "$PSScriptRoot\src\lang\*.json" $to -Force
}
