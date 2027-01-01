# Runs the exported app from outside, with no test code in it (docs/test-plan.md): from a read-only copy of its folder it
# asks for no elevation, draws in 3D or 2D as the graphics adapter or the settings say, shows a window, draws the city, lists every namespace or fences it off, isn't blank, uses nothing installed on the
# machine, closes when asked with exit code 0, leaves no process, writes only where statement 54 allows, and adds no registry keys for controllers.
#   pwsh app/check-app.ps1 -Exe <CimCity.exe> [-Out <dir>] [-View 3d|2d] [-AsNewUser]
# -View puts that choice in settings.json first, as the app's Settings do, and removes the file again. Without -AsNewUser it
# stops if you have a settings.json of your own.
# -AsNewUser is for CI: it needs elevation, makes a standard user that has never logged on, runs the app as that user, and
# removes the user again. Without it the app runs as you, and only the app's own folders are compared.
# Needs an unlocked desktop. It sends no mouse or keyboard input.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-check", [ValidateSet('', '3d', '2d')][string]$View = '', [switch]$AsNewUser, [int]$TimeoutSec = 120)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Wn {
  public struct Rc { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rc r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr d, uint f);
}
"@
Add-Type -AssemblyName System.Drawing
[void][Wn]::SetProcessDPIAware()
$checks = [Collections.Generic.List[object]]::new()
function Check($name, $ok, $detail) { $checks.Add([pscustomobject]@{ name = $name; ok = [bool]$ok; detail = "$detail" }); "$(if ($ok) { 'PASS' } else { 'FAIL' }) $name ($detail)" }
function Snapshot([string[]]$dirs) {
  $s = @{}
  # For a folder that isn't there, -Recurse would search the whole parent for its name instead.
  foreach ($d in $dirs | Where-Object { Test-Path -LiteralPath $_ }) { Get-ChildItem $d -Recurse -Force -File -ErrorAction SilentlyContinue | ForEach-Object { $s[$_.FullName] = "$($_.Length) $($_.LastWriteTimeUtc.Ticks)" } }
  $s
}
function New-StartInfo($file, $arguments) {
  $i = [Diagnostics.ProcessStartInfo]::new($file, $arguments); $i.UseShellExecute = $false; $i.WorkingDirectory = $env:SystemRoot
  # The environment stays untouched, so that Windows makes one from the user's own profile.
  if ($AsNewUser) { $i.UserName = $user; $i.Domain = '.'; $i.Password = $password; $i.LoadUserProfile = $true }
  $i
}
# A window counts once it has a title and a size: while Godot starts it shows an untitled one, on a slow PC for seconds.
function Shown($p) { $p.Refresh(); $z = New-Object Wn+Rc; $p.MainWindowHandle -ne 0 -and $p.MainWindowTitle -and [Wn]::IsWindowVisible($p.MainWindowHandle) -and [Wn]::GetClientRect($p.MainWindowHandle, [ref]$z) -and $z.R -gt 0 -and $z.B -gt 0 }

