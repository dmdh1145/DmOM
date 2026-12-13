# DmOM · mkp224o 挖矿进度可视化
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File mine-progress.ps1 -Prefix dmdh -Count 10
#   powershell -NoProfile -ExecutionPolicy Bypass -File mine-progress.ps1 -Prefix dmdhxy -Count 1 -MaxSeconds 60
# 只读取 mkp224o 的统计输出，不修改工具，不上传任何内容。

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Prefix,
    [int]$Count = 1,
    [int]$Threads = 3,
    [string]$OutDir,
    [int]$MaxSeconds = 0,
    [string]$Exe = 'C:\Users\Administrator\dmdh-build\mkp224o-master\mkp224o.exe'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $Exe)) { throw "mkp224o 不存在: $Exe" }
if (-not $OutDir) { $OutDir = Join-Path (Get-Location) ('vanity-' + $Prefix) }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$stdout = Join-Path $env:TEMP ("mine-" + [guid]::NewGuid().ToString('N') + ".out")
$stderr = Join-Path $env:TEMP ("mine-" + [guid]::NewGuid().ToString('N') + ".err")
$outOffset = 0
$errOffset = 0
$found = 0
$speed = 0.0
$candidates = 0.0

$argList = @('-d', $OutDir, '-n', $Count, '-t', $Threads, '-S', '1', $Prefix)
$proc = Start-Process -FilePath $Exe -ArgumentList $argList -NoNewWindow -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr

$expected = [math]::Pow(32, $Prefix.Length)
$start = Get-Date

function Format-Number([double]$n) {
    if ($n -ge 1e9) { return ('{0:N2}B' -f ($n / 1e9)) }
    if ($n -ge 1e6) { return ('{0:N2}M' -f ($n / 1e6)) }
    if ($n -ge 1e3) { return ('{0:N1}K' -f ($n / 1e3)) }
    return ('{0:N0}' -f $n)
}

Write-Host ("prefix={0}  count={1}  threads={2}  expected={3}  out={4}" -f `
    $Prefix, $Count, $Threads, (Format-Number $expected), $OutDir) -ForegroundColor DarkGray

while (-not $proc.HasExited) {
    if ($MaxSeconds -gt 0 -and ((Get-Date) - $start).TotalSeconds -ge $MaxSeconds) {
        try { $proc.Kill() } catch { }
        break
    }

    Start-Sleep -Milliseconds 900

    $linesOut = @(Get-Content $stdout -ErrorAction SilentlyContinue)
    $linesErr = @(Get-Content $stderr -ErrorAction SilentlyContinue)
    if ($linesOut.Count -gt $outOffset) {
        for ($i = $outOffset; $i -lt $linesOut.Count; $i++) {
            if ($linesOut[$i] -match '\.onion\s*$') { $found++ }
        }
        $outOffset = $linesOut.Count
    }
    if ($linesErr.Count -gt $errOffset) {
        for ($i = $errOffset; $i -lt $linesErr.Count; $i++) {
            if ($linesErr[$i] -match 'calc/sec:([0-9.]+)') { $speed = [double]$matches[1] }
        }
        $errOffset = $linesErr.Count
    }

    $elapsed = ((Get-Date) - $start).TotalSeconds
    if ($speed -gt 0) { $candidates = $speed * $elapsed }
    if ($speed -le 0 -and $elapsed -lt 2) { continue }
    $prob = 1 - [math]::Exp(-$candidates / $expected)

    $need = [math]::Max(1, $Count - $found)
    $eta = if ($speed -gt 0) { ($need * $expected) / $speed } else { [double]::NaN }
    $etaText = if ([double]::IsNaN($eta)) { '--' }
                elseif ($eta -ge 3600) { '{0:N1}h' -f ($eta / 3600) }
                elseif ($eta -ge 60) { '{0:N1}m' -f ($eta / 60) }
                else { '{0:N0}s' -f $eta }

    $slots = 22
    $filled = [int][math]::Floor($slots * $prob)
    if ($filled -gt $slots) { $filled = $slots }
    $bar = ('=' * $filled) + ('-' * ($slots - $filled))

    Write-Host ("[{0}] {1,3}%  found {2,2}/{3,-2}  {4,7}/s  tried {5,8}  eta {6}" -f `
        $bar, [int]($prob * 100), $found, $Count, (Format-Number $speed), (Format-Number $candidates), $etaText)

    if ($found -ge $Count) { try { $proc.Kill() } catch { }; break }
}

try { if (-not $proc.HasExited) { $proc.WaitForExit(3000) | Out-Null } } catch { }

Write-Host ("done  found={0}  elapsed={1:N1}s  speed≈{2}/s" -f $found, ((Get-Date) - $start).TotalSeconds, (Format-Number $speed)) -ForegroundColor Green
Get-Content $stdout -ErrorAction SilentlyContinue | Where-Object { $_ -match '\.onion$' } | ForEach-Object { "  $_" }

Remove-Item $stdout, $stderr -Force -ErrorAction SilentlyContinue
