# Measures the exported app against statement 51 of docs/intent/INTENT.md: the processor time that reading WMI takes, that of the whole app in view,
# in the background and minimised, and its memory. Over a target is a warning, over a ceiling fails.
#   pwsh app/measure.ps1 -Exe <CimCity.exe> [-Out <dir>] [-Seconds 60] [-View 3d|2d] [-Scale 1]
# Every share is of all the processor's cores. Statement 51 is about a PC with four, which is what CI's runners have.
# -Scale makes every limit that many times as high: CI runs it with a tiny one too, and that has to fail.
# It needs an unlocked desktop, and the app's window in front for a while: leave the PC alone until it ends. It sends no mouse or keyboard input.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-measure", [int]$Seconds = 60, [ValidateSet('', '3d', '2d')][string]$View = '', [double]$Scale = 1, [int]$TimeoutSec = 180)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Mw {
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int how);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", EntryPoint="SystemParametersInfoW")] public static extern bool Ask(uint what, uint n, out int value, uint how);
}
"@
Add-Type -AssemblyName System.Windows.Forms
# From statement 51: target and ceiling, in percent, and for memory in MB.
$limits = [ordered]@{ 'reading WMI' = 2, 4; 'the app in view' = 10, 20; 'the app in the background' = 1, 2; 'the app minimised' = 1, 2; 'memory' = 1024, 2048 }
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path; $name = [IO.Path]::GetFileNameWithoutExtension($Exe); $cores = [Environment]::ProcessorCount
$log = "$env:LOCALAPPDATA\CimCity\app.log"; $own = "$env:APPDATA\CimCity\settings.json"; $results = [Collections.Generic.List[object]]::new(); $failed = 0
function Mine { @(Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
function LogText { if (-not (Test-Path $log)) { return '' }; $s = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $r = [IO.StreamReader]::new($s); try { $r.ReadToEnd() } finally { $r.Dispose() } }
function Await($what, $sec, [scriptblock]$until) { $w = [Diagnostics.Stopwatch]::StartNew(); while (-not (& $until)) { if ($w.Elapsed.TotalSeconds -gt $sec) { throw "$what didn't happen in $sec s. The log ends: $((LogText) -split '\n' | Select-Object -Last 4)" }; Start-Sleep -Milliseconds 300 } }
# The processor time of each process of WMI so far, for every program on the PC: the service and its providers. Win32_Process tells it to a standard user too.
function Wmi { $t = @{}; $svc = (Get-CimInstance Win32_Service -Filter "Name='winmgmt'").ProcessId
  foreach ($p in Get-CimInstance Win32_Process -Filter "Name='WmiPrvSE.exe' OR ProcessId=$svc") { $t["$($p.ProcessId) $($p.CreationDate.Ticks)"] = ($p.KernelModeTime + $p.UserModeTime) / 1e7 }; $t }
function Measure-State($app, $sec) {
  $w0 = Wmi; $a0 = if ($app) { $app.Refresh(); $app.TotalProcessorTime.TotalSeconds }; $clock = [Diagnostics.Stopwatch]::StartNew(); $most = 0; $aside = 0
  while ($clock.Elapsed.TotalSeconds -lt $sec) { Start-Sleep 1; if ($app) { $app.Refresh(); if ($app.HasExited) { throw 'the app has ended' }; $most = [Math]::Max($most, $app.WorkingSet64); $aside = [Math]::Max($aside, $app.PrivateMemorySize64) } }
  $sec = $clock.Elapsed.TotalSeconds; $a1 = if ($app) { $app.TotalProcessorTime.TotalSeconds }; $w1 = Wmi
  $wmi = 0; foreach ($k in $w1.Keys) { $wmi += $w1[$k] - ($w0[$k] ?? 0) }
  @{ app = if ($app) { ($a1 - $a0) / $sec / $cores * 100 } else { 0 }; wmi = $wmi / $sec / $cores * 100; memory = $most / 1MB; aside = $aside / 1MB }
}
function Judge($what, $value, $unit, $note) {
  $target, $ceiling = $limits[$what] | ForEach-Object { $_ * $Scale }
  $verdict = if ($value -gt $ceiling) { $script:failed++; 'FAIL' } elseif ($value -gt $target) { 'WARN' } else { 'PASS' }
  $results.Add([pscustomobject]@{ what = $what; value = [Math]::Round($value, 2); target = $target; ceiling = $ceiling; verdict = $verdict; note = $note })
  '{0} {1}: {2:N1}{3}, target {4}{3}, ceiling {5}{3}{6}' -f $verdict, $what, $value, $unit, $target, $ceiling, $(if ($note) { " ($note)" })
}
if (Mine) { throw 'CIM City is open already: close it first' }
if ($View -and (Test-Path $own)) { throw "$own is yours: run this without -View" }
try {
  if ($View) { New-Item -ItemType Directory -Force (Split-Path $own) | Out-Null; [IO.File]::WriteAllText($own, "{`"view`": `"$View`"}") }
  $quiet = Measure-State $null 20   # what WMI does without the app
  $start = Get-Date
  [void][Diagnostics.Process]::Start($Exe)
  Await 'the city' $TimeoutSec { (Test-Path $log) -and (Get-Item $log).LastWriteTime -ge $start -and (LogText) -match 'city drawn in|be drawn:|be laid out:|read failed' }
  $app = Mine | Sort-Object StartTime | Select-Object -Last 1; $null = $app.Handle; $h = $app.MainWindowHandle
  if ((LogText) -notmatch 'city drawn in') { throw 'the city was not drawn' }
  # Minimised and up again is how a program that isn't in front itself may bring a window there.
  function Bring($w) { [void][Mw]::ShowWindow($w, 6); Start-Sleep 1; [void][Mw]::ShowWindow($w, 9); [void][Mw]::SetForegroundWindow($w) }
  Bring $h; Start-Sleep 5
  $front = [Mw]::GetForegroundWindow() -eq $h
  $inView = Measure-State $app $Seconds
  if (-not $front -or [Mw]::GetForegroundWindow() -ne $h) { throw 'its window did not stay in front, so this was not the app in view' }
  if ((LogText).TrimEnd() -match 'paused: [^\n]*$') { throw 'the app was paused while its window was in front' }
  $other = [Windows.Forms.Form]@{ Text = 'Another program'; Width = 400; Height = 200 }; $other.Show(); Bring $other.Handle; [Windows.Forms.Application]::DoEvents()
  Await 'pausing in the background' 20 { (LogText).TrimEnd() -match 'paused: [^\n]*$' }
  Start-Sleep 8; $back = Measure-State $app ([Math]::Max(20, $Seconds / 2))
  [void][Mw]::ShowWindow($h, 6); Start-Sleep 5; $small = Measure-State $app ([Math]::Max(20, $Seconds / 2))
  $how = if ((LogText) -match 'drawing in ([^\r\n]*)') { $Matches[1] }
  $moving = 1; [void][Mw]::Ask(0x1042, 0, [ref]$moving, 0)   # whether Windows shows animations. Without them the cars stand still, and that costs less
  "$cores cores, $how, Windows' animations $($moving ? 'on' : 'off, so nothing moved by itself')"
  Judge 'reading WMI' ([Math]::Max(0, $inView.wmi - $quiet.wmi)) '%' ('{0:N1}% with the app, {1:N1}% without' -f $inView.wmi, $quiet.wmi)
  Judge 'the app in view' $inView.app '%'
  Judge 'the app in the background' $back.app '%' ('and WMI {0:N1}%' -f $back.wmi)
  Judge 'the app minimised' $small.app '%' ('and WMI {0:N1}%' -f $small.wmi)
  Judge 'memory' ([Math]::Max($inView.memory, $back.memory)) ' MB' ('{0:N0} MB set aside' -f $inView.aside)
} catch { $failed++; "FAIL it could be measured: $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)"; $results.Add([pscustomobject]@{ what = 'it could be measured'; verdict = 'FAIL'; note = $_.Exception.Message }) }
finally {
  if ($other) { $other.Dispose() }
  foreach ($q in Mine) { [void]$q.CloseMainWindow(); if (-not $q.WaitForExit(15000)) { $q.Kill() } }
  if ($View) { Remove-Item $own -ErrorAction SilentlyContinue }
  if (Test-Path $log) { Copy-Item $log "$Out\app.log"; (LogText) -split '\r?\n' -match 'frames drawn' }
  ConvertTo-Json @{ machine = $env:COMPUTERNAME; cores = $cores; animations = [bool]$moving; seconds = $Seconds; drawing = $how; results = $results } -Depth 4 | Set-Content "$Out\measure.json"
}
exit [int][bool]$failed
