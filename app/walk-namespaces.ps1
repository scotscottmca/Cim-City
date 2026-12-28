# Every namespace that Get-CimInstance -Namespace root -ClassName __NAMESPACE finds, followed recursively, as the user who runs
# this: one line each, the path, a tab, and its number of classes, "denied" or "error". check-app.ps1 compares the app with it.
$level = @('root')
while ($level) {
  # At once, because WMI takes 5 seconds to refuse a namespace. Unique, because its first read lists some classes twice.
  $level = @($level | ForEach-Object -ThrottleLimit 16 -Parallel {
    $ns = $_
    try { $found = "$(@(Get-CimClass -Namespace $ns -ErrorAction Stop | Where-Object CimClassName -notlike '__*' | ForEach-Object CimClassName | Sort-Object -Unique).Count)" }
    catch { $found = if ("$($_.Exception.NativeErrorCode)" -eq 'AccessDenied') { 'denied' } else { 'error' } }
    [Console]::Out.WriteLine("$ns`t$found")
    if ($found -ne 'denied') { Get-CimInstance -Namespace $ns -ClassName __NAMESPACE -ErrorAction SilentlyContinue | ForEach-Object { "$ns\$($_.Name)" } }
  })
}
