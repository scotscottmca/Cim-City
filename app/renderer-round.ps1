# Checks on a real machine that the exported app draws in 3D or 2D as it should (#81): as it starts by itself, and with each choice in Settings.
# It also compares your registry before and after (#110). Works in the PowerShell that comes with Windows.
#   powershell -ExecutionPolicy Bypass -File renderer-round.ps1 -Exe <CimCity.exe> -Expect 2D|3D [-Out <folder>]
# -Expect is what it should choose by itself here. It takes about 5 minutes, needs no administrator, installs nothing and sends no mouse or
# keyboard input. Leave the session connected and unlocked until it ends. Results: report.txt and a picture of each run.
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][ValidateSet('2D', '3D')][string]$Expect, [string]$Out = "$env:USERPROFILE\Downloads\cimcity-round", [int]$TimeoutSec = 240)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Rw {
  public struct Rc { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int n);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rc r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr d, uint f);
}
"@
Add-Type -AssemblyName System.Drawing
[void][Rw]::SetProcessDPIAware()
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path; $name = [IO.Path]::GetFileNameWithoutExtension($Exe)
$report = "$Out\report.txt"; Set-Content $report ''
$script:failed = 0
function Say($line) { $line; Add-Content $report $line }
function Check($name, $ok, $detail) { if (-not $ok) { $script:failed++ }; Say "$(if ($ok) { 'PASS' } else { 'FAIL' }) $name ($detail)" }
function Mine { @(Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
# Every key of the user's registry, apart from the classes, which are a registry of their own.
# Letters outside ASCII can come out of reg.exe in two ways, so they're left out.
function Keys { $lines = & reg.exe query HKCU /s 2>$null; @($lines | ForEach-Object { $_ -replace '[^\x20-\x7E]|\?' } | Where-Object { $_ -like 'HKEY_CURRENT_USER*' -and $_ -notlike 'HKEY_CURRENT_USER\Software\Classes\*' } | Sort-Object -Unique) }

$own = "$env:APPDATA\CimCity\settings.json"; $log = "$env:LOCALAPPDATA\CimCity\app.log"
if (Mine) { throw 'CIM City is open already: close it first' }
if (Test-Path $own) { throw "$own is yours: move it away first, and put it back afterwards" }
$hwFirst = (Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services' -ErrorAction SilentlyContinue).bEnumerateHWBeforeSW
$mode = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server').TSAppCompat
Say "Windows $([Environment]::OSVersion.Version), $(if ([Rw]::GetSystemMetrics(0x1000)) { 'a Remote Desktop session' } else { 'not a Remote Desktop session' }), Session Host role: $(if ($mode) { 'yes' } else { 'no' }), hardware adapters policy: $(if ($null -eq $hwFirst) { 'not set' } else { $hwFirst })"
Say "Adapters in Windows: $((Get-CimInstance Win32_VideoController | ForEach-Object Name) -join ', ')"
$before = Keys
try {
  foreach ($run in @{ view = ''; want = $Expect }, @{ view = '3d'; want = '3D' }, @{ view = '2d'; want = '2D' }) {
    $what = if ($run.view) { "$($run.want) chosen in Settings" } else { 'by itself' }
    if ($run.view) { New-Item -ItemType Directory -Force (Split-Path $own) | Out-Null; [IO.File]::WriteAllText($own, "{`"view`": `"$($run.view)`"}") }
    $start = Get-Date; [void][Diagnostics.Process]::Start($Exe); $text = ''
    while (((Get-Date) - $start).TotalSeconds -lt $TimeoutSec -and $text -notmatch 'city drawn in|be drawn:|be laid out:|read failed') {
      Start-Sleep -Milliseconds 500
      if ((Test-Path $log) -and (Get-Item $log).LastWriteTime -ge $start) { $s = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $r = New-Object IO.StreamReader $s; $text = $r.ReadToEnd(); $r.Dispose() }
    }
    $how = if ($text -match 'drawing in ((2D|3D) .*)') { $Matches[1].Trim() } else { 'no word of it' }
    $drawn = if ($text -match 'city drawn in (2D|3D) in .*') { $Matches[0].Trim() } else { 'the city was not drawn' }
    Check "$what`: it draws in $($run.want)" ($how.StartsWith("$($run.want) ($(if ($run.view) { 'chosen in Settings' } else { 'automatic' }))") -and $drawn.StartsWith("city drawn in $($run.want)")) "$how; $drawn"
    $p = Mine | Sort-Object StartTime | Select-Object -Last 1
    if ($p) {
      $file = "$Out\$(if ($run.view) { $run.view } else { 'automatic' }).png"; $until = (Get-Date).AddSeconds(40)   # without a graphics card the first picture can take a while
      do {
        Start-Sleep 3
        $z = New-Object Rw+Rc; [void][Rw]::GetClientRect($p.MainWindowHandle, [ref]$z)
        $b = New-Object Drawing.Bitmap ([Math]::Max($z.R, 1)), ([Math]::Max($z.B, 1)); $g = [Drawing.Graphics]::FromImage($b); $d = $g.GetHdc(); [void][Rw]::PrintWindow($p.MainWindowHandle, $d, 3); $g.ReleaseHdc($d); $g.Dispose()
        $green = 0; $all = 0
        for ($y = 0; $y -lt $b.Height; $y += 8) { for ($x = 0; $x -lt $b.Width; $x += 8) { $c = $b.GetPixel($x, $y); $all++; if ($c.G - $c.R -gt 25 -and $c.G - $c.B -gt 25) { $green++ } } }
        $b.Save($file); $b.Dispose()
      } until ($green -gt $all * .1 -or (Get-Date) -gt $until)
      Check "$what`: the city can be seen" ($green -gt $all * .1) "$([int](100 * $green / $all))% of the window is grass or roofs, $(Split-Path $file -Leaf)"
      [void]$p.CloseMainWindow()
      Check "$what`: it closes when asked" ($p.WaitForExit(20000)) "after $([int]((Get-Date) - $start).TotalSeconds) s"
    } else { Check "$what`: it has a window" $false 'it has ended' }
    Get-Content $log | Set-Content "$Out\$(if ($run.view) { $run.view } else { 'automatic' }).log"
    foreach ($q in Mine) { $q.Kill(); [void]$q.WaitForExit(5000) }
  }
} finally {
  foreach ($q in Mine) { $q.Kill() }
  Remove-Item $own -ErrorAction SilentlyContinue
}
$new = @(Keys | Where-Object { $_ -notin $before })
$controllers = @($new | Where-Object { $_ -match '\\MediaProperties\\PrivateProperties\\' })
$had = @($before | Where-Object { $_ -match '\\MediaProperties\\PrivateProperties\\' }).Count
Check 'it adds no registry keys for controllers' (-not $controllers) "$had before$(if ($controllers) { ', new: ' + ($controllers -join '; ') })"
$new | Set-Content "$Out\new-registry-keys.txt"
Say "$($new.Count) other new keys in your registry meanwhile, from any program: new-registry-keys.txt"
Say $(if ($script:failed) { "$script:failed failed" } else { 'All passed' })
exit $script:failed
