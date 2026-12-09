param(
    [string[]]$Roots = @(),
    [string]$OutFile = "artifacts/clients.json",
    [int]$Depth = 6
)

# 扫描本机已安装或解压的极域目录，输出各版本主程序的版本信息，供 AI 比对协议实现
$ErrorActionPreference = "SilentlyContinue"

if ($Roots.Count -eq 0) {
    $Roots = @($env:JY_CLIENT_ROOT, $env:JY_CLIENT_2015, $env:JY_MIRROR_CACHE)
}
$Roots = @($Roots | Where-Object { $_ } | Select-Object -Unique)

$rootsInfo = @()
$filesInfo = @()
$seen = @{}

foreach ($root in $Roots) {
    if ([string]::IsNullOrWhiteSpace($root)) { continue }

    if (-not (Test-Path $root)) {
        $rootsInfo += [pscustomobject]@{ root = $root; exists = $false; folders = @() }
        continue
    }

    $folders = @()
    Get-ChildItem -Path $root -Directory -Depth 2 -ErrorAction SilentlyContinue |
        ForEach-Object { $folders += $_.FullName }

    $rootsInfo += [pscustomobject]@{ root = $root; exists = $true; folders = $folders }

    $exes = Get-ChildItem -Path $root -Recurse -Depth $Depth -Filter *.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^(StudentMain|TeacherMain|Student|Teacher)' }

    foreach ($e in $exes) {
        if ($seen.ContainsKey($e.FullName)) { continue }
        $seen[$e.FullName] = $true
        $vi = $null
        try { $vi = $e.VersionInfo } catch { }

        $filesInfo += [pscustomobject]@{
            path        = $e.FullName
            file        = $e.Name
            size        = $e.Length
            modified    = $e.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")
            fileVersion = if ($vi) { $vi.FileVersion } else { "" }
            product     = if ($vi) { $vi.ProductName } else { "" }
            description = if ($vi) { $vi.FileDescription } else { "" }
            company     = if ($vi) { $vi.CompanyName } else { "" }
            installer   = if ($vi) { [bool]($vi.FileDescription -match "Installer") } else { $false }
        }
    }
}

$result = [pscustomobject]@{
    generated = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
    roots     = $rootsInfo
    files     = $filesInfo
}

$dir = Split-Path -Parent $OutFile
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }

$result | ConvertTo-Json -Depth 6 | Out-File -FilePath $OutFile -Encoding utf8
Write-Host "clients: $($filesInfo.Count) exe(s) -> $OutFile"
