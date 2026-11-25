# CimShared.ps1: CIM reads shared by Export-CimCity.ps1 (Program.cs keeps the same lists; web/build.py checks they match).
# build.py inlines this file at each script's marker line; from the repo they dot-source it.
# Keep it ASCII: the exporter is saved from the page without a BOM.

# Classes that are slow, huge or have side effects when enumerated.
# Win32_Product triggers an MSI consistency check on every installed product.
$skipInstances = '^(Win32_Product|CIM_DataFile|CIM_Directory|Win32_Directory|CIM_LogicalFile|Win32_ShortcutFile|' +
                 'Win32_CodecFile|Win32_NTLogEvent|Win32_ReliabilityRecords|Win32_Perf.*|SMS_StatusMessage|SMS_StatMsg.*|SMS_StatInsStr|SMS_StatAttr|__.*)$'
# Providers whose classes are never read, whatever their names. MSIProv is the Windows Installer provider: reading any of its
# classes (Win32_Product, Win32_SoftwareFeature, Win32_Patch, ...) makes Windows Installer check and reconfigure every
# installed product (MsiInstaller event 1035 for each one).
$skipProviders = '^(MSIProv)$'
# Classes that are listed and counted but never read one resident at a time (GET /api/instance) or filtered (prop/value
# on GET /api/instances). GetInstance by key on SMS_SupportedPlatformsOfflineServicing makes the SMS Provider fetch
# SMS_OSDeploymentKitSupportedPlatforms with the same keys, hit an access violation and take its WmiPrvSE process down
# (seen on a current-branch site, every time). A filtered read was never tried, so it is refused too.
# One name per entry, matched in any letter case. SkipByKey in desktop/CimCity.Desktop/Program.cs must hold the same names
# (build.py --self-check compares them). Add a class only with evidence that reading it by key crashes the provider.
$skipByKey = @('SMS_SupportedPlatformsOfflineServicing', 'SMS_OSDeploymentKitSupportedPlatforms')
# Desktop app only (Program.cs): "ns|class" for classes whose read by key or filtered read answered 0x00040004 this session.
$keyCrash = @{}
# Account classes enumerate the whole domain unless filtered to local accounts.
$filters = @{ Win32_Account = 'LocalAccount=TRUE'; Win32_UserAccount = 'LocalAccount=TRUE'; Win32_Group = 'LocalAccount=TRUE' }

# -Full (one resident, GET /api/instance): strings up to 1,000,000 characters, the first 50 of a list, and embedded
# objects as text, e.g. SMS_CollectionRuleQuery{RuleName=All Systems; QueryID=1}.
function ConvertTo-PlainValue($v, [switch]$Full) {
    if ($null -eq $v) { return $null }
    if ($v -is [Microsoft.Management.Infrastructure.CimInstance]) {
        if (-not $Full) { return $null }
        $row = ConvertTo-CimCityRow $v -Full
        return "$($v.CimSystemProperties.ClassName){$(@($row.Keys | ForEach-Object { "$_=$($row[$_])" }) -join '; ')}"
    }
    if ($v -is [datetime]) { return $v.ToString('o') }
    $max = if ($Full) { 1000000 } else { 200 }
    if ($v -is [string]) { if ($v.Length -gt $max) { return $v.Substring(0, $max) + '...' } return $v }
    # 64-bit integers go as text: a JSON number above 2^53 is rounded in the page (SMS RecordID values are about 7.2e16).
    if ($v -is [long] -or $v -is [uint64]) { return "$v" }
    if ($v -is [bool] -or $v -is [ValueType]) { return $v }
    if ($v -is [System.Collections.IEnumerable]) {
        $items = if ($Full) { @($v | Select-Object -First 50 | ForEach-Object { "$(ConvertTo-PlainValue $_ -Full)" }) }
                 else { @($v | Select-Object -First 8 | ForEach-Object { "$_" }) }
        return ($items -join ', ')
    }
    return "$v"
}

# One resident as a plain row: property name -> value, empty values left out.
function ConvertTo-CimCityRow($inst, [switch]$Full) {
    $row = [ordered]@{}
    foreach ($pp in $inst.CimInstanceProperties) {
        # A key is never cut, in a list row either: the page sends it back to open the resident (an MSFT_Partition ObjectId is over 200 characters).
        $val = ConvertTo-PlainValue $pp.Value -Full:($Full -or "$($pp.Flags)" -match '\bKey\b')
        if ($null -ne $val -and "$val" -ne '') { $row[$pp.Name] = $val }
    }
    $row
}

