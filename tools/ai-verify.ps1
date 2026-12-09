param(
    [string]$Artifacts = "artifacts",
    [int]$MaxBuildLogChars = 14000,
    [int]$MaxCodeChars = 60000,
    [switch]$FailOnIssues
)

# 把构建、客户端清单、运行探针和源码摘要拼成一次请求，交给 OpenAI 兼容接口做判断
$ErrorActionPreference = "Stop"

$base = $env:AI_BASE_URL
if ([string]::IsNullOrWhiteSpace($base)) { $base = "https://api.deepseek.com/v1" }
$model = $env:AI_MODEL
if ([string]::IsNullOrWhiteSpace($model)) { $model = "deepseek-chat" }
$key = $env:AI_API_KEY

function Read-Head([string]$name, [int]$max) {
    $p = Join-Path $Artifacts $name
    if (-not (Test-Path $p)) { return "(missing)" }
    $t = Get-Content -Path $p -Raw -Encoding UTF8
    if ($null -eq $t -or $t.Length -eq 0) { return "(empty)" }
    if ($t.Length -gt $max) { return $t.Substring(0, $max) + "`r`n...(truncated)" }
    return $t
}

function Read-Tail([string]$name, [int]$max) {
    $p = Join-Path $Artifacts $name
    if (-not (Test-Path $p)) { return "(missing)" }
    $t = Get-Content -Path $p -Raw -Encoding UTF8
    if ($null -eq $t -or $t.Length -eq 0) { return "(empty)" }
    if ($t.Length -gt $max) { return "...(truncated)`r`n" + $t.Substring($t.Length - $max) }
    return $t
}

$buildLog = Read-Tail "build.log" $MaxBuildLogChars
$buildStatus = Read-Head "build.status" 2000
$clients = Read-Head "clients.json" 30000
$runtime = Read-Head "runtime.json" 30000
$install = Read-Head "install.json" 4000
$code = Read-Head "code-bundle.md" $MaxCodeChars

$system = @"
你是一名负责 C# 桌面项目的代码审查员。用户会给你一次自动构建的产物：编译日志、本机极域客户端版本清单、教师端模拟器的运行探针结果、部分源码。

请完成四件事：
1. 判断编译是否通过。失败时指出具体文件和原因，给出最小修改建议。
2. 对照客户端版本清单，看代码支持的协议版本与这些客户端是否存在明显缺口。
3. 判断运行探针：学生端是否启动、模拟器是否搜到学生、日志里有没有异常或端口冲突。
4. 检查源码中明显的缺陷：空引用、资源泄漏、线程安全问题、P/Invoke 签名错误、明显的逻辑漏洞。

输出要求：
- 用中文，分四个小节，每节先给结论再给依据，不要复述输入。
- 不确定的地方直接说“无法判断”，不要编造。
- 最后单独一行输出总评，格式必须是：VERDICT: PASS 或 VERDICT: FAIL
"@

$user = @"
## 编译状态
$buildStatus

## 编译日志（尾部）
```
$buildLog
```

## 客户端清单
```json
$clients
```

## 运行探针
```json
$runtime
```

## 安装结果
```json
$install
```

## 源码摘要
$code
"@

$reportPath = Join-Path $Artifacts "ai-report.md"

if ([string]::IsNullOrWhiteSpace($key)) {
    $msg = "未设置 AI_API_KEY，跳过 AI 分析。`r`n`r`n提示词和采集结果已经在 artifacts 目录里，可手动查看。"
    $msg | Out-File -FilePath $reportPath -Encoding utf8
    Write-Host $msg
    exit 0
}

$body = @{
    model       = $model
    temperature = 0.2
    max_tokens  = 2000
    messages    = @(
        @{ role = "system"; content = $system },
        @{ role = "user"; content = $user }
    )
} | ConvertTo-Json -Depth 8

$text = ""
try {
    $url = $base.TrimEnd("/") + "/chat/completions"
    $headers = @{ Authorization = "Bearer $key" }
    $raw = [System.Text.Encoding]::UTF8.GetBytes($body)
    $resp = Invoke-RestMethod -Uri $url -Method Post -Headers $headers `
        -ContentType "application/json; charset=utf-8" -Body $raw -TimeoutSec 300
    $text = $resp.choices[0].message.content
} catch {
    $text = "AI 请求失败：" + $_.Exception.Message
}

if ([string]::IsNullOrWhiteSpace($text)) { $text = "AI 没有返回内容。" }

$verdict = "UNKNOWN"
if ($text -match "VERDICT\s*[:：]\s*(PASS|FAIL)") { $verdict = $Matches[1].ToUpper() }

if ($env:GITHUB_OUTPUT) {
    "verdict=$verdict" | Out-File -FilePath $env:GITHUB_OUTPUT -Encoding utf8 -Append
}
$verdict | Out-File -FilePath (Join-Path $Artifacts "verdict.txt") -Encoding utf8

$out = "# AI 验证报告`r`n`r`n- 模型：$model`r`n- 结论：$verdict`r`n`r`n$text`r`n"
$out | Out-File -FilePath $reportPath -Encoding utf8

Write-Host $text
if ($env:GITHUB_STEP_SUMMARY) {
    $out | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Encoding utf8 -Append
}

if ($FailOnIssues -and $verdict -eq "FAIL") { exit 1 }
exit 0
