param(
    [string]$OutFile = "artifacts/code-bundle.md",
    [int]$MaxTotalKB = 140,
    [int]$MaxFileKB = 24
)

# 抽取协议实现和关键入口，拼成一份可读的文本，交给 AI 做代码审查
$ErrorActionPreference = "SilentlyContinue"

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$limit = $MaxTotalKB * 1024
$fileLimit = $MaxFileKB * 1024

$targets = @()
foreach ($pattern in @("src\Teacher\*.cs", "src\Injection\InjectCore*.cs",
                       "src\App\Program.cs", "src\Common\Native.cs")) {
    $targets += Get-ChildItem -Path (Join-Path $root $pattern) -ErrorAction SilentlyContinue
}

$sb = New-Object System.Text.StringBuilder
$total = 0
$used = @()

foreach ($f in ($targets | Sort-Object FullName)) {
    if ($total -ge $limit) { break }
    if ($used -contains $f.FullName) { continue }
    $used += $f.FullName

    $text = Get-Content -Path $f.FullName -Raw -Encoding UTF8
    if ($null -eq $text) { continue }

    $remain = [Math]::Min($fileLimit, $limit - $total)
    if ($text.Length -gt $remain) {
        $text = $text.Substring(0, $remain) + "`r`n// ... 已截断 ..."
    }

    [void]$sb.AppendLine("## " + $f.FullName.Substring($root.Length + 1))
    [void]$sb.AppendLine('```csharp')
    [void]$sb.AppendLine($text)
    [void]$sb.AppendLine('```')
    [void]$sb.AppendLine()
    $total += $text.Length
}

$dir = Split-Path -Parent $OutFile
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
$sb.ToString() | Out-File -FilePath $OutFile -Encoding utf8
Write-Host "code bundle: $total chars -> $OutFile"
