<#
.SYNOPSIS
    Exports this machine's CIM/WMI schema for CimCity (learn mode import).

.DESCRIPTION
    Writes one JSON file with:
      - every class in the chosen namespaces (name, superclass, abstract/association flags,
        properties with type, key and reference class, method names)
      - instance counts and a few sample instances per class (skip with -NoInstances)
      - a performance snapshot for the Traffic overlay (CPU, processes, disks, network, memory)

    With -ConfigMgr it exports the ConfigMgr SMS Provider instead (root\SMS and root\SMS\site_<code>),
    plus deployment and software update status for the Traffic overlay. Run it on the site server or
    the SMS Provider machine with an account that has ConfigMgr read access.

    Works in Windows PowerShell 5.1 and PowerShell 7 on Windows 10/11 and Windows Server.
    Run as administrator to see every namespace (root\ccm needs it).
    Sample instances can contain machine details (user names, serial numbers, paths).
    Review the file before you share it, or use -NoInstances.

.EXAMPLE
    .\Export-CimCity.ps1
.EXAMPLE
    .\Export-CimCity.ps1 -Path C:\Temp\city.json -MaxInstances 5
.EXAMPLE
    .\Export-CimCity.ps1 -NoInstances -Namespace root\cimv2
.EXAMPLE
    .\Export-CimCity.ps1 -ConfigMgr
#>
[CmdletBinding()]
param(
    [string]$Path = (Join-Path (Get-Location) "cimcity-$env:COMPUTERNAME.json"),
    [string[]]$Namespace = @('root\cimv2', 'root\StandardCimv2', 'root\wmi',
                             'root\Microsoft\Windows\Storage', 'root\ccm\ClientSDK', 'root\ccm\Policy\Machine\ActualConfig', 'root\ccm\InvAgt',
                             'root\dcim\sysman'),
    [ValidateRange(0, 50)][int]$MaxInstances = 3,
    [switch]$NoInstances,
    [ValidateRange(1, 120)][int]$TimeoutSec = 5,
    [ValidateRange(1, 10000000)][int]$CountCap = 5000,
    [switch]$ConfigMgr
)

$ErrorActionPreference = 'Stop'

. "$PSScriptRoot\CimShared.ps1"  # __CIM_SHARED__

$site = $null
if ($ConfigMgr) {
    $site = Get-CimCitySiteNamespace
    if (-not (Test-CimCitySiteRole)) { Write-Warning $noSiteRole }
    if (-not $PSBoundParameters.ContainsKey('Namespace')) { $Namespace = @('root\SMS', $site) }
}

$namespacesOut = @()
foreach ($ns in $Namespace) {
    try {
        $classes = @(Get-CimClass -Namespace $ns -OperationTimeoutSec 60 | Where-Object { $_.CimClassName -notlike '__*' })
    } catch {
        Write-Warning "Skipping $ns ($($_.Exception.Message))"
        continue
    }
    $i = 0
    $classesOut = foreach ($c in $classes) {
        $i++
        Write-Progress -Activity "Exporting $ns" -Status $c.CimClassName -PercentComplete (100 * $i / $classes.Count)
        $o = ConvertTo-CimCityClass $c
        $r = [ordered]@{ c = -1; cx = $false; i = @() }
        if (-not $NoInstances -and -not (Get-CimCitySkipReason $c)) {
            try {
                $r = Read-CimCityInstances $ns $c.CimClassName $MaxInstances $TimeoutSec $CountCap -Shallow
            } catch { }   # provider refused or timed out; the city shows it as unknown (c = -1)
        }
        $o.c = $r.c; $o.cx = $r.cx; $o.i = $r.i
        $o
    }
    Write-Progress -Activity "Exporting $ns" -Completed
    $namespacesOut += [ordered]@{ name = $ns; classes = @($classesOut) }
}

# Performance snapshot for the Traffic overlay. Formatted counters need two reads.
$null = Get-CimCityTraffic
Start-Sleep -Seconds 1
$perf = Get-CimCityTraffic

# With -ConfigMgr: deployment and software update status, keyed "<site namespace>|<class>".
if ($site) { foreach ($e in (Get-CimCitySiteTraffic $site).GetEnumerator()) { $perf[$e.Key] = $e.Value } }

$out = [ordered]@{
    format     = 'cimcity/1'
    machine    = $env:COMPUTERNAME
    os         = (Get-CimInstance Win32_OperatingSystem).Caption
    exportedAt = (Get-Date).ToString('o')
    namespaces = @($namespacesOut)
    perf       = $perf
}
$out | ConvertTo-Json -Depth 8 -Compress | Set-Content -Path $Path -Encoding UTF8
Write-Host "Saved $Path. Import it in CimCity with Data > Import."
