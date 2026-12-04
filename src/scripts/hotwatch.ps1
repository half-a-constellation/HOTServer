# SPDX-License-Identifier: AGPL-3.0-or-later
# Hotwatch: On-Together relaunch handler in case of a crash or scheduled restart
# Windows version. hotcli starts it with the server when CrashDetection = true in awe.hotserver.cfg

$Root = $PSScriptRoot
while ($Root -and (Split-Path $Root -Leaf) -ne 'plugins') { $Root = Split-Path $Root -Parent }
if (-not $Root) { [Console]::Error.WriteLine("hotwatch has to be inside BepInEx\plugins (it's in $PSScriptRoot)"); exit 1 }
$Root = Split-Path $Root -Parent
$Stamp     = Join-Path $Root 'hotserver.launched'
$Flag      = Join-Path $Root 'hotserver.stopped'   # written by `hotcli stop`, removed when the game starts
$WatchLog  = Join-Path $Root 'hotwatch.log'
$Check     = 30    # seconds between checks
$Grace     = 180   # Gives a grace period before we start watching
$HangFails = 2     # Failed health checks in a row (~1 min). Possibly hung, so we kill

function Log($msg)        { Add-Content -Path $WatchLog -Value ("[{0:yyyy-MM-dd HH:mm:ss}] {1}" -f (Get-Date), $msg) -ErrorAction SilentlyContinue }
function Get-GameProcs    { @(Get-CimInstance Win32_Process -Filter "Name='OnTogether.exe'" -ErrorAction SilentlyContinue) }
function Get-ServerProcs  { @(Get-GameProcs | Where-Object { $_.CommandLine -match '-hotserver|-batchmode' }) }   # our headless instance
function Test-Running     { [bool](Get-ServerProcs) }
function Test-GameRunning { [bool](Get-GameProcs) }                                                   # any instance, incl. normal play
function Test-Booting     { (Test-Path $Stamp) -and ((Get-Date) - (Get-Item $Stamp).LastWriteTime).TotalSeconds -lt $Grace }
function Start-Game       { Log 'launching'; & "$PSScriptRoot\hotcli.ps1" start | Out-Null }
function Test-Healthy     { $out = @(& "$PSScriptRoot\hotcli.ps1" status 2>$null); $out.Count -gt 0 -and $out[0] -like 'running=true*' }

$seen = $false
$fails = 0
Log "hotwatch started (BepInEx: $Root)"
Start-Sleep -Seconds $Check

while ($true) {
    if (Test-Path $Flag) {                    # stopped on purpose
        Start-Sleep -Seconds $Check; continue
    }

    if (-not (Test-Running)) {
        if (Test-GameRunning) {               # someone is playing normally, leave it alone
            Start-Sleep -Seconds $Check; continue
        }
        if ($seen -and -not (Test-Booting)) { Log 'game not running'; Start-Game }
        $fails = 0; Start-Sleep -Seconds $Check; continue
    }
    $seen = $true

    if (-not (Test-Booting)) {
        if (Test-Healthy) {
            $fails = 0
        } else {
            $fails++
            if ($fails -ge $HangFails) {
                Log "unresponsive for ~$($HangFails * $Check)s, killing"
                Get-ServerProcs | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
                $fails = 0; Start-Sleep -Seconds 10
            }
        }
    }
    Start-Sleep -Seconds $Check
}
