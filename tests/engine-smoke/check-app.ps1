# Checks an exported app from outside, with no test code in it: it doesn't ask for elevation, shows a window that isn't
# blank, closes when asked with exit code 0, and leaves no process. For issue #100: GdUnit4Net never runs the exported app.
#   pwsh tests/engine-smoke/check-app.ps1 -Exe <app.exe> [-Out <dir>] [-AppArgs '-- --force-3d']
# Needs an unlocked desktop. It puts the window on top for a moment, but sends no mouse or keyboard input.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-check", [string]$AppArgs = '', [int]$TimeoutSec = 40)
$ErrorActionPreference = 'Stop'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Wn {
  public struct Rc { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rc r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref Rc p);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
}
'@
Add-Type -AssemblyName System.Drawing
[void][Wn]::SetProcessDPIAware()
$checks = [Collections.Generic.List[object]]::new()
function Check($name, $ok, $detail) { $checks.Add([pscustomobject]@{ name = $name; ok = [bool]$ok; detail = "$detail" }); "$(if ($ok) { 'PASS' } else { 'FAIL' }) $name ($detail)" }
$Exe = (Resolve-Path $Exe).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
# A window counts once it has a title and a size: while Godot starts it shows an untitled one, on a slow PC for seconds.
function Shown($p) { $z = New-Object Wn+Rc; $p.MainWindowHandle -ne 0 -and $p.MainWindowTitle -and [Wn]::IsWindowVisible($p.MainWindowHandle) -and [Wn]::GetClientRect($p.MainWindowHandle, [ref]$z) -and $z.R -gt 0 -and $z.B -gt 0 }
function Mine { @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($Exe)) -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
if (Mine) { throw "$Exe is already running" }
$seen = @{}
try {
  $text = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($Exe))
  $level = [regex]::Match($text, 'requestedExecutionLevel\s+level=["''](\w+)["'']').Groups[1].Value
  Check 'it asks for no elevation' ($level -in '', 'asInvoker') "manifest: $(if ($level) { $level } else { 'no level' })"
  $start = Get-Date; $end = $start.AddSeconds($TimeoutSec)
  $first = if ($AppArgs) { Start-Process $Exe -ArgumentList $AppArgs -PassThru } else { Start-Process $Exe -PassThru }
  $null = $first.Handle; $seen[$first.Id] = $first
  # The app may start itself again in another renderer, so wait for a window that is still there 3 seconds later.
  $app = $null; $since = $null
  while ((Get-Date) -lt $end) {
    $now = Mine
    foreach ($p in $now) { if (-not $seen[$p.Id]) { try { $null = $p.Handle; $seen[$p.Id] = $p } catch { } } }
    $w = $now | Where-Object { Shown $_ } | Select-Object -First 1
    if (-not $w -or -not $app -or $w.Id -ne $app.Id) { $app = $w; $since = Get-Date } elseif (((Get-Date) - $since).TotalSeconds -ge 3) { break }
    if (-not $now -and ((Get-Date) - $start).TotalSeconds -gt 5) { $app = $null; break }
    Start-Sleep -Milliseconds 250
  }
  $codes = ($seen.Values | Where-Object HasExited | ForEach-Object { '0x{0:X8}' -f $_.ExitCode }) -join ', '
  Check 'Windows shows its window' $app $(if ($app) { "'$($app.MainWindowTitle)', $($seen.Count) process(es) started" } else { "none with a title and a size; exit codes so far: $(if ($codes) { $codes } else { 'none, still running' })" })
  if ($app) {
    $h = $app.MainWindowHandle; $mine = $seen[$app.Id]   # the object whose handle is open: only that one can tell the exit code
    [void][Wn]::SetWindowPos($h, [IntPtr]-1, 0, 0, 0, 0, 0x13); Start-Sleep 1
    $r = New-Object Wn+Rc; [void][Wn]::GetClientRect($h, [ref]$r); $o = New-Object Wn+Rc; [void][Wn]::ClientToScreen($h, [ref]$o)
    $b = New-Object Drawing.Bitmap $r.R, $r.B; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($o.L, $o.T, 0, 0, $b.Size); $g.Dispose()
    [void][Wn]::SetWindowPos($h, [IntPtr]-2, 0, 0, 0, 0, 0x13)
    $colours = [Collections.Generic.HashSet[int]]::new()
    for ($y = 0; $y -lt $b.Height; $y += 8) { for ($x = 0; $x -lt $b.Width; $x += 8) { [void]$colours.Add($b.GetPixel($x, $y).ToArgb()) } }
    $b.Save("$Out\app.png"); $b.Dispose()
    Check 'the window isn''t blank' ($colours.Count -gt 20) "$($colours.Count) colours sampled, $($r.R)x$($r.B)"
    [void]$app.CloseMainWindow()
    $ended = $mine.WaitForExit(15000)
    Check 'it closes when asked, with exit code 0' ($ended -and $mine.ExitCode -eq 0) $(if ($ended) { '0x{0:X8}' -f $mine.ExitCode } else { 'still running after 15 s' })
    Check 'it leaves no process' (-not (Mine)) "$((Mine).Count) left"
  }
} catch { Check 'the run finished' $false $_.Exception.Message }
finally {
  foreach ($p in Mine) { $p.Kill(); [void]$p.WaitForExit(5000) }   # every copy, also one the app started itself
  ConvertTo-Json @{ started = $start; machine = $env:COMPUTERNAME; exe = $Exe; args = $AppArgs; checks = $checks } -Depth 5 | Set-Content "$Out\check.json"
}
exit $(if ($checks.ok -contains $false) { 1 } else { 0 })