# Why a class (from Get-CimClass) is never read, or nothing when it can be: it is on the skip list by name or by provider,
# abstract, or an association.
function Get-CimCitySkipReason($c) {
    $q = $c.CimClassQualifiers
    if ($c.CimClassName -match $skipInstances -or "$($q['provider'].Value)" -match $skipProviders) { return 'Reading this class is slow or has side effects, so live mode never reads it.' }
    if ($null -ne $q['Abstract'] -or $null -ne $q['Association']) { return 'Abstract and association classes are not read live.' }
}

# One cimcity/1 class without its residents: n, s, a, as, p, m. Callers add c, cx, i.
function ConvertTo-CimCityClass($c) {
    $q = $c.CimClassQualifiers
    $props = foreach ($p in $c.CimClassProperties) {
        $o = [ordered]@{ n = $p.Name; t = "$($p.CimType)"; k = ($null -ne $p.Qualifiers['Key']) }
        if ($p.ReferenceClassName) { $o.r = $p.ReferenceClassName }
        $o
    }
    [ordered]@{
        n  = $c.CimClassName
        s  = $c.CimSuperClassName
        a  = ($null -ne $q['Abstract'])
        as = ($null -ne $q['Association'])
        p  = @($props)
        m  = @($c.CimClassMethods | ForEach-Object { $_.Name })
    }
}

# Counts up to $CountCap residents and returns the first $MaxInstances as plain rows: { c, cx, i }.
# Throws on any CIM error; Get-CimCityErrorCode maps it.
# -Shallow skips subclasses, so a parent class can't reach a skip-list class (CIM_Product -> Win32_Product).
# -KeyOnly asks for key properties only: a cheaper count (GET /api/count).
# -Skip pages: the rows after the first $Skip. -Where is a WQL condition the host built from a validated property and
# value (never text from the page); a filtered read can't be shallow, so the host allows it only on a class without subclasses.
function Read-CimCityInstances([string]$Namespace, [string]$ClassName, [int]$MaxInstances, [int]$TimeoutSec, [int]$CountCap, [switch]$Shallow, [switch]$KeyOnly, [int]$Skip, [string]$Where) {
    # ErrorAction Stop: provider errors must throw so callers can map them (non-terminating ones were missed).
    $splat = @{ Namespace = $Namespace; ClassName = $ClassName; OperationTimeoutSec = $TimeoutSec; ErrorAction = 'Stop' }
    # -Filter with -Shallow is rejected by some providers (Win32_UserAccount: 0x80041008); filtered classes have no skip-list children.
    $f = @($filters[$ClassName], $Where) | Where-Object { $_ }
    if ($f) { $splat.Filter = $f -join ' AND ' } elseif ($Shallow) { $splat.Shallow = $true }
    if ($KeyOnly) { $splat.KeyOnly = $true }
    # Stops reading after $CountCap residents: ConfigMgr classes can hold millions.
    $all = @(Get-CimInstance @splat | Select-Object -First $CountCap)
    $samples = foreach ($inst in ($all | Select-Object -Skip $Skip -First $MaxInstances)) { ConvertTo-CimCityRow $inst }
    [ordered]@{ c = $all.Count; cx = ($all.Count -ge $CountCap); i = @($samples) }
}

# One resident by its key values, with every property (GET /api/instance). A list from the SMS Provider leaves lazy
# properties empty (a collection's rules, an application's SDMPackageXML); GetInstance by key fills them in.
# $Keys: key property name -> typed value. Throws on any CIM error, NotFound included.
function Read-CimCityInstance([string]$Namespace, [string]$ClassName, [hashtable]$Keys, [int]$TimeoutSec) {
    $k = New-CimInstance -Namespace $Namespace -ClassName $ClassName -Property $Keys -Key @($Keys.Keys) -ClientOnly
    ConvertTo-CimCityRow (Get-CimInstance -InputObject $k -OperationTimeoutSec $TimeoutSec -ErrorAction Stop) -Full
}

# The error codes that mean a timeout: 0x80338029 (operation timed out), 0x800705B4 (ERROR_TIMEOUT) and 0x00040004
# (WBEM_S_TIMEDOUT, what a GetInstance through the SMS Provider reports when it runs past the limit).
function Test-CimCityTimeoutCode([uint32]$hr) { @(2150858793, 2147943860, 262148) -contains $hr }

