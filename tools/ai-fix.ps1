param(
    [int]$Rounds = 1,
    [switch]$Push,
    [string]$PlanFile = "",
    [string]$OutDir = "artifacts",
    [int]$MaxFiles = 3,
    [int]$MaxFileKB = 200
)

# 让模型给出整文件替换方案，应用后重新编译；仍然失败就把错误喂回去再来一轮
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

$base = $env:AI_BASE_URL
if ([string]::IsNullOrWhiteSpace($base)) { $base = "https://api.deepseek.com/v1" }
$model = $env:AI_MODEL
if ([string]::IsNullOrWhiteSpace($model)) { $model = "deepseek-chat" }
$key = $env:AI_API_KEY

if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Force -Path $OutDir | Out-Null }

$reportPath = Join-Path $OutDir "fix-report.md"
$patchPath = Join-Path $OutDir "fix.patch"

function Read-Limited([string]$name, [int]$max) {
    $p = Join-Path $OutDir $name
    if (-not (Test-Path $p)) { return "(missing)" }
    $t = Get-Content -Path $p -Raw -Encoding UTF8
    if ($null -eq $t) { return "(empty)" }
    if ($t.Length -gt $max) { return $t.Substring($t.Length - $max) }
    return $t
}

function Get-CodeBundle([int]$max) {
    $p = Join-Path $OutDir "code-bundle.md"
    if (-not (Test-Path $p)) { return "(missing)" }
    $t = Get-Content -Path $p -Raw -Encoding UTF8
    if ($null -eq $t) { return "(empty)" }
    if ($t.Length -gt $max) { return $t.Substring(0, $max) }
    return $t
}

function Ask-AI([string]$system, [string]$user) {
    $body = @{
        model       = $model
        temperature = 0.1
        max_tokens  = 4000
        messages    = @(
            @{ role = "system"; content = $system },
            @{ role = "user"; content = $user }
        )
    } | ConvertTo-Json -Depth 8

    $url = $base.TrimEnd("/") + "/chat/completions"
    $resp = Invoke-RestMethod -Uri $url -Method Post -Headers @{ Authorization = "Bearer $key" } `
        -ContentType "application/json; charset=utf-8" `
        -Body ([System.Text.Encoding]::UTF8.GetBytes($body)) -TimeoutSec 600
    return [string]$resp.choices[0].message.content
}

function Parse-Plan([string]$text) {
    $t = $text.Trim()
    $m = [regex]::Match($t, '(?s)```(?:json)?\s*(\{.*\})\s*```')
    if ($m.Success) { $t = $m.Groups[1].Value }
    $start = $t.IndexOf("{")
    $end = $t.LastIndexOf("}")
    if ($start -lt 0 -or $end -le $start) { throw "no json object in response" }
    $json = $t.Substring($start, $end - $start + 1)
    return $json | ConvertFrom-Json
}

