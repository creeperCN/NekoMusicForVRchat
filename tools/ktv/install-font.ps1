# SPDX-License-Identifier: AGPL-3.0-only
[CmdletBinding()]
param(
    [switch]$AcceptMiSansLicense,
    [string]$Cache = 'D:\VRCmap-Assets\Ktv',
    [string]$Project = ''
)
$ErrorActionPreference = 'Stop'
if (!$AcceptMiSansLicense) { throw 'Read https://hyperos.mi.com/font/zh/download/ first. Pass -AcceptMiSansLicense only if you agree.' }
if (!$Project) {
    $Project = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
    if (Test-Path "$Project/NewYearEve/Assets/Ktv") { $Project = Join-Path $Project NewYearEve }
}
$dest = Join-Path $Project 'Assets/Ktv/MiSans-Medium.ttf'
if (!(Test-Path (Split-Path $dest))) { throw 'Copy Assets/Ktv to the Unity project first.' }
$expected = 'B03E98374E971594B0B7A9706D0704241F76E1B88556CDDA79C5039EF8A638D1'
if ((Test-Path $dest) -and (Get-FileHash $dest).Hash -ne $expected) { throw 'Existing MiSans differs. No files overwritten.' }
New-Item -ItemType Directory -Force -Path $Cache | Out-Null
$archive = Join-Path $Cache 'MiSans.zip'
if (!(Test-Path $archive)) {
    Invoke-WebRequest 'https://hyperos.mi.com/font-download/MiSans.zip' -OutFile "$archive.part"
    Move-Item -LiteralPath "$archive.part" -Destination $archive
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
$file = Join-Path $Cache 'MiSans-Medium.ttf'
try {
    $entry = $zip.GetEntry('MiSans/ttf/MiSans-Medium.ttf')
    if (!$entry) { throw 'Xiaomi archive layout has changed.' }
    if (!(Test-Path $file)) { [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$file) }
} finally { $zip.Dispose() }
if ((Get-FileHash $file).Hash -ne $expected) { throw 'Unexpected MiSans version. Verify the original Xiaomi package.' }
if (!(Test-Path $dest)) { Copy-Item -LiteralPath $file -Destination $dest }
if (!(Test-Path "$dest.meta")) {
    Copy-Item -LiteralPath "$PSScriptRoot/MiSans.import" -Destination "$dest.meta"
}
Write-Output "MiSans is ready at $dest"
