# do class and namespace events arrive on a real WMI? Run from an ELEVATED PowerShell (creating a class or a namespace needs
# administrator rights), with the desktop build unzipped somewhere:
#   .\elevated-events.ps1 -App C:\cimcity-r3\app
# It starts the app's self-test with a watch window (CIMCITY_TEST_WATCH_SEC), waits for it to say it is listening, then creates and
# deletes a scratch class (root\cimv2:CimCityTest_R3) and a scratch namespace (root\CimCityTestNs) three times each. Both are deleted
# at the end whatever happens. The self-test's exit code is this script's.
param([Parameter(Mandatory)][string]$App, [int]$Seconds = 120)
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run this from an elevated PowerShell.' }
$exe = Join-Path $App 'CimCity.Desktop.exe'
if (-not (Test-Path $exe)) { throw "No CimCity.Desktop.exe in $App" }
$out = Join-Path $env:TEMP "cimcity-events-$([guid]::NewGuid().ToString('N')).txt"
$env:CIMCITY_TEST_WATCH_SEC = "$Seconds"; $env:CIMCITY_TEST_EXPECT = '1'
$proc = Start-Process -FilePath $exe -ArgumentList '--selftest', $out -PassThru
function Remove-Scratch {
  try { ([wmiclass]'root\cimv2:CimCityTest_R3').Delete() } catch { }
  try { ([wmi]'root:__NAMESPACE.Name="CimCityTestNs"').Delete() } catch { }
}
try {
  # The self-test runs its other checks first (about 90 s), then listens.
  $deadline = (Get-Date).AddMinutes(5)
  while (-not ((Test-Path $out) -and (Select-String -Path $out -Pattern 'WATCH READY' -Quiet)) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
  if (-not (Select-String -Path $out -Pattern 'WATCH READY' -Quiet)) { throw 'The self-test never said WATCH READY.' }
  Start-Sleep -Seconds 12   # WMI starts the subscriptions (WITHIN 10): give it a poll
  for ($k = 1; $k -le 3; $k++) {
    $c = New-Object System.Management.ManagementClass('root\cimv2', [string]::Empty, $null)
    $c['__CLASS'] = 'CimCityTest_R3'; [void]$c.Put()
    '{0:HH:mm:ss.fff} created class CimCityTest_R3' -f (Get-Date)
    $n = ([wmiclass]'root:__NAMESPACE').CreateInstance(); $n.Name = 'CimCityTestNs'; [void]$n.Put()
    '{0:HH:mm:ss.fff} created namespace root\CimCityTestNs' -f (Get-Date)
    Start-Sleep -Seconds 14
    ([wmiclass]'root\cimv2:CimCityTest_R3').Delete()
    '{0:HH:mm:ss.fff} deleted class CimCityTest_R3' -f (Get-Date)
    ([wmi]'root:__NAMESPACE.Name="CimCityTestNs"').Delete()
    '{0:HH:mm:ss.fff} deleted namespace root\CimCityTestNs' -f (Get-Date)
    Start-Sleep -Seconds 14
  }
} finally { Remove-Scratch }
$proc.WaitForExit()
Get-Content $out
Remove-Item $out -ErrorAction SilentlyContinue
"selftest exit code: $($proc.ExitCode)"
exit $proc.ExitCode