# A CIM error as a live-contract code, from the MI result (NativeErrorCode: 2 AccessDenied, 3 InvalidNamespace, 5 InvalidClass,
# 6 NotFound) and the HRESULT in its ErrorData (error_Code), never message text. MI has no timeout result: a timeout is
# Failed with a timeout HRESULT. An access-denied HRESULT is denied whatever the result says: WBEM_E_ACCESS_DENIED (0x80041003)
# and E_ACCESSDENIED (0x80070005), so a provider that wraps its refusal in a generic failure still reads as denied.
# NotSupported (7) or WBEM_E_NOT_SUPPORTED (0x8004100C) is unsupported: the provider can't list the class, so it never will.
function ConvertTo-CimCityCode([int]$Native, [uint32]$Hr) {
    if ($Native -eq 2 -or @(2147749891, 2147942405) -contains $Hr) { return 'denied' }
    if (@(3, 5, 6) -contains $Native) { return 'notfound' }
    if ($Native -eq 7 -or $Hr -eq 2147749900) { return 'unsupported' }
    if (Test-CimCityTimeoutCode $Hr) { return 'timeout' }
    'failed'
}

# The CimException in a caught error, or $null. Walks inner exceptions and wrapped ErrorRecords (ActionPreferenceStopException
# carries the CimException there).
function Get-CimCityException($err) {
    $e = $err.Exception
    while ($e -and $e.GetType().FullName -ne 'Microsoft.Management.Infrastructure.CimException') {
        if ($e.ErrorRecord -and $e.ErrorRecord.Exception -and -not [object]::ReferenceEquals($e.ErrorRecord.Exception, $e)) { $e = $e.ErrorRecord.Exception }
        else { $e = $e.InnerException }
    }
    $e
}

# The HRESULT in a CimException's ErrorData (error_Code), 0 when it has none. (StatusCode can hold a raw HRESULT that overflows [int].)
function Get-CimCityHr($e) { try { [uint32]$e.ErrorData.CimInstanceProperties['error_Code'].Value } catch { 0 } }

# Maps a caught CIM error to a live-contract code (ConvertTo-CimCityCode); a read that ran its full limit is a timeout either way.
# internal when the error isn't a CimException.
function Get-CimCityErrorCode($err, [double]$ElapsedSec, [int]$TimeoutSec) {
    $e = Get-CimCityException $err
    if (-not $e) { return 'internal' }
    $code = ConvertTo-CimCityCode ([int]$e.NativeErrorCode) (Get-CimCityHr $e)
    if ($code -eq 'failed' -and $ElapsedSec -ge $TimeoutSec) { return 'timeout' }
    $code
}

# Why $Class is never read by key (GET /api/instance) or, with -Filter, filtered (prop/value on /api/instances), or
# nothing when it can be: it is on $skipByKey, or such a read of it answered 0x00040004 this session.
function Get-CimCityKeyReadBlock($Ns, $Class, [switch]$Filter) {
    if ($skipByKey -contains $Class) {
        if ($Filter) { return 'This class is never filtered live: a read by key crashes the SMS Provider, and a filtered read is not known to be safe.' }
        return 'This class is never read one resident at a time: that read crashes the SMS Provider.'
    }
    if ($keyCrash.ContainsKey("$Ns|$Class")) {
        'A read of this class by key or with a filter answered 0x00040004 (timed out) in this session, which is what an SMS Provider crash looks like, so it isn''t read that way again until the host restarts. Its list and count still work.'
    }
}

# After a read by key or a filtered read fails: if it answered 0x00040004 (WBEM_S_TIMEDOUT), block that class for such reads
# for the session (Get-CimCityKeyReadBlock), with one line on stderr. The known SMS Provider crash looked exactly like
# this: the provider process died and the call ran to its limit. A slow provider gets the same answer; a list or count that
# times out doesn't count, because big site classes do that on a 2 s background count.
function Register-CimCityKeyCrash([uint32]$Hr, $Ns, $Class) {
    if ($Hr -ne 262148 -or $keyCrash.ContainsKey("$Ns|$Class")) { return }
    $keyCrash["$Ns|$Class"] = $true
    [Console]::Error.WriteLine("CimCity: $Class in $Ns answered 0x00040004 to a read by key or filter; not read that way again this session.")
}