function Apply-Plan($plan) {
    $changed = @()
    if (-not $plan.files) { return $changed }
    $count = 0
    foreach ($f in $plan.files) {
        if ($count -ge $MaxFiles) { break }
        $rel = [string]$f.path
        if ([string]::IsNullOrWhiteSpace($rel)) { continue }
        $rel = $rel.Replace("/", "\").TrimStart("\")
        if ($rel -match "\.\.|^[A-Za-z]:") { continue }
        if ($rel -notmatch "^(src|tools)\\") { continue }
        if ([string]::IsNullOrEmpty($f.content)) { continue }
        if ($f.content.Length -gt $MaxFileKB * 1024) { continue }

        $dest = Join-Path $root $rel
        $dir = Split-Path -Parent $dest
        if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        [IO.File]::WriteAllText($dest, [string]$f.content, (New-Object System.Text.UTF8Encoding($true)))
        $changed += $rel
        $count++
    }
    return $changed
}

$systemPrompt = @"
你是 C# / WinForms 工程师，负责根据失败日志修复仓库里的源码。

只输出一个 JSON 对象，不要输出解释文字，格式：
{"summary": "一句话说明改了什么", "files": [{"path": "src/Teacher/xxx.cs", "content": "完整文件内容"}]}

要求：
- path 用仓库根目录下的相对路径，只允许 src/ 和 tools/ 下的文件。
- content 必须是完整文件，不要用 diff、不要省略。
- 一次最多改 $MaxFiles 个文件，单文件不超过 $MaxFileKB KB。
- 优先最小修改，不要重构无关代码。
- 验证已经通过时，只做低风险的小改进（健壮性、资源释放、边界处理）；没有必要时 files 返回空数组。
- 无法确定原因时，files 返回空数组，并在 summary 里说明需要人工确认。
"@

$applied = @()
$log = New-Object System.Text.StringBuilder
[void]$log.AppendLine("# AI 修复记录`r`n")

for ($round = 1; $round -le [Math]::Max(1, $Rounds); $round++) {
    [void]$log.AppendLine("## 第 $round 轮`r`n")

    if ($PlanFile) {
        $text = Get-Content -Path $PlanFile -Raw -Encoding UTF8
    } else {
        if ([string]::IsNullOrWhiteSpace($key)) {
            [void]$log.AppendLine("未设置 AI_API_KEY，跳过。")
            break
        }
        $context = @"
## 上一次验证结论
$(Read-Limited "verdict.txt" 200)

## 编译日志
```
$(Read-Limited "build.log" 10000)
```

## 安装结果
```json
$(Read-Limited "install.json" 3000)
```

## 运行探针
```json
$(Read-Limited "runtime.json" 12000)
```

## 源码摘要
$(Get-CodeBundle 30000)
"@
        if ($applied.Count -gt 0) {
            $context += "`r`n## 上一轮已修改`r`n" + (($applied | Select-Object -Unique) -join ", ")
        }
        if ($round -gt 1) {
            $prevLog = Get-Content (Join-Path $OutDir "build.log") -Raw -Encoding UTF8
            $context += "`r`n## 上一轮编译输出`r`n" + '```' + "`r`n" + $prevLog + "`r`n" + '```'
        }
        $text = Ask-AI $systemPrompt $context
    }

    try {
        $plan = Parse-Plan $text
    } catch {
        [void]$log.AppendLine("解析失败：" + $_.Exception.Message)
        break
    }

    [void]$log.AppendLine("摘要：" + $plan.summary)
    $changed = Apply-Plan $plan
    $applied += $changed
    if ($changed.Count -eq 0) {
        [void]$log.AppendLine("没有需要修改的文件。")
        break
    }
    [void]$log.AppendLine("修改：" + ($changed -join ", "))
    [void]$log.AppendLine("")

    $code = 0
    try {
        & (Join-Path $root "build.ps1") *>&1 | Tee-Object -FilePath (Join-Path $OutDir "build.log")
        $code = $LASTEXITCODE
        if ($null -eq $code) { $code = 0 }
    } catch {
        $_ | Out-String | Tee-Object -FilePath (Join-Path $OutDir "build.log") -Append
        $code = 1
    }
    "BUILD_EXIT=$code" | Out-File (Join-Path $OutDir "build.status") -Encoding utf8
    [void]$log.AppendLine("重新编译退出码：" + $code)
    if ($code -eq 0) { break }
}

$log.ToString() | Out-File -FilePath $reportPath -Encoding utf8

function Invoke-Git([string[]]$gitArgs) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        return (& git @gitArgs 2>&1 | Out-String)
    } finally {
        $ErrorActionPreference = $old
    }
}

$diff = Invoke-Git @("diff", "--binary")
$diff | Out-File -FilePath $patchPath -Encoding utf8

if ($env:GITHUB_STEP_SUMMARY -and (Test-Path $reportPath)) {
    Get-Content $reportPath -Raw -Encoding UTF8 | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Encoding utf8 -Append
}

if ($Push -and $diff.Trim().Length -gt 0) {
    $branch = "ai-fix/run-$env:GITHUB_RUN_NUMBER"
    Invoke-Git @("checkout", "-b", $branch) | Out-Null
    Invoke-Git @("add", "-A") | Out-Null
    Invoke-Git @("-c", "user.name=ai-fix", "-c", "user.email=ai-fix@users.noreply.github.com",
                 "commit", "-m", "AI fix: run $env:GITHUB_RUN_NUMBER") | Out-Null
    Invoke-Git @("push", "origin", $branch) | Out-Null
    if ($LASTEXITCODE -eq 0) {
        "已推送到分支 $branch" | Out-File -FilePath $reportPath -Encoding utf8 -Append
    }
}

exit 0
