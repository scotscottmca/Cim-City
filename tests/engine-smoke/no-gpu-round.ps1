# Tests B, C and the second half of E from docs/intent/engine-choice.md (issue 79), for the server with no GPU, over RDP.
#   powershell -File no-gpu-round.ps1 [-Baseline <CimCity.Desktop.exe>] [-Quick]
# Works in Windows PowerShell 5.1. Run it as a standard user or in a shell that isn't elevated, in a connected and
# unlocked Remote Desktop session, and leave the mouse and keyboard alone: it takes about 10 minutes (-Quick: 3, for
# trying the script, not for results). It installs nothing, sends no input and deletes only its own registry exports.
# -Baseline starts and closes today's desktop app first, so E lists only what the smoke app adds beyond it.
param([string]$Exe = "$PSScriptRoot\CimCitySmoke.exe", [string]$Out = "$env:USERPROFILE\Downloads\cimsmoke-results", [string]$Baseline = '', [switch]$Quick)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Rw {
  public struct Rc { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rc r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref Rc p);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
}
'@
[void][Rw]::SetProcessDPIAware()
$Exe = (Resolve-Path $Exe).Path
if (Test-Path $Out) { throw "$Out already exists: move it away, or give another -Out" }
New-Item -ItemType Directory $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$report = "$Out\report.txt"
function Say($s) { Write-Host $s; Add-Content -LiteralPath $report -Value $s -Encoding UTF8 }
function Copies { @(Get-Process CimCitySmoke -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
if (Copies) { throw "$Exe is already running" }

$elevated = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$rdp = [Rw]::GetSystemMetrics(0x1000) -ne 0
$cores = [Environment]::ProcessorCount
Say "device: $env:COMPUTERNAME, $((Get-CimInstance Win32_OperatingSystem).Caption), $((Get-CimInstance Win32_Processor | Select-Object -First 1).Name), $cores logical processors"
Say "graphics: $((Get-CimInstance Win32_VideoController | ForEach-Object Name) -join '; ')"
Say "RDP session: $rdp; elevated: $elevated; quick: $Quick; build: $((Get-FileHash $Exe -Algorithm SHA256).Hash.Substring(0, 16))"
if ($elevated -and -not $Quick) { throw 'This shell is elevated. The tests are for a standard user: open a normal PowerShell window.' }

# ---- registry and files (test E)
function Read-Hkcu {
  $f = "$Out\hkcu.reg"
  reg.exe export HKCU $f /y | Out-Null
  $set = New-Object 'Collections.Generic.HashSet[string]'; $key = ''
  foreach ($l in [IO.File]::ReadLines($f)) {
    if ($l.StartsWith('[')) { $key = $l; [void]$set.Add($l) }
    elseif ($l -match '^("(?:[^"\\]|\\.)*"|@)=') { [void]$set.Add("$key $($Matches[1])") }
  }
  Remove-Item $f   # it holds the whole user hive, so it isn't kept
  , $set
}
function Added($before, $after) { @($after | Where-Object { -not $before.Contains($_) } | Sort-Object) }
function Changed($since) {
  foreach ($root in $env:APPDATA, $env:LOCALAPPDATA) {
    Get-ChildItem $root -Recurse -Force -File -ErrorAction SilentlyContinue |
      Where-Object { ($_.LastWriteTime -gt $since -or $_.CreationTime -gt $since) -and $_.FullName -notmatch '\\(Temp|Microsoft|Packages)\\' } | ForEach-Object FullName
  }
}

$reg0 = Read-Hkcu
if ($Baseline) {
  if (Get-Process CimCity.Desktop -ErrorAction SilentlyContinue) { Say 'baseline: skipped, CimCity is already open and this script does not close it' }
  else {
    $p = Start-Process (Resolve-Path $Baseline).Path -PassThru; $null = $p.Handle
    Start-Sleep 20
    $p.Refresh()
    if ($p.HasExited) { Say "baseline: today's app ended by itself, exit code $('0x{0:X8}' -f $p.ExitCode)" }
    else {
      [void]$p.CloseMainWindow()
      if (-not $p.WaitForExit(15000)) { $p.Kill(); Say "baseline: today's app didn't close in 15 s, stopped it" }
    }
    Start-Sleep 3
    $reg1 = Read-Hkcu
    $d = Added $reg0 $reg1
    Say "baseline: today's app ran, $($d.Count) new HKCU entries while it did"
    $reg0 = $reg1
  }
} else { Say "baseline: not run (no -Baseline), so E lists everything new, also what today's app would add" }

# ---- the runs
function Share4($log, $what) {
  $m = [regex]::Match($log, "SUMMARY $what[^\r\n]*as 4-core share: ([\d.,]+)%")
  if ($m.Success) { [double]::Parse($m.Groups[1].Value.Replace(',', '.'), [Globalization.CultureInfo]::InvariantCulture) } else { $null }
}
function Run($name, $what, $view, $min, $opts) {
  if ($Quick) { $view = 25; $min = 8 }
  $begin = Get-Date
  $res = [pscustomobject]@{ name = $name; ended = $false; codes = @(); uac = $false; window = $false; colours = -1; shot = ''; log = ''; view = $null; min = $null; relaunched = $false }
  $a = "-- --view $view --min $min $opts".Trim()
  Say ''
  Say "=== run ${name}: $what ($a)"
  $seen = @{}
  $first = Start-Process $Exe -ArgumentList $a -PassThru; $null = $first.Handle; $seen[$first.Id] = $first
  $limit = $view + $min + 90; $shotDone = $false; $gone = 0
  while (((Get-Date) - $begin).TotalSeconds -lt $limit) {
    $now = Copies
    foreach ($p in $now) { if (-not $seen.ContainsKey($p.Id)) { try { $null = $p.Handle; $seen[$p.Id] = $p } catch { } } }
    if (Get-Process consent -ErrorAction SilentlyContinue) { $res.uac = $true }
    # Between the first copy and the one it starts there can be a moment with neither.
    if ($now) { $gone = 0 } else { $gone++; if ($gone -ge 12) { $res.ended = $true; break } }
    $secs = ((Get-Date) - $begin).TotalSeconds
    $w = $now | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle } | Select-Object -First 1
    if (-not $shotDone -and $secs -gt 18 -and $w) {
      $shotDone = $true; $res.window = $true; $h = $w.MainWindowHandle
      try {
        [void][Rw]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x13); Start-Sleep -Milliseconds 700
        $r = New-Object Rw+Rc; [void][Rw]::GetClientRect($h, [ref]$r); $o = New-Object Rw+Rc; [void][Rw]::ClientToScreen($h, [ref]$o)
        $b = New-Object Drawing.Bitmap $r.R, $r.B
        $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($o.L, $o.T, 0, 0, $b.Size); $g.Dispose()
        $c = New-Object 'Collections.Generic.HashSet[int]'
        for ($y = 0; $y -lt $b.Height; $y += 8) { for ($x = 0; $x -lt $b.Width; $x += 8) { [void]$c.Add($b.GetPixel($x, $y).ToArgb()) } }
        $b.Save("$Out\window-$name.png"); $b.Dispose(); $res.colours = $c.Count
      } catch { $res.shot = $_.Exception.Message }
      [void][Rw]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x13)
    }
    if ($secs -lt 20) { Start-Sleep -Milliseconds 250 } elseif ($gone) { Start-Sleep -Milliseconds 500 } else { Start-Sleep 2 }
  }
  foreach ($p in Copies) { Say "still running after $limit s, stopped: $($p.Id)"; $p.Kill(); [void]$p.WaitForExit(5000) }
  $res.codes = @($seen.Values | Sort-Object StartTime | ForEach-Object { '0x{0:X8}' -f $_.ExitCode })
  foreach ($id in $seen.Keys) {
    Get-ChildItem "$env:LOCALAPPDATA\CimCity\smoke" -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $begin -and ($_.Name -like "smoke-*-$id.log" -or $_.Name -eq "shot-$id.png") } |
      ForEach-Object { Copy-Item $_.FullName "$Out\$name-$($_.Name)"; if ($_.Extension -eq '.log') { $res.log += (Get-Content $_.FullName -Raw) } }
  }
  $res.relaunched = $res.log -match 'relaunch method='
  $res.view = Share4 $res.log 'cpu_in_view_avg'; $res.min = Share4 $res.log 'cpu_minimised_avg'
  Say "exit codes $($res.codes -join ', '); window $($res.window), $($res.colours) colours seen $($res.shot); UAC prompt $($res.uac)"
  $res.log -split "`r?`n" | Where-Object { $_ -match 'args=|method=|relaunch|scene=|SUMMARY|wmi (query|subscription started|failed)|error|failed|minimised at' -and $_ -notmatch 'CimException: Call cancelled|^\s+at ' } | ForEach-Object { Say "  $_" }
  $res
}
$t0 = Get-Date
$runs = @(
  (Run 'b1' 'B: as it starts by itself, every sprite drawn every frame' 60 60 ''),
  (Run 'b2' 'B: buildings drawn once and kept' 45 15 '--cache'),
  (Run 'b3' 'B: kept buildings and half resolution, the design the rewrite would use' 60 60 '--cache --half'),
  (Run 'b4' 'B: the same at 20 fps' 45 15 '--cache --half --fps 20'),
  (Run 'c' 'C: 3D forced' 40 15 '--force-3d')
)
Start-Sleep 3
$new = Added $reg0 (Read-Hkcu)
$files = @(Changed $t0)
$beside = @(Get-ChildItem (Split-Path $Exe) -Recurse -File | Where-Object { $_.LastWriteTime -gt $t0 -and -not $_.FullName.StartsWith("$Out\") } | ForEach-Object FullName)

# ---- verdicts
Say ''
Say '=== results'
$bad = 0
function Verdict($name, $state, $detail) {
  # On the wrong device B and C can't pass or fail, but CI still uses the lines to test this script.
  $fail = $state -eq 'FAIL'
  if (-not $covered -and $name -match '^[BC] ') { $state = "($($state.ToLower()))" }
  Say ("{0,-8} {1}: {2}" -f $state, $name, $detail)
  if ($fail) { $script:bad++ }
}
function Pf($ok) { if ($ok) { 'PASS' } else { 'FAIL' } }
$software = $runs[0].log -match 'software_adapter=True'
$covered = $software -and $rdp -and -not $elevated -and -not $Quick
if (-not $covered) { Verdict 'B and C' 'NOT RUN' "they need a software adapter (here $([bool]$software)), RDP (here $rdp), a shell that isn't elevated (here $elevated) and full-length runs (quick: $Quick). Their lines are in brackets and only show that the script works" }
foreach ($r in $runs[0..3]) {
  $scene = $r.log -match 'SUMMARY scene=2D method=gl_compatibility'
  Verdict "B $($r.name) 2D window" (Pf ($scene -and $r.window -and $r.colours -gt 20 -and $r.log -match 'wmi event:' -and $r.ended -and -not ($r.codes -ne '0x00000000'))) "2D in Compatibility $([bool]$scene), window $($r.window), $($r.colours) colours, relaunched $([bool]$r.relaunched), WMI events $([bool]($r.log -match 'wmi event:')), exit codes $($r.codes -join ', ')"
}
Say '         B is decided by b3. b1 and b2 over 20% are expected and only show what the design has to avoid.'
foreach ($r in $runs[0..3]) {
  $ok = $null -ne $r.view -and $r.view -lt 20
  Verdict "B $($r.name) CPU" $(if ($r.name -eq 'b3') { Pf $ok } elseif ($ok) { 'under' } else { 'over' }) "in view $($r.view)% as a 4-core share (target 10, ceiling 20), minimised $($r.min)% (target 1, ceiling 2)"
}
$c = $runs[4]
Verdict 'C forced 3D' (Pf ($c.ended -and $c.log -match 'SUMMARY scene=3D' -and -not ($c.codes -ne '0x00000000'))) "3D drawn $([bool]($c.log -match 'SUMMARY scene=3D')), $($c.colours) colours, in view $($c.view)%, exit codes $($c.codes -join ', '). A clean failure with a message also passes C: read the log if this says FAIL"
Verdict 'E no UAC prompt' (Pf (-not ($runs.uac -contains $true))) 'looked for the consent window during every run'
$odd = @($files | Where-Object { $_ -match 'CimCity|Godot' -and $_ -notlike "$env:LOCALAPPDATA\CimCity\*" -and $_ -notlike "$env:APPDATA\CimCity\*" })
Verdict 'E files' (Pf (-not $odd -and -not $beside)) "$($odd.Count) named after CimCity or Godot outside its two folders, $($beside.Count) beside the exe"
($odd + $beside) | Select-Object -First 30 | ForEach-Object { Say "           $_" }
$caches = @($files | Where-Object { $_ -like "$env:APPDATA\CimCity\*" })
Verdict 'E settings folder' $(if ($caches) { 'KNOWN' } else { 'PASS' }) "$($caches.Count) files written in APPDATA\CimCity (issue 109 covers renderer caches there)"
$caches | Select-Object -First 5 | ForEach-Object { Say "           $_" }
$mine = @($new | Where-Object { $_ -match 'CimCity|Godot|DirectInput|Joystick' })
Verdict 'E registry' $(if ($mine) { 'LOOK' } else { 'PASS' }) "$($mine.Count) new HKCU entries that name CimCity, Godot, DirectInput or a joystick (issue 110 covers DirectInput), $($new.Count - $mine.Count) others. HKLM isn't compared: a standard user can't write there. Windows itself writes a MuiCache name for each program it starts"
$mine | Select-Object -First 40 | ForEach-Object { Say "           $($_.Substring(0, [Math]::Min(230, $_.Length)))" }
# Other programs' entries stay in a file of their own: they can name things that have nothing to do with this test.
$new | Where-Object { $mine -notcontains $_ } | Set-Content "$Out\other-registry-entries.txt" -Encoding UTF8
Say ''
Say "finished: $bad failed. Everything is in $Out. Look at window-b3.png and window-c.png: do they show the city?"
exit $(if ($bad) { 1 } else { 0 })
