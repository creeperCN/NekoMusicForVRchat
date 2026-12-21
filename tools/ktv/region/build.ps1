# SPDX-License-Identifier: AGPL-3.0-only
param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = New-Item -ItemType Directory -Path $OutputDirectory -Force
$stage = New-Item -ItemType Directory -Path (Join-Path $root.FullName ('search-' + [guid]::NewGuid().ToString('N')))
$entry = New-Item -ItemType Directory -Path (Join-Path $stage.FullName 'region')
Copy-Item -LiteralPath "$PSScriptRoot/package.json","$PSScriptRoot/package-lock.json","$PSScriptRoot/../netease.mjs" -Destination $stage.FullName
Copy-Item -LiteralPath "$PSScriptRoot/start.mjs","$PSScriptRoot/check.mjs" -Destination $entry.FullName
Push-Location $stage.FullName
try {
    npm ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed' }
    # Search does not use ffprobe. Omit its multi-platform binaries from the archive.
    $archive = $stage.FullName + '.zip'
    tar.exe -a -cf $archive --exclude=node_modules/ffprobe-static/bin --exclude=node_modules/.bin package.json package-lock.json netease.mjs region node_modules
    if ($LASTEXITCODE -ne 0) { throw 'Archive failed' }
    Write-Output $archive
} finally { Pop-Location }
