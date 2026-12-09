param(
    [string]$StudentExe = "",
    [string]$Protocol = "auto",
    [string]$Version = "",
    [int]$Seconds = 60,
    [int]$Channel = 1,
    [switch]$Skip,
    [string]$OutFile = "artifacts/runtime.json"
)

# 启动一个学生端，再用 TeacherSimCore 发宣告，观察能否搜到学生
$ErrorActionPreference = "SilentlyContinue"

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$artifacts = Split-Path -Parent $OutFile
if (-not $artifacts) { $artifacts = "artifacts" }
if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Force -Path $artifacts | Out-Null }

$result = [ordered]@{
    status         = "skipped"
    studentExe     = $StudentExe
    protocol       = $Protocol
    seconds        = $Seconds
    channel        = $Channel
    probeExit      = -1
    probeStdout    = ""
    probeStderr    = ""
    probe          = $null
    error          = ""
}

function Save-Result {
    param($data)
    $data | ConvertTo-Json -Depth 8 | Out-File -FilePath $OutFile -Encoding utf8
    Write-Host "runtime: $($data.status) -> $OutFile"
}

if ($Skip) {
    $result.error = "workflow input skip_launch is true"
    Save-Result $result
    exit 0
}

# 自动找学生端
$searchRoots = @()
if ([string]::IsNullOrWhiteSpace($StudentExe) -and $env:JY_INSTALLED_STUDENT -and (Test-Path $env:JY_INSTALLED_STUDENT)) {
    $StudentExe = $env:JY_INSTALLED_STUDENT
}
if ([string]::IsNullOrWhiteSpace($StudentExe)) {
    if ($Version -and $env:JY_MIRROR_CACHE) {
        $pick = Join-Path $env:JY_MIRROR_CACHE $Version
        if (Test-Path $pick) { $searchRoots = @($pick) }
    }
    if ($searchRoots.Count -eq 0) {
        $searchRoots = @($env:JY_MIRROR_CACHE, $env:JY_CLIENT_ROOT, $env:JY_CLIENT_2015) |
                       Where-Object { $_ -and (Test-Path $_) }
    }
    $found = Get-ChildItem -Path $searchRoots -Recurse -Depth 6 -Filter *.exe -ErrorAction SilentlyContinue |
             Where-Object { $_.Name -match "^(StudentMain|student)\.exe$" } |
             Where-Object { -not ($_.VersionInfo.FileDescription -match "Installer") } |
             Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($found) { $StudentExe = $found.FullName }
}

if ([string]::IsNullOrWhiteSpace($StudentExe) -or -not (Test-Path $StudentExe)) {
    $installers = @()
    if ($searchRoots.Count -gt 0) {
        $installers = @(Get-ChildItem -Path $searchRoots -Recurse -Depth 6 -Filter *.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match "^student" -and $_.VersionInfo.FileDescription -match "Installer" })
    }
    $result.status = "student-not-found"
    if ($installers.Count -gt 0) {
        $result.error = "only installers found, set student_exe to a portable client"
    } else {
        $result.error = "StudentMain.exe not found under client roots"
    }
    Save-Result $result
    exit 0
}

$result.studentExe = $StudentExe

# 编译探针
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
$probe = Join-Path (Resolve-Path $artifacts) "RuntimeProbe.exe"
$teacher = Get-ChildItem -Path (Join-Path $root "src\Teacher") -Filter *.cs -ErrorAction SilentlyContinue |
           ForEach-Object { $_.FullName }
if ($teacher.Count -eq 0) {
    $result.status = "error"
    $result.error = "src/Teacher not found, run from repository root"
    Save-Result $result
    exit 0
}

& $csc /nologo /codepage:65001 /target:exe /optimize "/out:$probe" `
    (Join-Path $root "tools\RuntimeProbe\Program.cs") $teacher
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $probe)) {
    $result.status = "error"
    $result.error = "failed to build RuntimeProbe.exe"
    Save-Result $result
    exit 0
}

# 先清掉可能存在的学生端，避免抢同一个组播
Get-Process -Name StudentMain -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

$student = $null
try {
    $student = Start-Process -FilePath $StudentExe -WorkingDirectory (Split-Path $StudentExe) -PassThru
    $result.status = "running"
} catch {
    $result.status = "launch-failed"
    $result.error = $_.Exception.Message
    Save-Result $result
    exit 0
}

Start-Sleep -Seconds 8

$probeOut = Join-Path $artifacts "probe.json"
$probeSeconds = [Math]::Max(10, $Seconds)

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $probe
$psi.Arguments = "--mode `"$Protocol`" --channel $Channel --seconds $probeSeconds --out `"$probeOut`""
$psi.UseShellExecute = $false
$psi.CreateNoWindow = $true
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true

try {
    $p = New-Object System.Diagnostics.Process
    $p.StartInfo = $psi
    [void]$p.Start()
    if (-not $p.WaitForExit(($probeSeconds + 40) * 1000)) {
        try { $p.Kill() } catch { }
    }
    $result.probeExit = $p.ExitCode
    if ($p.HasExited) {
        $result.probeStdout = $p.StandardOutput.ReadToEnd()
        $result.probeStderr = $p.StandardError.ReadToEnd()
    }
} catch {
    $result.error = $_.Exception.Message
}

if (Test-Path $probeOut) {
    try { $result.probe = Get-Content -Path $probeOut -Raw -Encoding UTF8 | ConvertFrom-Json } catch { }
}

try {
    if ($student -and -not $student.HasExited) { Stop-Process -Id $student.Id -Force -ErrorAction SilentlyContinue }
} catch { }
Get-Process -Name StudentMain -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

if ($result.status -eq "running") { $result.status = "finished" }
Save-Result $result
exit 0
