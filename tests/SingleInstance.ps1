# Starts the built app many times, in the ways that used to leave two of them open, and checks that one is left.
#   ./tests/SingleInstance.ps1 -App <folder with C0n50le.exe>
param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $App 'C0n50le.exe'
$data = Join-Path $App 'c0n50le_Data'
New-Item -ItemType Directory -Force $data | Out-Null
# Nothing downloaded or shown on a first start.
'{"installBrowser":false,"intro":false,"tourDone":true,"checkUpdates":false,"music":false,"sounds":false,"closeToTray":false,"showWidgets":false,"showPresets":false}' |
    Set-Content (Join-Path $data 'preferences.json')
$failed = $false

function Running { @(Get-Process C0n50le -ErrorAction SilentlyContinue) }
function Check([string]$name, [int]$expected) {
    $now = Running
    $windows = @($now | Where-Object MainWindowHandle -ne 0).Count
    $ok = $now.Count -eq $expected
    Write-Host ("{0} {1}: {2} processes, {3} with a window (expected {4})" -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $name, $now.Count, $windows, $expected)
    if (-not $ok) { $script:failed = $true }
}
function StopAll { Running | Stop-Process -Force; Start-Sleep 2 }

Start-Process $exe; Start-Sleep 15
Check 'one start' 1
Start-Process $exe; Start-Sleep 8
Check 'a second start' 1
StopAll

# Open for a while: with a tiny gen 0 the garbage collector passes at once as often as in an evening. A lock that
# nothing keeps alive is lost this way, and the next start opens a second c0n50le.
$env:DOTNET_GCgen0size = '0x10000'
Start-Process $exe; Start-Sleep 30
Remove-Item Env:DOTNET_GCgen0size
Start-Process $exe; Start-Sleep 10
Check 'a second start after many garbage collections' 1
StopAll

1..6 | ForEach-Object { Start-Process $exe }; Start-Sleep 20
Check 'six starts at once' 1
StopAll

Start-Process $exe -ArgumentList '--startup'; Start-Sleep -Milliseconds 300; Start-Process $exe; Start-Sleep 15
Check 'sign-in and shortcut together' 1

# Closed and opened again at once, while the old one is still leaving.
1..5 | ForEach-Object {
    $old = Running | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
    if ($old) { [void]$old.CloseMainWindow() }
    Start-Sleep -Milliseconds (150 * $_)
    Start-Process $exe; Start-Sleep -Milliseconds 700
    $alive = (Running).Count
    Start-Sleep 9
    Write-Host "     reopened (${_}): $alive processes just after"
    Check "closed and reopened ($_)" 1
}
$last = Running | Select-Object -First 1
if ($last) { [void]$last.CloseMainWindow() }
Start-Sleep 12
Check 'closed' 0
StopAll
Get-Content (Join-Path $data 'c0n50le.log') -ErrorAction SilentlyContinue | Select-Object -Last 40
if ($failed) { exit 1 }
