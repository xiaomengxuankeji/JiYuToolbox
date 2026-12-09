param(
    [string]$BaseUrl = "https://down.mxw2024.top",
    [string]$RemoteDir = "/杂货分享/极域电子教室",
    [string]$Versions = "2021",
    [string]$OutDir = "",
    [switch]$KeepZip
)

# 从 OpenList 镜像拉取极域客户端压缩包并解压，目录通过 JY_MIRROR_CACHE 传给后续步骤
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $env:RUNNER_TEMP "jy-clients"
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$apiBase = $BaseUrl.TrimEnd("/")

function Get-RemoteList {
    $body = @{ path = $RemoteDir; password = ""; page = 1; per_page = 100; refresh = $false } | ConvertTo-Json
    try {
        $r = Invoke-RestMethod -Uri "$apiBase/api/fs/list" -Method Post `
            -ContentType "application/json" -Body ([Text.Encoding]::UTF8.GetBytes($body)) -TimeoutSec 30
        if ($r -and $r.data) { return @($r.data.content) }
    } catch {
        Write-Host "list failed: $($_.Exception.Message)"
    }
    return @()
}

function Get-RawUrl([string]$name) {
    $body = @{ path = ($RemoteDir.TrimEnd("/") + "/" + $name); password = "" } | ConvertTo-Json
    try {
        $r = Invoke-RestMethod -Uri "$apiBase/api/fs/get" -Method Post `
            -ContentType "application/json" -Body ([Text.Encoding]::UTF8.GetBytes($body)) -TimeoutSec 30
        if ($r -and $r.data -and $r.data.raw_url) { return [string]$r.data.raw_url }
    } catch {
        Write-Host "get failed: $name $($_.Exception.Message)"
    }
    return ""
}

$remote = Get-RemoteList

if ($Versions -match "^(all|\*)$") {
    $wanted = @($remote | Where-Object { $_.name -match "\.zip$" } | ForEach-Object { $_.name -replace "\.zip$", "" })
} else {
    $wanted = @($Versions.Split(",") | ForEach-Object { $_.Trim() } | Where-Object { $_ })
}

$ready = @()
foreach ($v in $wanted) {
    $zipName = "$v.zip"
    if ($remote.Count -gt 0 -and -not ($remote | Where-Object { $_.name -eq $zipName })) {
        Write-Host "skip $v (not found on mirror)"
        continue
    }

    $dest = Join-Path $OutDir $v
    if (Test-Path $dest) {
        Write-Host "cached $v"
        $ready += $dest
        continue
    }

    $raw = Get-RawUrl $zipName
    if ([string]::IsNullOrWhiteSpace($raw)) {
        Write-Host "skip $v (no download url)"
        continue
    }

    $zip = Join-Path $OutDir $zipName
    $url = $apiBase + $raw
    Write-Host "download $v"
    & curl.exe -sS -L --ssl-no-revoke --fail --retry 3 --retry-delay 3 --connect-timeout 30 -o $zip $url
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $zip)) {
        Write-Host "download failed: $v"
        if (Test-Path $zip) { Remove-Item $zip -Force -ErrorAction SilentlyContinue }
        continue
    }

    try {
        Expand-Archive -Path $zip -DestinationPath $dest -Force
        $ready += $dest
    } catch {
        Write-Host "extract failed: $v $($_.Exception.Message)"
    }

    if (-not $KeepZip) { Remove-Item $zip -Force -ErrorAction SilentlyContinue }
}

if ($env:GITHUB_ENV) {
    "JY_MIRROR_CACHE=$OutDir" | Out-File -FilePath $env:GITHUB_ENV -Encoding utf8 -Append
}

Write-Host "clients ready: $($ready.Count) -> $OutDir"