New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$from = Split-Path (Resolve-Path $Exe).Path
$dir = Join-Path $(if ($AsNewUser) { $env:SystemDrive + '\' } else { "$env:LOCALAPPDATA\Temp" }) "CimCity read-only $PID"
$app = Join-Path $dir (Split-Path $Exe -Leaf)
$user = "cimcity$PID"; $password = $null; $sid = $null; $p = $null; $start = Get-Date; $settings = $null; $seen = @{}
# The namespaces as this user finds them, in a program of its own: path -> number of classes, "denied" or "error".
function Walk {
  $i = New-StartInfo (Get-Process -Id $PID).Path "-NoProfile -File `"$dir\walk-namespaces.ps1`""
  $i.RedirectStandardOutput = $true; $i.CreateNoWindow = $true
  $w = [Diagnostics.Process]::Start($i); $lines = $w.StandardOutput.ReadToEnd(); $w.WaitForExit()
  $s = @{}; foreach ($l in $lines -split '\r?\n' | Where-Object { $_ -match "`t" }) { $n, $v = $l -split "`t"; $s[$n] = $v }
  $s
}
# What DirectInput makes for each device that looks like a controller, as soon as a program asks for one (#110, statement 54).
function ControllerKeys { @(Get-ChildItem "$hive\System\CurrentControlSet\Control\MediaProperties\PrivateProperties" -Recurse -ErrorAction SilentlyContinue | ForEach-Object Name) }
function Mine { @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($app)) -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $app }) }
try {
  Copy-Item $from $dir -Recurse
  Copy-Item "$PSScriptRoot\walk-namespaces.ps1" $dir
  # The whole list is replaced: Windows 11 gives a folder made in C:\ a right to change it that isn't inherited.
  $acl = [Security.AccessControl.DirectorySecurity]::new(); $acl.SetAccessRuleProtection($true, $false)
  $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]'S-1-1-0', 'ReadAndExecute', 'ContainerInherit, ObjectInherit', 'None', 'Allow'))
  Set-Acl -LiteralPath $dir -AclObject $acl
  icacls "$dir\*" /reset /T /Q | Out-Null
  if ($LASTEXITCODE) { throw 'the folder could not be made read-only' }
  if ($AsNewUser) {
    $password = ConvertTo-SecureString ("Aa1!" + [guid]::NewGuid()) -AsPlainText -Force
    $sid = (New-LocalUser $user -Password $password -Description 'CimCity check, safe to delete').SID.Value
    Add-LocalGroupMember -SID S-1-5-32-545 -Member $user
  }
  # Doubles as the first logon, which makes the profile, before anything is compared.
  $try = [Diagnostics.Process]::Start((New-StartInfo "$env:SystemRoot\System32\cmd.exe" "/c echo x> `"$dir\written.txt`"")); $try.WaitForExit()
  Check 'control: the folder is read-only for this user' (-not (Test-Path "$dir\written.txt")) "$dir, $(if ($AsNewUser) { "new standard user $user" } else { $env:USERNAME })"
  $home_ = if ($AsNewUser) { (Get-CimInstance Win32_UserProfile -Filter "SID='$sid'").LocalPath } else { $env:USERPROFILE }
  if (-not $home_) { throw 'the user has no profile' }
  $local = "$home_\AppData\Local\CimCity"; $roaming = "$home_\AppData\Roaming\CimCity"
  $watched = if ($AsNewUser) { $home_, $env:ProgramData, $env:PUBLIC, "$env:SystemRoot\Temp", $dir } else { $local, $roaming, "$home_\AppData\Roaming\Godot", "$home_\AppData\Local\Godot", $dir }
  if ($View) {
    if (Test-Path "$roaming\settings.json") { throw "$roaming\settings.json is yours: run this without -View" }
    New-Item -ItemType Directory -Force $roaming | Out-Null; $settings = "$roaming\settings.json"
    [IO.File]::WriteAllText($settings, "{`"view`": `"$View`"}")
  }
  $walked = Walk
  $hive = if ($sid) { "Registry::HKEY_USERS\$sid" } else { 'Registry::HKEY_CURRENT_USER' }
  $hadKeys = ControllerKeys
  if ($AsNewUser) { Start-Sleep 5 }   # Windows is still filling the new profile
  $before = Snapshot $watched

  $level = if ([IO.File]::ReadAllText($app, [Text.Encoding]::Latin1) -match 'requestedExecutionLevel\s+level=["''](\w+)["'']') { $Matches[1] } else { '' }
  Check 'it asks for no elevation' ($level -in '', 'asInvoker') "manifest: $(if ($level) { $level } else { 'no level' })"

  $start = Get-Date; $end = $start.AddSeconds($TimeoutSec)
  $p = [Diagnostics.Process]::Start((New-StartInfo $app ''))
  $null = $p.Handle
  $seen[$p.Id] = $p
  # The app may start itself again to change renderer, so every copy is followed, with its handle open: only that tells the
  # exit code later. The one that says how it draws is the app.
  $log = ''; $shownAfter = $null
  while ((Get-Date) -lt $end -and $log -notmatch 'city drawn in|be drawn:|be laid out:|read failed') {
    foreach ($q in Mine) { if (-not $seen[$q.Id]) { try { $null = $q.Handle; $seen[$q.Id] = $q } catch { } } }
    $live = @($seen.Values | Where-Object { -not $_.HasExited } | Sort-Object StartTime)
    if ($live) { $p = $live[-1] } elseif (-not (Mine)) { break }
    if ($log -match 'drawing in' -and $null -eq $shownAfter -and (Shown $p)) { $shownAfter = [int]((Get-Date) - $start).TotalSeconds }
    # Opened for sharing: the app still has its log open.
    if ((Test-Path "$local\app.log") -and (Get-Item "$local\app.log").LastWriteTime -ge $start.AddSeconds(-2)) {
      $s = [IO.File]::Open("$local\app.log", 'Open', 'Read', 'ReadWrite'); $r = [IO.StreamReader]::new($s); $log = $r.ReadToEnd(); $r.Dispose()
    }
    Start-Sleep -Milliseconds 100
  }
  $up = -not $p.HasExited -and (Shown $p)
  Check 'Windows shows its window' $up $(if ($up) { "'$($p.MainWindowTitle)' after $($shownAfter ?? 'unknown') s" } elseif ($p.HasExited) { 'it ended with 0x{0:X8}' -f $p.ExitCode } else { 'none with a title and a size' })

  # The adapter's name is the app's own word, but what follows from it is worked out here.
  $drawn = if ($log -match 'drawing in (2D|3D) \((automatic|chosen in Settings)\), (.*), (\w+) on (\w+)') { @{ view = $Matches[1]; why = $Matches[2]; adapter = $Matches[3]; method = $Matches[4]; driver = $Matches[5] } } else { @{} }
  $wantView = if ($View) { $View.ToUpper() } elseif ($drawn.adapter -match 'Basic Render|no graphics adapter') { '2D' } else { '3D' }
  $wantMethod = if ($wantView -eq '2D' -or $drawn.adapter -match 'Basic Render|no graphics adapter') { 'gl_compatibility' } else { 'forward_plus' }
  $ended = @($seen.Values | Where-Object { $_.Id -ne $p.Id })
  Check 'it draws as the adapter or the settings say' ($drawn.view -eq $wantView -and $drawn.method -eq $wantMethod -and $drawn.why -eq $(if ($View) { 'chosen in Settings' } else { 'automatic' }) -and
    $ended.Count -eq [int]($wantMethod -eq 'gl_compatibility') -and -not ($ended | Where-Object { -not $_.HasExited -or $_.ExitCode })) "$($drawn.view ?? 'nothing') ($($drawn.why)), $($drawn.method) on $($drawn.driver), $($drawn.adapter); $($ended.Count) restarts, exit codes $(($ended | Where-Object HasExited | ForEach-Object { '0x{0:X8}' -f $_.ExitCode }) -join ', ')"
  Check 'it draws its city that way' ($log -match 'city drawn in (2D|3D) in \S+ s: ([\d,. ]+) models' -and $Matches[1] -eq $wantView -and [int]($Matches[2] -replace '\D') -gt 1000) $(if ($log -match 'city drawn in.*|the city couldn.*') { $Matches[0].Trim() } else { 'no word of it' })
  $listed = @{}
  foreach ($l in $log -split '\r?\n') {
    if ($l -match '^\S+ \S+ (root.*?): (?:(\d+) classes listed$|(Fenced off)|(Roadworks))') { $listed[$Matches[1]] = if ($Matches[2]) { $Matches[2] } elseif ($Matches[3]) { 'denied' } else { 'error' } }
  }

  if ($up) {
    $h = $p.MainWindowHandle
    $r = New-Object Wn+Rc; [void][Wn]::GetClientRect($h, [ref]$r)
    # A software adapter can take seconds over the first picture of the city, so look again until its grass shows.
    $looked = [Diagnostics.Stopwatch]::StartNew()
    do {
      if ($looked.Elapsed.TotalSeconds -gt 1) { Start-Sleep 1 }
      $b = New-Object Drawing.Bitmap $r.R, $r.B; $g = [Drawing.Graphics]::FromImage($b); $d = $g.GetHdc(); [void][Wn]::PrintWindow($h, $d, 3); $g.ReleaseHdc($d); $g.Dispose()   # what's in the window, whatever lies over it
      $colours = [Collections.Generic.HashSet[int]]::new(); $green = 0; $all = 0
      for ($y = 0; $y -lt $b.Height; $y += 4) { for ($x = 0; $x -lt $b.Width; $x += 4) { $c = $b.GetPixel($x, $y); [void]$colours.Add($c.ToArgb()); $all++; if ($c.G - $c.R -gt 25 -and $c.G - $c.B -gt 25) { $green++ } } }
      $b.Save("$Out\app.png"); $b.Dispose()
    } until ($green -gt $all * .1 -or $looked.Elapsed.TotalSeconds -gt 30)
    Check 'the city can be seen' ($green -gt $all * .1) "$([int](100 * $green / $all))% of the window is grass or roofs, $([int]$looked.Elapsed.TotalSeconds) s after the log said so"
    Check 'the window isn''t blank' ($colours.Count -gt 20) "$($colours.Count) colours sampled, $($r.R)x$($r.B)"

    # "Nothing installed first": every library comes with the app or with Windows (its Defender looks into every .NET
    # program from its own folder), and none is the Visual C++ runtime.
    $p.Refresh(); $mods = @($p.Modules | ForEach-Object FileName)
    $alien = @($mods | Where-Object { -not $_.StartsWith("$dir\", 'OrdinalIgnoreCase') -and -not $_.StartsWith("$env:ProgramData\Microsoft\Windows Defender\", 'OrdinalIgnoreCase') -and (-not $_.StartsWith("$env:SystemRoot\", 'OrdinalIgnoreCase') -or $_ -match '\\(vcruntime|msvcp|concrt|mfc)\d+[^\\]*$') })
    Check 'it uses nothing installed on the machine' (($mods -match 'coreclr\.dll$') -and -not $alien) "$($mods.Count) modules, .NET from $(@($mods -match 'coreclr\.dll$')[0]), others: $(if ($alien) { $alien -join '; ' } else { 'none' })"

    # Only while the app runs: Windows unloads a new user's registry with their last process.
    $keys = ControllerKeys; $added = @($keys | Where-Object { $_ -notin $hadKeys })
    Check 'it adds no keys for controllers to the registry' ((Test-Path "$hive\Software") -and -not $added) $(if ($added) { "$($added.Count) added: " + (($added | ForEach-Object { $_ -replace '^.*PrivateProperties\\' }) -join '; ') } else { "$($hadKeys.Count) before, $($keys.Count) now" })

    [void]$p.CloseMainWindow()
    $ended = $p.WaitForExit(15000)
    Check 'it closes when asked, with exit code 0' ($ended -and $p.ExitCode -eq 0) $(if ($ended) { '0x{0:X8}' -f $p.ExitCode } else { 'still running after 15 s' })
    Check 'it leaves no process' (-not (Mine)) "$((Mine).Count) left"
  }

  $after = Snapshot $watched
  $changed = @($after.Keys | Where-Object { $before[$_] -ne $after[$_] } | Sort-Object)
  if ($AsNewUser) {
    # Outside the profile, only what this user owns: other programs write there too.
    $changed = @($changed | Where-Object { $f = $_; $f.StartsWith("$home_\") -or $f.StartsWith("$dir\") -or $(try { (Get-Acl -LiteralPath $f).GetOwner([Security.Principal.SecurityIdentifier]).Value -eq $sid } catch { $false }) })
  }
  $changed | Set-Content "$Out\files.txt"
  # Windows keeps the user's registry hives, encryption keys and its own data for every program there. SFAP is Windows
  # 11's: a new user gets it from running cmd.exe alone. D3DSCache is Direct3D's own cache, for every program that draws with it.
  $windows = '\\NTUSER\.DAT|\\ntuser\.ini$|\\AppData\\Roaming\\Microsoft\\Protect\\|\\AppData\\Local\\D3DSCache\\|\\AppData\\Local\\Microsoft\\Windows\\(UsrClass\.dat|Notifications|Caches|Explorer|WebCache|INetCache|History|SFAP)'
  $other = @($changed | Where-Object { $_ -ne "$local\app.log" -and $_ -notmatch $windows })
  Check 'it writes only its log' (-not $other -and $changed -contains "$local\app.log") $(if ($other) { $other -join '; ' } else { "$($changed.Count) changed files, the rest are Windows' own" })
  $wrong = @(@($walked.Keys) + @($listed.Keys) | Sort-Object -Unique | Where-Object { $listed[$_] -ne $walked[$_] } | ForEach-Object { "$_ is $($listed[$_] ?? 'missing'), PowerShell finds $($walked[$_] ?? 'nothing')" })
  # Windows adds classes while the app reads, such as performance counters. So what differs is counted once more, and has to match now. That's
  # done here, after the files were compared, because PowerShell writes files of its own as this user.
  $moved = 0
  if ($wrong) {
    $again = Walk; $first = $wrong.Count
    $wrong = @(@($walked.Keys) + @($again.Keys) + @($listed.Keys) | Sort-Object -Unique | Where-Object { $listed[$_] -ne $walked[$_] -and $listed[$_] -ne $again[$_] } | ForEach-Object { "$_ is $($listed[$_] ?? 'missing'), PowerShell finds $($walked[$_] ?? 'nothing') and then $($again[$_] ?? 'nothing')" })
    $moved = $first - $wrong.Count
  }
  Check 'every namespace is listed with every class, or fenced off' ($walked.Count -gt 20 -and [int]($listed['root\cimv2'] -replace '\D') -gt 500 -and -not $wrong) $(
    "$($listed.Count) listed, $(@($listed.Values -eq 'denied').Count) of them fenced off, $(@($listed.Values -eq 'error').Count) roadworks; PowerShell finds $($walked.Count), $(@($walked.Values -eq 'denied').Count) of them denied; root\cimv2: $($listed['root\cimv2'] ?? 'nothing')$(if ($moved) { "; $moved changed while it ran" })$(if ($wrong) { '; ' + (@($wrong | Select-Object -First 10) -join '; ') })")
  $built = if ($log -match 'city laid out in ([\d.]+) s: (.*), ([\d,.]+) buildings?\. Plan ([0-9A-F]{12})') { @{ s = $Matches[1]; kinds = $Matches[2]; n = [int]($Matches[3] -replace '\D'); plan = $Matches[4] } } else { @{ n = -1 } }
  $classes = [int]($listed.Values | Where-Object { $_ -match '^\d+$' } | Measure-Object -Sum).Sum
  Check 'the city is laid out, with a building for every class' ($built.n -eq $classes) "$($built.n) buildings for $classes classes, $($built.kinds), plan $($built.plan) in $($built.s) s"
  # Statement 15: the machine's own ID is only ever used as a hash.
  $id = (Get-ItemProperty HKLM:\SOFTWARE\Microsoft\Cryptography).MachineGuid
  $told = @("$local\app.log", "$roaming\settings.json" | Where-Object { (Test-Path $_) -and [IO.File]::ReadAllText($_).Contains($id, 'OrdinalIgnoreCase') })
  Check 'the machine ID is in nothing it wrote' ($id.Length -gt 30 -and -not $told) $(if ($told) { $told -join '; ' } else { 'app.log and the settings' })
  $left = @(if (Test-Path $roaming) { Get-ChildItem $roaming -Recurse -Force | ForEach-Object FullName | Where-Object { $_ -ne $settings } })
  Check '%APPDATA%\CimCity holds only settings' (-not $left) $(if ($left) { $left -join '; ' } else { if ($settings) { "only settings.json: $([IO.File]::ReadAllText($settings))" } else { 'empty, nothing was chosen' } })
  if (Test-Path "$local\app.log") { Copy-Item "$local\app.log" $Out }
} catch { Check 'the run finished' $false "$($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)" }
finally {
  foreach ($q in Mine) { $q.Kill(); [void]$q.WaitForExit(5000) }
  if ($settings) { Remove-Item $settings -ErrorAction SilentlyContinue }
  if ($sid) { Start-Sleep 2; Remove-LocalUser -SID $sid; Get-CimInstance Win32_UserProfile -Filter "SID='$sid'" | Remove-CimInstance -ErrorAction SilentlyContinue }
  if (Test-Path $dir) { icacls $dir /reset /T /Q | Out-Null; Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue }
  ConvertTo-Json @{ started = $start; machine = $env:COMPUTERNAME; exe = $Exe; newUser = [bool]$AsNewUser; checks = $checks } -Depth 5 | Set-Content "$Out\check.json"
}
exit $(if ($checks.ok -contains $false) { 1 } else { 0 })
