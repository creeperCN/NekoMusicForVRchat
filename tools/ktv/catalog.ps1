# SPDX-License-Identifier: AGPL-3.0-only
# Only public metadata and the resolver's stable, same-origin media paths.
param([string[]]$Queries = @('新年','周杰伦','陈奕迅','孙燕姿','邓紫棋','纯音乐'), [int]$PerQuery = 3)
$ErrorActionPreference = 'Stop'
$origin = 'https://music.nekocore.cn'
$seen = @{}
$rows = foreach ($q in $Queries) {
    $json = @{query=$q} | ConvertTo-Json -Compress
    $reply = Invoke-RestMethod "$origin/api/music/search" -Method Post -Body ([Text.Encoding]::UTF8.GetBytes($json)) -ContentType 'application/json; charset=utf-8' -TimeoutSec 20
    if (!$reply.success) { Write-Warning "Search failed for $q ($($reply.message))"; continue }
    $count = 0
    foreach ($item in $reply.results) {
        $id = [int]$item.id
        if ($seen[$id] -or $id -le 0 -or !$item.playable -or $item.duration -lt 30) { continue }
        Start-Sleep -Milliseconds 700
        $file = Invoke-RestMethod "$origin/api/music/file/$id`?quality=hq" -TimeoutSec 30
        $path = $file.data.url
        if (!$file.success -or $path -cnotmatch "^/media/music/$id/[a-zA-Z0-9_-]+\.mp3$") { continue }
        $seen[$id] = $true
        [ordered]@{id=$id; title=[string]$item.title; artist=[string]$item.artist; seconds=[int]$item.duration; media=$path}
        if (++$count -ge $PerQuery) { break }
    }
}
if (!$rows) { throw 'No playable tracks' }
$project = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "../.."))
if (Test-Path "$project/NewYearEve/Assets/Ktv") { $project = Join-Path $project NewYearEve }
$dest = Join-Path $project "Assets/Ktv/catalog.json"
[IO.File]::WriteAllText($dest, (@{songs=@($rows)} | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))
Write-Output "$($rows.Count) tracks"
