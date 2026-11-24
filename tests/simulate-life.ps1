# Makes the live city move, so Traffic and Life can be looked at in the desktop app without waiting for the machine to do it.
# Real WMI changes, nothing faked: short processes that start and end (Win32_Process arrivals and departures), a burst of them (one delivery
# van), a CPU burner (Traffic load and a busy process), environment variable changes (Win32_Environment created, changed, deleted) and,
# from an elevated shell, scratch classes created and deleted (a crew builds one, the next is boarded up) and a scratch namespace with
# classes in it (a new town). Everything it makes is removed at the end, and when you press Ctrl+C.
#
#   .\simulate-life.ps1                  # 10 minutes; classes and the namespace only if the shell is elevated
#   .\simulate-life.ps1 -Minutes 30
#
# In the app: open the live city, turn Traffic and Life on, and put Win32_Process in the middle of the view (type it in the search
# box, press Route, close the panel): the page watches the six buildings nearest the middle.
# Windows PowerShell 5.1 (powershell.exe).
param([int]$Minutes = 10)
$ErrorActionPreference = 'Stop'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$procs = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
$envNames = 'CIMCITY_LIFE_A', 'CIMCITY_LIFE_B', 'CIMCITY_LIFE_C'
$baseNs = 'root\cimv2'; $base = 'CimCityLife_Base'; $space = 'CimCityLife'
function Say($t) { '{0:HH:mm:ss} {1}' -f (Get-Date), $t }
function Start-Short([int]$Seconds = 5) { $script:procs.Add((Start-Process -FilePath "$env:windir\System32\PING.EXE" -ArgumentList '-n', ($Seconds + 1), '127.0.0.1' -WindowStyle Hidden -PassThru)) }
function Start-Burner([int]$Seconds = 25) {
  $cmd = '$e = (Get-Date).AddSeconds(' + $Seconds + '); while ((Get-Date) -lt $e) { 1..2000 | ForEach-Object { [math]::Sqrt($_) } | Out-Null }'
  $script:procs.Add((Start-Process -FilePath "$env:windir\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList '-NoProfile', '-Command', $cmd -WindowStyle Hidden -PassThru))
}
function New-Base([string]$ns, [string]$name) { $c = New-Object System.Management.ManagementClass($ns, [string]::Empty, $null); $c['__CLASS'] = $name; [void]$c.Put() }
function New-Derived([string]$ns, [string]$from, [string]$name) { $d = ([wmiclass]"${ns}:${from}").Derive($name); [void]$d.Put() }
function Remove-Class([string]$ns, [string]$name) { try { ([wmiclass]"${ns}:${name}").Delete() } catch { } }
function Clean {
  foreach ($p in $procs) { try { if (-not $p.HasExited) { $p.Kill() } } catch { } }
  foreach ($n in $envNames) { [Environment]::SetEnvironmentVariable($n, $null, 'User') }
  if ($admin) {
    1..40 | ForEach-Object { Remove-Class $baseNs "CimCityLife_$_" }
    Remove-Class $baseNs $base
    try { ([wmi]"root:__NAMESPACE.Name=`"$space`"").Delete() } catch { }
  }
}
Say ("Running for $Minutes minutes. " + $(if ($admin) { 'Elevated: classes and a namespace too.' } else { 'Not elevated: processes, load and environment variables only.' }))
$end = (Get-Date).AddMinutes($Minutes); $t = 0; $classN = 0; $liveClass = $null; $classAt = 0; $spaceAt = 0; $spaceUp = $false
try {
  if ($admin) { New-Base $baseNs $base }
  while ((Get-Date) -lt $end) {
    if ($t % 3 -eq 0) { Start-Short 5; Say 'a short process starts' }
    if ($t % 20 -eq 10) { 1..10 | ForEach-Object { Start-Short 4 }; Say 'a burst of 10 processes' }
    if ($t % 40 -eq 5) { Start-Burner 25; Say 'a CPU burner for 25 s' }
    if ($t % 5 -eq 0) {
      $k = ($t / 5) % 6
      if ($k -lt 3) { [Environment]::SetEnvironmentVariable($envNames[$k], "v$t", 'User'); Say "environment variable $($envNames[$k]) set" }
      else { [Environment]::SetEnvironmentVariable($envNames[$k - 3], $null, 'User'); Say "environment variable $($envNames[$k - 3]) removed" }
    }
    if ($admin) {
      if ($t % 30 -eq 12) { $classN++; $liveClass = "CimCityLife_$classN"; New-Derived $baseNs $base $liveClass; $classAt = $t; Say "class $liveClass created" }
      if ($liveClass -and $t -eq $classAt + 18) { Remove-Class $baseNs $liveClass; Say "class $liveClass deleted"; $liveClass = $null }
      if (-not $spaceUp -and $t % 100 -eq 40) {
        $n = ([wmiclass]'root:__NAMESPACE').CreateInstance(); $n.Name = $space; [void]$n.Put()
        New-Base "root\$space" 'Life_Base'; 1..6 | ForEach-Object { New-Derived "root\$space" 'Life_Base' "Life_Thing$_" }
        $spaceUp = $true; $spaceAt = $t; Say "namespace root\$space created with 7 classes"
      }
      if ($spaceUp -and $t -eq $spaceAt + 50) { ([wmi]"root:__NAMESPACE.Name=`"$space`"").Delete(); $spaceUp = $false; Say "namespace root\$space deleted" }
    }
    $t++; Start-Sleep -Seconds 1
  }
} finally { Say 'cleaning up'; Clean; Say 'done' }