# -ConfigMgr (exporter): the local site's namespace, root\SMS\site_<code>, from SMS_ProviderLocation in root\SMS.
# Throws a message for the user when access is denied or there is no SMS Provider here.
function Get-CimCitySiteNamespace {
    $loc = $null
    try {
        $loc = @(Get-CimInstance -Namespace root\SMS -ClassName SMS_ProviderLocation -Filter 'ProviderForLocalSite=TRUE' -OperationTimeoutSec 10 -ErrorAction Stop)[0]
    } catch {
        if ((Get-CimCityErrorCode $_ 0 10) -eq 'denied') {
            throw 'Access denied to the SMS Provider (root\SMS). Use an account that has a role in Configuration Manager. Running PowerShell as administrator doesn''t help.'
        }
    }
    if (-not $loc) { throw 'No SMS Provider for a local site found. Run this on the site server or the SMS Provider machine.' }
    "root\SMS\site_$($loc.SiteCode)"
}

# Does this account have a role in Configuration Manager? The site adds every administrative user to the local SMS Admins
# group and removes it with the last role, so the group in the caller's token is the sign. An account without a role is not
# refused on the SMS Provider machine: every class answers, most with no residents. $true when it can't be told (no such group).
# A role granted since this logon shows only after signing in again. -Group names another group, so the check can be tested
# against groups the account is and isn't in, without a site or a role-less account.
function Test-CimCitySiteRole([string]$Group = 'SMS Admins') {
    try {
        $sid = (New-Object Security.Principal.NTAccount $Group).Translate([Security.Principal.SecurityIdentifier])
        [Security.Principal.WindowsIdentity]::GetCurrent().Groups.Contains($sid)
    } catch { $true }
}
$noSiteRole = 'This account isn''t in the SMS Admins group on this machine, so it probably has no role in Configuration Manager. Most buildings will be empty: the SMS Provider answers, but only a few of its metadata classes, such as SMS_AdminRole and SMS_AvailableOperation, have residents.'

# The Traffic snapshot (export perf, live GET /api/traffic): CPU, processes, disks, network, memory, one read each.
# Formatted counters are a delta since the previous read, so the first read can be all zeros. A section that fails is left out.
function Get-CimCityTraffic([int]$TimeoutSec = 5) {
    $perf = [ordered]@{}
    $get = { param($c, $f) Get-CimInstance -ClassName $c -Filter $f -OperationTimeoutSec $TimeoutSec -ErrorAction Stop }
    try {
        $cores = [Environment]::ProcessorCount
        $cpu = [int](& $get Win32_PerfFormattedData_PerfOS_Processor "Name='_Total'").PercentProcessorTime
        $perf.Win32_Processor = [ordered]@{ metric = 'CPU %'; load = $cpu; top = @() }
        # Every process using CPU, busiest first (up to 50). Name is like msedge#3; IDProcess is its ProcessId.
        $top = @(& $get Win32_PerfFormattedData_PerfProc_Process "Name<>'_Total' AND Name<>'Idle'" |
                 ForEach-Object { [ordered]@{ name = $_.Name; pid = [int]$_.IDProcess; value = [math]::Round($_.PercentProcessorTime / $cores, 1) } } |
                 Where-Object { $_.value -gt 0 } | Sort-Object { $_.value } -Descending | Select-Object -First 50)
        # Leave out this PowerShell process (the exporter): reading ~300 process counters every
        # few seconds is real CPU, and the city shouldn't glow at its own measuring.
        $self = @($top | Where-Object { $_.pid -eq $PID })
        if ($self.Count) { $cpu = [int][math]::Max(0, $cpu - $self[0].value); $top = @($top | Where-Object { $_.pid -ne $PID }) }
        $perf.Win32_Processor.load = $cpu
        $perf.Win32_Process = [ordered]@{ metric = 'CPU %'; load = $cpu; top = $top }
    } catch { }
    try {
        $top = @(& $get Win32_PerfFormattedData_PerfDisk_LogicalDisk "Name<>'_Total'" | ForEach-Object { [ordered]@{ name = $_.Name; value = [math]::Min(100, [int]$_.PercentDiskTime) } })
        $perf.Win32_LogicalDisk = [ordered]@{ metric = 'Disk time %'; load = [int](($top | ForEach-Object { $_.value } | Measure-Object -Maximum).Maximum); top = $top }
    } catch { }
    try {
        $top = @(& $get Win32_PerfFormattedData_Tcpip_NetworkInterface 'CurrentBandwidth>0' |
                 ForEach-Object { [ordered]@{ name = $_.Name; value = [math]::Min(100, [math]::Round(800 * $_.BytesTotalPersec / $_.CurrentBandwidth, 1)) } })
        $perf.Win32_NetworkAdapter = [ordered]@{ metric = 'Bandwidth %'; load = [int](($top | ForEach-Object { $_.value } | Measure-Object -Maximum).Maximum); top = $top }
    } catch { }
    try {
        $os = Get-CimInstance -ClassName Win32_OperatingSystem -OperationTimeoutSec $TimeoutSec -ErrorAction Stop
        $free = 1024 * [double]$os.FreePhysicalMemory; $total = 1024 * [double]$os.TotalVisibleMemorySize   # KB in WMI, bytes here
        $perf.Win32_PhysicalMemory = [ordered]@{ metric = 'Memory used %'; load = [int](100 - 100 * $free / $total); top = @(); used = $total - $free; total = $total }
    } catch { }
    $perf
}

