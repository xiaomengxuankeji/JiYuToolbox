param(
    [string]$InstallDir = "",
    [switch]$DryRun,
    [string]$OutFile = "artifacts/uninstall.json"
)

# 卸载上一步装上的学生端，优先用安装目录里的 unins000.exe，找不到再查注册表
$ErrorActionPreference = "SilentlyContinue"

$artifacts = Split-Path -Parent $OutFile
if (-not $artifacts) { $artifacts = "artifacts" }
if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Force -Path $artifacts | Out-Null }

$result = [ordered]@{
    status      = "skipped"
    installDir  = $InstallDir
    uninstaller = ""
    exitCode    = -1
    error       = ""
}

function Save-Result {
    param($data)
    $data | ConvertTo-Json -Depth 6 | Out-File -FilePath $OutFile -Encoding utf8
    Write-Host "uninstall: $($data.status)"
}

$dirs = @()
if ($InstallDir -and (Test-Path $InstallDir)) { $dirs += $InstallDir }

$keys = @(
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*",
    "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*"
)
foreach ($k in $keys) {
    Get-ItemProperty $k -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -match "极域|Mythware" } |
        ForEach-Object {
            if (-not $_.InstallLocation -or -not (Test-Path $_.InstallLocation)) { return }
            $probe = Get-ChildItem -Path $_.InstallLocation -Recurse -Depth 2 -Filter StudentMain.exe -ErrorAction SilentlyContinue |
                     Select-Object -First 1
            if ($probe) { $dirs += $_.InstallLocation }
        }
}
$dirs = @($dirs | Select-Object -Unique)

$unins = $null
foreach ($d in $dirs) {
    $hit = Get-ChildItem -Path $d -Filter "unins*.exe" -ErrorAction SilentlyContinue |
           Select-Object -First 1
    if ($hit) { $unins = $hit.FullName; break }
}

if (-not $unins) {
    $result.status = "not-found"
    $result.error = "uninstaller not found"
    Save-Result $result
    exit 0
}

$result.uninstaller = $unins
if ($DryRun) {
    $result.status = "dry-run"
    Save-Result $result
    exit 0
}

try {
    $p = Start-Process -FilePath $unins -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART" -PassThru
    [void]$p.WaitForExit(180000)
    $result.exitCode = $p.ExitCode
    $result.status = "done"
} catch {
    $result.status = "failed"
    $result.error = $_.Exception.Message
}

Save-Result $result
exit 0
