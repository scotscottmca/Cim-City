# Makes a real WMI class on a throwaway CI runner while the exported app runs, deletes it again, and checks in the app's log that it noticed both (#89,
# statements 18 and 23): the class is new, its building stands, and it was deleted.
#   pwsh app/check-classes.ps1 -Exe <CimCity.exe> [-Out <dir>] [-MakeNothing] [-TimeoutSec 90]
# It changes the device's WMI repository, which needs an administrator, so it runs on GitHub Actions and nowhere else. It removes the class again.
# -MakeNothing is the counter-check: the same run without the class, which has to fail.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-classes", [switch]$MakeNothing, [int]$TimeoutSec = 90)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -or $env:GITHUB_ACTIONS -ne 'true') { throw 'This makes a WMI class. It only runs on a throwaway runner of GitHub Actions.' }
Add-Type -AssemblyName System.Management
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Cw { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int how); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }
"@
New-Item -ItemType Directory -Force $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path; $name = [IO.Path]::GetFileNameWithoutExtension($Exe); $log = "$env:LOCALAPPDATA\CimCity\app.log"
$ns = 'root\cimv2'; $class = 'CimCityTest_Made'; $line = [regex]::Escape("${ns}:$class"); $results = [Collections.Generic.List[object]]::new()
function Mine { @(Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
function LogText { if (-not (Test-Path $log)) { return '' }; $s = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $r = [IO.StreamReader]::new($s); try { $r.ReadToEnd() } finally { $r.Dispose() } }
# Minimised and up again is how a program that isn't in front itself may bring a window there. In the background the app looks for nothing.
function Bring($w) { [void][Cw]::ShowWindow($w, 6); Start-Sleep 1; [void][Cw]::ShowWindow($w, 9); [void][Cw]::SetForegroundWindow($w) }
function Find-Made { @(Get-CimClass -Namespace $ns -ClassName $class -ErrorAction SilentlyContinue).Count }
# Waits for a line, and says how long after $clock started it came. Over $limit it came too late.
function Expect($what, $pattern, $limit) {
  $seen = ''
  while (-not $seen -and $clock.Elapsed.TotalSeconds -lt $TimeoutSec) {
    $text = LogText
    if ($text -match "(?im)^.*$pattern.*$") { $seen = $Matches[0].Trim() }
    else { if ($text.TrimEnd() -match 'paused: [^\n]*$') { Bring $h }; Start-Sleep -Milliseconds 200 }
  }
  $sec = [Math]::Round($clock.Elapsed.TotalSeconds, 1); $ok = $seen -and $sec -le $limit
  $results.Add([pscustomobject]@{ what = $what; ok = [bool]$ok; seconds = $sec; limit = $limit; line = $seen })
  Write-Host "$(if ($ok) { 'PASS' } else { 'FAIL' }) ${what}: $(if ($seen) { "$sec s, at most $limit ($seen)" } else { "not in $sec s" })"
}
if (Mine) { throw 'CIM City is open already' }
if (Find-Made) { throw "$class is there already" }
try {
  $start = Get-Date; $clock = [Diagnostics.Stopwatch]::StartNew()
  [void][Diagnostics.Process]::Start($Exe)
  while (-not ((Test-Path $log) -and (Get-Item $log).LastWriteTime -ge $start -and (LogText) -match 'city drawn in')) { if ($clock.Elapsed.TotalSeconds -gt 120) { throw "no city. The log ends: $((LogText) -split '\n' | Select-Object -Last 4)" }; Start-Sleep -Milliseconds 300 }
  $app = Mine | Sort-Object StartTime | Select-Object -Last 1; $h = $app.MainWindowHandle
  Bring $h
  Start-Sleep 10   # it asks WMI for the changes of every namespace
  if ((LogText) -match $line) { throw "the class is in the log before it's made: $($Matches[0])" }

  $clock.Restart()
  if (-not $MakeNothing) {
    $c = [Management.ManagementClass]::new($ns, '', $null)
    $c['__CLASS'] = $class
    $c.Properties.Add('Id', [Management.CimType]::String, $false)
    $c.Properties['Id'].Qualifiers.Add('key', $true)
    [void]$c.Put()
    $i = [Management.ManagementClass]::new($ns, $class, $null).CreateInstance(); $i['Id'] = 'one'; [void]$i.Put()
    "made ${ns}:$class with one instance in $([Math]::Round($clock.Elapsed.TotalSeconds, 1)) s"
  }
  # Within 10 s only WMI's word brings it: in its turn, a list waits for minutes. The line ends there when the class has a plot.
  Expect 'a class that is made gets a building site' "$line is new\s*$" 10
  Expect 'its building stands' "$line has its building" 75
  $clock.Restart()
  if (-not $MakeNothing) { [Management.ManagementClass]::new($ns, $class, $null).Delete() }
  Expect 'a class that is deleted is noticed' "$line was deleted" 20
}
finally {
  foreach ($q in Mine) { $q.Kill(); [void]$q.WaitForExit(5000) }
  if (Find-Made) { [Management.ManagementClass]::new($ns, $class, $null).Delete() }
  if (Test-Path $log) { Copy-Item $log $Out }
  ConvertTo-Json @($results) | Set-Content "$Out/classes.json"
}
if (Find-Made) { throw "$class is still there" }
$failed = @($results | Where-Object { -not $_.ok }).Count
if ($failed) { 'The end of the log:'; (LogText) -split '\r?\n' | Select-Object -Last 15 }
$global:LASTEXITCODE = 0
exit $failed
