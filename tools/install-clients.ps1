param(
    [string]$Version = "",
    [string]$Installer = "",
    [string]$Dir = "C:\JYClient",
    [int]$TimeoutSec = 900,
    [switch]$DryRun,
    [string]$OutFile = "artifacts/install.json"
)

# 静默安装学生端，安装完把可执行文件路径通过 JY_INSTALLED_STUDENT 传给后续步骤
$ErrorActionPreference = "Stop"

$artifacts = Split-Path -Parent $OutFile
if (-not $artifacts) { $artifacts = "artifacts" }
if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Force -Path $artifacts | Out-Null }

$result = [ordered]@{
    status       = "skipped"
    version      = $Version
    installer    = ""
    engine       = ""
    arguments    = ""
    installDir   = ""
    studentExe   = ""
    exitCode     = -1
    error        = ""
}

function Save-Result {
    param($data)
    $data | ConvertTo-Json -Depth 6 | Out-File -FilePath $OutFile -Encoding utf8
    Write-Host "install: $($data.status) $($data.installDir)"
}

function Find-Installer([string]$ver) {
    $roots = @($env:JY_MIRROR_CACHE, $env:JY_CLIENT_ROOT, $env:JY_CLIENT_2015) |
             Where-Object { $_ -and (Test-Path $_) }
    $dirs = @()
    if ($ver) {
        foreach ($r in $roots) {
            $d = Join-Path $r $ver
            if (Test-Path $d) { $dirs += $d }
        }
    } else {
        foreach ($r in $roots) {
            $dirs += @(Get-ChildItem $r -Directory -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
        }
    }
    foreach ($d in $dirs) {
        $hit = Get-ChildItem -Path $d -Recurse -Depth 3 -Filter *.exe -ErrorAction SilentlyContinue |
               Where-Object { $_.Name -match "^Student" } |
               Where-Object { $_.VersionInfo.FileDescription -match "Installer" } |
               Select-Object -First 1
        if ($hit) { return $hit.FullName }
    }
    return ""
}

function Detect-Engine([string]$path) {
    $enc = [Text.Encoding]::GetEncoding(28591)
    $fs = [IO.File]::OpenRead($path)
    try {
        $buf = New-Object byte[] (8MB)
        $n = $fs.Read($buf, 0, $buf.Length)
        $s = $enc.GetString($buf, 0, $n)
    } finally {
        $fs.Close()
    }
    if ($s.IndexOf("Inno Setup", [StringComparison]::OrdinalIgnoreCase) -ge 0) { return "inno" }
    if ($s.IndexOf("Nullsoft", [StringComparison]::OrdinalIgnoreCase) -ge 0) { return "nsis" }
    return "unknown"
}

if ([string]::IsNullOrWhiteSpace($Installer)) {
    $Installer = Find-Installer $Version
}
if ([string]::IsNullOrWhiteSpace($Installer) -or -not (Test-Path $Installer)) {
    $result.status = "no-installer"
    $result.error = "student installer not found"
    Save-Result $result
    exit 0
}
$result.installer = $Installer

$engine = Detect-Engine $Installer
$result.engine = $engine
if ($engine -eq "unknown") {
    $result.status = "unknown-engine"
    $result.error = "silent switches not verified for this installer"
    Save-Result $result
    exit 0
}

$logPath = Join-Path (Resolve-Path $artifacts) "install.log"
if ($engine -eq "inno") {
    $result.arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG=`"$logPath`" /DIR=`"$Dir`""
} else {
    $result.arguments = "/S /D=$Dir"
}

if ($DryRun) {
    $result.status = "dry-run"
    Save-Result $result
    exit 0
}

$p = $null
try {
    $p = Start-Process -FilePath $Installer -ArgumentList $result.arguments -PassThru
} catch {
    $result.status = "failed"
    $result.error = $_.Exception.Message
    Save-Result $result
    exit 0
}

if (-not $p.WaitForExit($TimeoutSec * 1000)) {
    try { $p.Kill() } catch { }
    $result.status = "timeout"
    $result.error = "installer did not finish in $TimeoutSec seconds"
    Save-Result $result
    exit 0
}

$result.exitCode = $p.ExitCode

$student = Get-ChildItem -Path $Dir -Recurse -Depth 4 -Filter *.exe -ErrorAction SilentlyContinue |
           Where-Object { $_.Name -match "^(StudentMain|student)\.exe$" } |
           Select-Object -First 1
if (-not $student) {
    $keys = @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*",
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*"
    )
    foreach ($k in $keys) {
        $entry = Get-ItemProperty $k -ErrorAction SilentlyContinue |
                 Where-Object { $_.DisplayName -match "极域|Mythware" -and $_.InstallLocation } |
                 Select-Object -First 1
        if ($entry) {
            $student = Get-ChildItem -Path $entry.InstallLocation -Recurse -Depth 4 -Filter *.exe -ErrorAction SilentlyContinue |
                       Where-Object { $_.Name -match "^(StudentMain|student)\.exe$" } |
                       Select-Object -First 1
            if ($student) { break }
        }
    }
}

if ($student) {
    $result.status = "installed"
    $result.studentExe = $student.FullName
    $result.installDir = Split-Path $student.FullName
    if ($env:GITHUB_ENV) {
        "JY_INSTALLED_STUDENT=$($student.FullName)" | Out-File -FilePath $env:GITHUB_ENV -Encoding utf8 -Append
    }
} else {
    $result.status = "verify-failed"
    $result.error = "installer exited with $($p.ExitCode), StudentMain.exe not found"
}

Save-Result $result
exit 0
