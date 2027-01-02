# Makes real trouble on a throwaway CI runner, and checks in the exported app's log that the emergency services came for each of it (#90, statements 25 and 26):
# a window that hangs, a service that stays in starting, one that fails to start, an automatic one that isn't running, and a program that crashes again and again. Hardware can't be made to
# fail, so that's tested with made-up readings only (CimCity.Tests/TroublesTest.cs).
#   pwsh app/check-troubles.ps1 -Exe <CimCity.exe> [-Out <dir>]
# It makes services and crashes programs, so it runs on GitHub Actions and nowhere else. It removes all of it again.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-troubles", [int]$TimeoutSec = 240)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'This makes services and crashes programs. It only runs on a throwaway runner of GitHub Actions.' }
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Tw { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }
"@
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path; $name = [IO.Path]::GetFileNameWithoutExtension($Exe); $log = "$env:LOCALAPPDATA\CimCity\app.log"
function Mine { @(Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
function LogText { if (-not (Test-Path $log)) { return '' }; $s = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $r = [IO.StreamReader]::new($s); try { $r.ReadToEnd() } finally { $r.Dispose() } }
# Minimised and up again is how a program that isn't in front itself may bring a window there. In the background the app looks for nothing.
function Bring($w) { [void][Tw]::ShowWindow($w, 6); Start-Sleep 1; [void][Tw]::ShowWindow($w, 9); [void][Tw]::SetForegroundWindow($w) }
function Invoke-Sc { $said = sc.exe @args; if ($LASTEXITCODE) { throw "sc.exe $args : $said" } }
if (Mine) { throw 'CIM City is open already' }
$services = 'CimCityStopped', 'CimCityFails', 'CimCityStuck'; $mine = @(); $failed = 0
$crash = "$Out\CimCityCrash.exe"
try {
  $start = Get-Date
  [void][Diagnostics.Process]::Start($Exe)
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not ((Test-Path $log) -and (Get-Item $log).LastWriteTime -ge $start -and (LogText) -match 'city drawn in')) { if ($clock.Elapsed.TotalSeconds -gt 120) { throw "no city. The log ends: $((LogText) -split '\n' | Select-Object -Last 4)" }; Start-Sleep 1 }
  $app = Mine | Sort-Object StartTime | Select-Object -Last 1; $h = $app.MainWindowHandle
  Start-Sleep 15
  $quiet = LogText
  # Before anything is made, none of it is there.
  if ($quiet -match 'emergency: .*CimCity') { throw "trouble before there was any: $($Matches[0])" }

  Invoke-Sc create CimCityStopped binPath= "$env:SystemRoot\System32\cmd.exe" start= auto
  Invoke-Sc create CimCityFails binPath= "$env:SystemRoot\System32\cmd.exe /c exit" start= demand
  Invoke-Sc create CimCityStuck binPath= "$env:SystemRoot\System32\ping.exe -n 60 127.0.0.1" start= demand
  # Starting one waits for it, so that's done aside. The one that never answers stays in starting for 30 seconds.
  $mine += Start-Process sc.exe 'start CimCityFails' -PassThru -WindowStyle Hidden
  $mine += Start-Process sc.exe 'start CimCityStuck' -PassThru -WindowStyle Hidden
  $hang = "Add-Type -AssemblyName System.Windows.Forms; `$f = [Windows.Forms.Form]@{ Text = 'CimCity hangs'; Width = 300; Height = 150 }; `$f.Show(); [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(600000)"
  $hung = Start-Process powershell.exe -ArgumentList '-NoProfile', '-EncodedCommand', ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($hang))) -PassThru -WindowStyle Minimized
  $mine += $hung
  Copy-Item "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" $crash
  foreach ($n in 1..3) { $c = Start-Process $crash '-NoProfile', '-Command', '[Environment]::FailFast(''made to crash'')' -PassThru -WindowStyle Hidden; if (-not $c.WaitForExit(30000)) { $c.Kill() } }
  Start-Sleep 3
  Bring $h

  $want = [ordered]@{
    'a window that hangs'                       = 'emergency: Police: Hung: powershell\.exe: .*CimCity hangs'
    'a service that stays in starting'          = 'emergency: Police: StuckService: CimCityStuck:'
    'a service that fails to start'             = 'emergency: Ambulance: ServiceFailed: CimCityFails:'
    'an automatic service that isn''t running'  = 'emergency: Ambulance: NotRunning: CimCityStopped:'
    'a program that crashes'                    = 'emergency: Ambulance: Crashed: CimCityCrash\.exe:'
    'a program that crashes again and again'    = 'emergency: Ambulance: KeepsRestarting: CimCityCrash\.exe:'
  }
  $clock.Restart()
  while ($clock.Elapsed.TotalSeconds -lt $TimeoutSec) {
    $text = LogText
    if (-not ($want.Values | Where-Object { $text -notmatch $_ })) { break }
    if ($text.TrimEnd() -match 'paused: [^\n]*$') { Bring $h }
    Start-Sleep 2
  }
  foreach ($w in $want.GetEnumerator()) { $ok = $text -match $w.Value; if (-not $ok) { $failed++ }; "$(if ($ok) { 'PASS' } else { 'FAIL' }) $($w.Key)$(if ($ok) { " ($($Matches[0]))" })" }
  # A service that's stopped and is started by hand, and the app's own reads, call nobody.
  $wrong = @($text -split '\r?\n' | Where-Object { $_ -match 'emergency: .*(NotRunning: CimCity(Fails|Stuck)|CimCity\.exe|WmiPrvSE)' })
  if ($wrong) { $failed++; "FAIL somebody came for nothing: $($wrong -join '; ')" } else { 'PASS nobody came for nothing' }
  $text -split '\r?\n' | Where-Object { $_ -match 'emergenc' }
  if ($failed) {
    'What Windows logged:'
    Get-WinEvent -FilterHashtable @{ LogName = 'System', 'Application'; StartTime = $start } -ErrorAction SilentlyContinue | Where-Object { $_.Id -in 1000, 1001, 1002, 7000, 7009 } | Select-Object -First 20 | ForEach-Object { "$($_.TimeCreated) $($_.ProviderName) $($_.Id) $(($_.Properties | Select-Object -First 6 | ForEach-Object Value) -join '|')" }
  }
}
finally {
  foreach ($q in Mine) { $q.Kill(); [void]$q.WaitForExit(5000) }
  foreach ($q in $mine) { if (-not $q.HasExited) { $q.Kill() } }
  foreach ($s in $services) { $id = (Get-CimInstance Win32_Service -Filter "Name='$s'").ProcessId; if ($id) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue }; sc.exe delete $s | Out-Null }
  Remove-Item $crash -ErrorAction SilentlyContinue
  if (Test-Path $log) { Copy-Item $log $Out }
}
$global:LASTEXITCODE = 0
exit $failed
