$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root "src"
$bin  = Join-Path $root "bin"
$deps = Join-Path $root "deps"
$csc  = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    Write-Host "csc.exe not found: $csc"
    exit 1
}

New-Item -ItemType Directory -Force -Path $bin | Out-Null

function Build-Host($name, $files) {
    $out = Join-Path $bin "$name.exe"
    $cscArgs = @("/nologo", "/codepage:65001", "/optimize", "/platform:x86", "/target:exe", "/out:$out") + $files
    & $csc @cscArgs
    if ($LASTEXITCODE -ne 0) { throw "$name build failed" }
    Write-Host "  $name.exe"
}

Write-Host "Building 32-bit hosts"
Build-Host "BroadcastHost32" @((Join-Path $src "Hosts\BroadcastHost.cs"))
Build-Host "FileCastHost32" @((Join-Path $src "Hosts\FileCastHost.cs"))
Build-Host "InjectHelper32" @(
    (Join-Path $src "Hosts\InjectHelperProgram.cs"),
    (Join-Path $src "Injection\InjectCore.Part1.cs"),
    (Join-Path $src "Injection\InjectCore.Part2.cs"),
    (Join-Path $src "Injection\ModuleInfo.cs")
)

$res = @(
    "/resource:$bin\BroadcastHost32.exe,BroadcastHost32.exe",
    "/resource:$bin\FileCastHost32.exe,FileCastHost32.exe",
    "/resource:$bin\InjectHelper32.exe,InjectHelper32.exe"
)

$optional = @("bundle.bin", "LibNET30.dll", "msvcr80.dll", "msvcp80.dll",
              "wd64.dll", "wd32.dll", "wd64.sys", "wd32.sys", "wd_license.txt")
foreach ($n in $optional) {
    $p = Join-Path $deps $n
    if (Test-Path $p) {
        $res += "/resource:$p,$n"
        Write-Host "  pack $n"
    }
}

$main = Get-ChildItem $src -Recurse -Filter *.cs |
        Where-Object { $_.DirectoryName -notlike '*\Hosts' } |
        ForEach-Object { $_.FullName }

$outExe = Join-Path $bin "JiYuToolbox.exe"
$cscArgs = @("/nologo", "/codepage:65001", "/optimize", "/target:winexe",
             "/platform:anycpu", "/win32manifest:$src\app.manifest",
             "/out:$outExe") + $res + $main

Write-Host "Building main executable"
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    Write-Host "main build failed"
    exit 1
}

Write-Host "Output: $outExe"
