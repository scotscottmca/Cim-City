# Trial driver for issue #100: starts the exported smoke app in its test mode and checks from outside what the app can't
# vouch for itself: a window Windows shows, a clean exit code, no process left. Exits 1 if any check fails.
#   pwsh tests/engine-smoke/drive.ps1 -Exe <CimCitySmoke.exe> [-Out <dir>] [-OsClick] [-AppArgs '--force-2d']
# -OsClick also sends one real mouse click with SendInput, so it moves the pointer and needs an unlocked desktop.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-drive", [switch]$OsClick, [string]$AppArgs = '', [int]$TimeoutSec = 60)
$ErrorActionPreference = 'Stop'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Os {
  [StructLayout(LayoutKind.Sequential)] public struct Pt { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] public struct Mouse { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] public struct In { public uint type; public Mouse m; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref Pt p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out Pt p);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, In[] i, int size);
  public static uint Click() { var a = new In[2]; a[0].m.flags = 2; a[1].m.flags = 4; return SendInput(2, a, Marshal.SizeOf(typeof(In))); }
}
'@
[Os]::SetProcessDPIAware() | Out-Null
$checks = [Collections.Generic.List[object]]::new()
function Check($name, $ok, $detail) { $checks.Add([pscustomobject]@{ name = $name; ok = [bool]$ok; detail = "$detail" }); "$(if ($ok) { 'PASS' } else { 'FAIL' }) $name ($detail)" }
if (Test-Path $Out) { Remove-Item "$Out\started.json", "$Out\result.json", "$Out\ready-for-click", "$Out\drive.json" -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$appProc = $null
try {
  $start = Get-Date
  $first = Start-Process $Exe -ArgumentList "-- --test `"$Out`" $(if ($OsClick) { '--os-click' }) $AppArgs" -PassThru
  $end = $start.AddSeconds($TimeoutSec)
  while (-not (Test-Path "$Out\started.json") -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 200 }
  if (-not (Test-Path "$Out\started.json")) { throw "the app never reached its test mode (first process exited: $($first.HasExited))" }
  $s = Get-Content "$Out\started.json" -Raw | ConvertFrom-Json
  $appProc = Get-Process -Id $s.pid
  $null = $appProc.Handle   # opened while it runs, so the exit code can be read afterwards, also for a relaunched process
  Check 'the app starts' $true ("{0:F1} s, pid {1}{2}" -f ((Get-Date) - $start).TotalSeconds, $s.pid, $(if ($s.pid -ne $first.Id) { ', relaunched once' }))
  $h = $appProc.MainWindowHandle
  Check 'Windows shows its window' ($h -ne 0 -and [Os]::IsWindowVisible($h)) "'$($appProc.MainWindowTitle)'"
  if ($OsClick) {
    while (-not (Test-Path "$Out\ready-for-click") -and -not $appProc.HasExited -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 100 }
    $was = New-Object Os+Pt; [Os]::GetCursorPos([ref]$was) | Out-Null
    $p = New-Object Os+Pt; $p.X = $s.x; $p.Y = $s.y
    [Os]::ClientToScreen($h, [ref]$p) | Out-Null
    [Os]::SetCursorPos($p.X, $p.Y) | Out-Null
    Start-Sleep -Milliseconds 100
    $n = [Os]::Click()
    Start-Sleep -Milliseconds 300
    [Os]::SetCursorPos($was.X, $was.Y) | Out-Null
    Check 'the click was sent' ($n -eq 2) "$n events at $($p.X),$($p.Y)"
  }
  $left = [Math]::Max(1000, [int]($end - (Get-Date)).TotalMilliseconds)
  $ended = $appProc.WaitForExit($left)
  $result = if (Test-Path "$Out\result.json") { Get-Content "$Out\result.json" -Raw | ConvertFrom-Json }
  if ($result) { foreach ($c in $result.checks) { Check "app: $($c.name)" $c.ok $c.detail } }
  Check 'the app wrote its result' $result $(if ($result) { "$($result.scene) on $($result.adapter)" } else { 'no result.json' })
  Check 'the app closes with exit code 0' ($ended -and $appProc.ExitCode -eq 0) $(if ($ended) { '0x{0:X8}' -f $appProc.ExitCode } else { "still running after $TimeoutSec s" })
} catch { Check 'the run finished' $false $_.Exception.Message }
finally {
  foreach ($p in $first, $appProc) { if ($p -and -not $p.HasExited) { $p.Kill() } }
  ConvertTo-Json @{ started = $start; machine = $env:COMPUTERNAME; checks = $checks } -Depth 5 | Set-Content "$Out\drive.json"
}
exit $(if ($checks.ok -contains $false) { 1 } else { 0 })