# A Traffic entry that couldn't be read: { error: { code, detail } } in place of metric, load and top. The page leaves
# its building untinted, and anyone reading the answer sees why, instead of an entry that is just missing.
function New-CimCityTrafficError($err, $sw, [int]$TimeoutSec) {
    $code = Get-CimCityErrorCode $err $sw.Elapsed.TotalSeconds $TimeoutSec
    [ordered]@{ error = [ordered]@{ code = $code; detail = $(if ($code -eq 'internal') { $err.Exception.GetType().FullName } else { $err.Exception.Message }) } }
}

# The Configuration Manager part of the Traffic snapshot (export perf with -ConfigMgr, live GET /api/traffic), keyed
# "<site namespace>|<class>": deployments in progress or failing, and deployed software updates that devices are missing.
# A section with nothing to report is left out; one that fails is an error entry (New-CimCityTrafficError).
function Get-CimCitySiteTraffic([string]$Site, [int]$TimeoutSec = 60) {
    $perf = [ordered]@{}
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        $ds = @(Get-CimInstance -Namespace $Site -ClassName SMS_DeploymentSummary -OperationTimeoutSec $TimeoutSec -ErrorAction Stop | Where-Object { $_.NumberTargeted -gt 0 })
        $targeted = ($ds | Measure-Object NumberTargeted -Sum).Sum
        $busy = ($ds | ForEach-Object { $_.NumberInProgress + $_.NumberErrors } | Measure-Object -Sum).Sum
        $top = @($ds | Sort-Object { ($_.NumberInProgress + $_.NumberErrors) / $_.NumberTargeted } -Descending | Select-Object -First 5 |
                 ForEach-Object { [ordered]@{ name = $_.SoftwareName; value = [math]::Round(100 * ($_.NumberInProgress + $_.NumberErrors) / $_.NumberTargeted, 1) } })
        if ($targeted) { $perf["$Site|SMS_DeploymentSummary"] = [ordered]@{ metric = 'Deployments in progress or failing %'; load = [math]::Round(100 * $busy / $targeted, 1); top = $top } }
    } catch { $perf["$Site|SMS_DeploymentSummary"] = New-CimCityTrafficError $_ $sw $TimeoutSec }
    $sw.Restart()
    try {
        # IsDeployed is checked here, not in the filter: 'IsDeployed=TRUE AND NumMissing>0' is a Generic failure from the SMS Provider on a real site.
        $su = @(Get-CimInstance -Namespace $Site -ClassName SMS_SoftwareUpdate -Filter 'NumMissing>0' -OperationTimeoutSec $TimeoutSec -ErrorAction Stop |
                Where-Object { $_.IsDeployed -and $_.NumTotal -gt 0 })
        $top = @($su | Sort-Object { $_.NumMissing / $_.NumTotal } -Descending | Select-Object -First 5 |
                 ForEach-Object { [ordered]@{ name = $_.LocalizedDisplayName; value = [math]::Round(100 * $_.NumMissing / $_.NumTotal, 1) } })
        if ($top.Count) { $perf["$Site|SMS_SoftwareUpdate"] = [ordered]@{ metric = 'Devices missing deployed updates %'; load = $top[0].value; top = $top } }
    } catch { $perf["$Site|SMS_SoftwareUpdate"] = New-CimCityTrafficError $_ $sw $TimeoutSec }
    $perf
}
