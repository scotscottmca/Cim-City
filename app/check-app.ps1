# Runs the exported app from outside, with no test code in it (docs/test-plan.md): from a read-only copy of its folder it
# asks for no elevation, shows a window, lists every namespace or fences it off, isn't blank, uses nothing installed on the
# machine, closes when asked with exit code 0, leaves no process, and writes only where statement 54 allows.
#   pwsh app/check-app.ps1 -Exe <CimCity.exe> [-Out <dir>] [-AsNewUser]
# -AsNewUser is for CI: it needs elevation, makes a standard user that has never logged on, runs the app as that user, and
# removes the user again. Without it the app runs as you, and only the app's own folders are compared.
# Needs an unlocked desktop. It puts the window on top for a moment, but sends no mouse or keyboard input.
param([Parameter(Mandatory)][string]$Exe, [string]$Out = "$env:TEMP\cimcity-check", [switch]$AsNewUser, [int]$TimeoutSec = 120)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Wn {
  public struct Rc { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rc r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref Rc p);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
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
$user = "cimcity$PID"; $password = $null; $sid = $null; $p = $null; $start = Get-Date
# The namespaces as this user finds them, in a program of its own: path -> number of classes, "denied" or "error".
function Walk {
  $i = New-StartInfo (Get-Process -Id $PID).Path "-NoProfile -File `"$dir\walk-namespaces.ps1`""
  $i.RedirectStandardOutput = $true; $i.CreateNoWindow = $true
  $w = [Diagnostics.Process]::Start($i); $lines = $w.StandardOutput.ReadToEnd(); $w.WaitForExit()
  $s = @{}; foreach ($l in $lines -split '\r?\n' | Where-Object { $_ -match "`t" }) { $n, $v = $l -split "`t"; $s[$n] = $v }
  $s
}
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
  $walked = Walk
  if ($AsNewUser) { Start-Sleep 5 }   # Windows is still filling the new profile
  $before = Snapshot $watched

  $level = if ([IO.File]::ReadAllText($app, [Text.Encoding]::Latin1) -match 'requestedExecutionLevel\s+level=["''](\w+)["'']') { $Matches[1] } else { '' }
  Check 'it asks for no elevation' ($level -in '', 'asInvoker') "manifest: $(if ($level) { $level } else { 'no level' })"

  $start = Get-Date; $end = $start.AddSeconds($TimeoutSec)
  $p = [Diagnostics.Process]::Start((New-StartInfo $app ''))
  $null = $p.Handle
  while ((Get-Date) -lt $end -and -not $p.HasExited -and -not (Shown $p)) { Start-Sleep -Milliseconds 250 }
  $up = -not $p.HasExited -and (Shown $p)
  Check 'Windows shows its window' $up $(if ($up) { "'$($p.MainWindowTitle)' after $([int]((Get-Date) - $start).TotalSeconds) s" } elseif ($p.HasExited) { 'it ended with 0x{0:X8}' -f $p.ExitCode } else { 'none with a title and a size' })

  $log = ''
  while ($up -and (Get-Date) -lt $end -and -not $p.HasExited -and $log -notmatch 'namespaces read in') {
    # Opened for sharing: the app still has its log open.
    if ((Test-Path "$local\app.log") -and (Get-Item "$local\app.log").LastWriteTime -ge $start.AddSeconds(-2)) {
      $s = [IO.File]::Open("$local\app.log", 'Open', 'Read', 'ReadWrite'); $r = [IO.StreamReader]::new($s); $log = $r.ReadToEnd(); $r.Dispose()
    }
    Start-Sleep -Milliseconds 250
  }
  $listed = @{}
  foreach ($l in $log -split '\r?\n') {
    if ($l -match '^\S+ \S+ (root.*?): (?:(\d+) classes listed$|(Fenced off)|(Roadworks))') { $listed[$Matches[1]] = if ($Matches[2]) { $Matches[2] } elseif ($Matches[3]) { 'denied' } else { 'error' } }
  }

  if ($up) {
    $h = $p.MainWindowHandle
    [void][Wn]::SetWindowPos($h, [IntPtr]-1, 0, 0, 0, 0, 0x13); Start-Sleep 1
    $r = New-Object Wn+Rc; [void][Wn]::GetClientRect($h, [ref]$r); $o = New-Object Wn+Rc; [void][Wn]::ClientToScreen($h, [ref]$o)
    $b = New-Object Drawing.Bitmap $r.R, $r.B; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($o.L, $o.T, 0, 0, $b.Size); $g.Dispose()
    [void][Wn]::SetWindowPos($h, [IntPtr]-2, 0, 0, 0, 0, 0x13)
    $colours = [Collections.Generic.HashSet[int]]::new()
    for ($y = 0; $y -lt $b.Height; $y += 2) { for ($x = 0; $x -lt $b.Width; $x += 2) { [void]$colours.Add($b.GetPixel($x, $y).ToArgb()) } }
    $b.Save("$Out\app.png"); $b.Dispose()
    Check 'the window isn''t blank' ($colours.Count -gt 20) "$($colours.Count) colours sampled, $($r.R)x$($r.B)"

    # "Nothing installed first": every library comes with the app or with Windows (its Defender looks into every .NET
    # program from its own folder), and none is the Visual C++ runtime.
    $p.Refresh(); $mods = @($p.Modules | ForEach-Object FileName)
    $alien = @($mods | Where-Object { -not $_.StartsWith("$dir\", 'OrdinalIgnoreCase') -and -not $_.StartsWith("$env:ProgramData\Microsoft\Windows Defender\", 'OrdinalIgnoreCase') -and (-not $_.StartsWith("$env:SystemRoot\", 'OrdinalIgnoreCase') -or $_ -match '\\(vcruntime|msvcp|concrt|mfc)\d+[^\\]*$') })
    Check 'it uses nothing installed on the machine' (($mods -match 'coreclr\.dll$') -and -not $alien) "$($mods.Count) modules, .NET from $(@($mods -match 'coreclr\.dll$')[0]), others: $(if ($alien) { $alien -join '; ' } else { 'none' })"

    # Only while the app runs: Windows unloads the user's registry with their last process.
    if ($sid) { 'INFO DirectInput keys in the new user''s registry (#110): ' + @(Get-ChildItem "Registry::HKEY_USERS\$sid\System\CurrentControlSet\Control\MediaProperties\PrivateProperties" -Recurse -ErrorAction SilentlyContinue).Count }

    [void]$p.CloseMainWindow()
    $ended = $p.WaitForExit(15000)
    Check 'it closes when asked, with exit code 0' ($ended -and $p.ExitCode -eq 0) $(if ($ended) { '0x{0:X8}' -f $p.ExitCode } else { 'still running after 15 s' })
    Check 'it leaves no process' (-not (Mine)) "$((Mine).Count) left"
  }

  $after = Snapshot $watched
  # Windows changes WMI's classes while it runs, so the app has to agree with the walk before it or the one after it.
  # This walk waits until the files are compared, because PowerShell writes some of its own.
  $again = if ($up) { Walk } else { @{} }
  $wrong = @(@($walked.Keys) + @($again.Keys) + @($listed.Keys) | Sort-Object -Unique | Where-Object { $listed[$_] -notin $walked[$_], $again[$_] } |
    ForEach-Object { "$_ is $($listed[$_] ?? 'missing'), PowerShell finds $($walked[$_] ?? 'nothing') and then $($again[$_] ?? 'nothing')" })
  Check 'every namespace is listed with every class, or fenced off' ($walked.Count -gt 20 -and [int]($listed['root\cimv2'] -replace '\D') -gt 500 -and -not $wrong) $(
    "$($listed.Count) listed, $(@($listed.Values -eq 'denied').Count) of them fenced off, $(@($listed.Values -eq 'error').Count) roadworks; PowerShell finds $($walked.Count), $(@($walked.Values -eq 'denied').Count) of them denied; root\cimv2: $($listed['root\cimv2'] ?? 'nothing')$(if ($wrong) { '; ' + (@($wrong | Select-Object -First 10) -join '; ') })")
  $changed = @($after.Keys | Where-Object { $before[$_] -ne $after[$_] } | Sort-Object)
  if ($AsNewUser) {
    # Outside the profile, only what this user owns: other programs write there too.
    $changed = @($changed | Where-Object { $f = $_; $f.StartsWith("$home_\") -or $f.StartsWith("$dir\") -or $(try { (Get-Acl -LiteralPath $f).GetOwner([Security.Principal.SecurityIdentifier]).Value -eq $sid } catch { $false }) })
  }
  $changed | Set-Content "$Out\files.txt"
  # Windows keeps the user's registry hives, encryption keys and its own data for every program there. SFAP is Windows
  # 11's: a new user gets it from running cmd.exe alone.
  $windows = '\\NTUSER\.DAT|\\ntuser\.ini$|\\AppData\\Roaming\\Microsoft\\Protect\\|\\AppData\\Local\\Microsoft\\Windows\\(UsrClass\.dat|Notifications|Caches|Explorer|WebCache|INetCache|History|SFAP)'
  $other = @($changed | Where-Object { $_ -ne "$local\app.log" -and $_ -notmatch $windows })
  Check 'it writes only its log' (-not $other -and $changed -contains "$local\app.log") $(if ($other) { $other -join '; ' } else { "$($changed.Count) changed files, the rest are Windows' own" })
  $left = @(if (Test-Path $roaming) { Get-ChildItem $roaming -Recurse -Force | ForEach-Object FullName })
  Check '%APPDATA%\CimCity holds only settings' (-not $left) $(if ($left) { $left -join '; ' } else { 'empty, no setting exists yet' })
  if (Test-Path "$local\app.log") { Copy-Item "$local\app.log" $Out }
} catch { Check 'the run finished' $false "$($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)" }
finally {
  foreach ($q in Mine) { $q.Kill(); [void]$q.WaitForExit(5000) }
  if ($sid) { Start-Sleep 2; Remove-LocalUser -SID $sid; Get-CimInstance Win32_UserProfile -Filter "SID='$sid'" | Remove-CimInstance -ErrorAction SilentlyContinue }
  if (Test-Path $dir) { icacls $dir /reset /T /Q | Out-Null; Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue }
  ConvertTo-Json @{ started = $start; machine = $env:COMPUTERNAME; exe = $Exe; newUser = [bool]$AsNewUser; checks = $checks } -Depth 5 | Set-Content "$Out\check.json"
}
exit $(if ($checks.ok -contains $false) { 1 } else { 0 })
