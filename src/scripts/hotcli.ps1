# SPDX-License-Identifier: AGPL-3.0-or-later
# hotcli <command...>   e.g. hotcli status | hotcli set name My Room | hotcli players | hotcli start
# Windows version
$AppId = 3707400
$LaunchArgs = '-hotserver'   # passed to the game only when we start it, so normal play from Steam stays normal
try { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false } catch { }

$Tags = @('focus', 'mature', 'chill', 'break', 'modded')
$DayKeys = @('mon', 'tue', 'wed', 'thu', 'fri', 'sat', 'sun')
$FpsSteps = @('10', '15', '20', '25', '30', '35', '40', '45', '50', '55', '60')
$WaitSteps = @('30', '60', '120', '240')
$LeadSteps = @('30', '15', '5', '1')
$DefaultLeads = '15,5,1'
$Keys = [ordered]@{
    name                  = @('Server', 'Name', 'My HOTServer')
    maxplayers            = @('Server', 'MaxPlayers', '16')
    public                = @('Server', 'Public', 'true')
    voicechat             = @('Server', 'VoiceChat', 'false')
    requesttojoin         = @('Server', 'RequestToJoin', 'false')
    tags                  = @('Server', 'Tags', 'focus')
    welcomemessageenabled = @('Server', 'WelcomeMessageEnabled', 'true')
    welcomemessage        = @('Server', 'WelcomeMessage', 'Welcome, {name}! Be kind and keep chat cozy.')
    port                  = @('General', 'Port', '27555')
    targetfps             = @('General', 'TargetFps', '30')
    showlaunchnotice      = @('General', 'ShowLaunchNotice', 'true')
    crashdetection        = @('General', 'CrashDetection', 'true')
    restartenabled        = @('Schedule', 'RestartEnabled', 'false')
    restarttimes          = @('Schedule', 'RestartTimes', '04:00')
    restartdays           = @('Schedule', 'RestartDays', 'daily')
    smartrestart          = @('Schedule', 'SmartRestart', 'true')
    smartrestartmaxwait   = @('Schedule', 'SmartRestartMaxWait', '120')
    restartwarnings       = @('Schedule', 'RestartWarnings', 'true')
    restartwarnleads      = @('Schedule', 'RestartWarnLeads', '15,5,1')
    restartwarnmessage    = @('Schedule', 'RestartWarnMessage', 'Restart due in {time}.')
    headless              = @('Graphics', 'Headless', 'false')
    portraits             = @('Graphics', 'Portraits', 'true')
    showwindow            = @('Graphics', 'ShowWindow', 'false')
}
$BoolKeys = @('public', 'voicechat', 'requesttojoin', 'welcomemessageenabled', 'showlaunchnotice', 'crashdetection', 'restartenabled', 'smartrestart', 'restartwarnings', 'headless', 'portraits', 'showwindow')
$QuotedKeys = @('name', 'welcomemessage', 'restartwarnmessage')
$ServerCommands = @('restart', 'players', 'roster', 'tag', 'chat', 'say', 'tell', 'kick', 'ban', 'unban', 'mute', 'unmute', 'bans', 'mutes', 'requests', 'accept', 'deny', 'reports', 'dismiss', 'portrait')

$Help = @"
hotcli commands:
  start                                  Start the server
  stop                                   Stop the server
  restart                                Restart the server
  where                                  Print the BepInEx folder in use
  status                                 Running state, tick rate, uptime, next restart, players
  players | roster                       Everyone on the server (roster: with ID card details)
  config                                 Current settings
  set <key> <value>                      Change a setting (keys below)
  tag add|remove <tag>                   Tags: focus, mature, chill, break, modded
  chat [after-id]                        Chat log
  say <text>                             Post in chat as the server
  tell <steamid> <text>                  Message one player as the server (only they see it)
  kick|ban|unban|mute|unmute <steamid>   Moderate a player
  bans | mutes                           Banned / muted players
  requests                               Pending join requests
  accept|deny <steamid>                  Answer a join request
  reports | dismiss <id>                 Player reports
  portrait <steamid> [retake]            Path of a player's portrait (retake: take a new one)

set keys:
  name <text>                            Server name
  maxplayers <1-128>                     Player limit
  public|voicechat|requesttojoin true|false   Visibility / voice chat / request to join
  welcomemessageenabled true|false       Welcome players who join
  welcomemessage <text>                  Welcome text ({name} = player name)
  restartenabled true|false              Scheduled restarts (needs crashdetection)
  restarttimes <HH:MM[,HH:MM]>           Restart times (24h)
  restartdays <daily|mon,thu,...>        Days to restart on
  smartrestart true|false                Wait for the server to empty before a scheduled restart
  smartrestartmaxwait <30|60|120|240>    Longest wait for an empty server, in minutes
  restartwarnings true|false             Warn players in chat before a scheduled restart
  restartwarnleads <30,15,5,1|off>       Minutes before the restart to warn (off turns warnings off)
  restartwarnmessage <text>              Warning text ({time} = time left)
  crashdetection true|false              Relaunch the server after a crash or scheduled restart (hotwatch)
  headless true|false                    Run without graphics (turns off portraits)
  portraits true|false                   Player portraits (needs graphics)
  showwindow true|false                  Show the game window
  targetfps <10-60, steps of 5>          Server tick rate
  port <1-65535>                         Control port
  showlaunchnotice true|false            Notice when the game is opened normally
"@

function Fail($msg) { [Console]::Error.WriteLine($msg); exit 1 }

$argv = @($args)
if ($argv.Count -eq 0 -or @('help', '-h', '--help') -contains $argv[0]) { Write-Output $Help; exit 0 }

$Root = $PSScriptRoot
while ($Root -and (Split-Path $Root -Leaf) -ne 'plugins') { $Root = Split-Path $Root -Parent }
if (-not $Root) { Fail "ERR hotcli has to be inside BepInEx\plugins (it's in $PSScriptRoot)" }
$Root = Split-Path $Root -Parent
if ($argv[0] -eq 'where') { Write-Output $Root; exit 0 }
$Cfg      = Join-Path $Root 'config\awe.hotserver.cfg'
$Stamp    = Join-Path $Root 'hotserver.launched'
$Flag     = Join-Path $Root 'hotserver.stopped'   # tells hotwatch that we stopped on purpose so it doesnt try to restart thinking it was a crash
$PortFile = Join-Path $Root 'hotserver.port'
# Mod manager profile (r2modman, Gale, Thunderstore app): BepInEx isn't in the game folder, so point the game at the profile
$IsProfile = -not (Test-Path (Join-Path (Split-Path $Root -Parent) 'OnTogether.exe'))

function Get-GameProcs     { @(Get-CimInstance Win32_Process -Filter "Name='OnTogether.exe'" -ErrorAction SilentlyContinue) }
function Get-ServerProcs   { @(Get-GameProcs | Where-Object { $_.CommandLine -match '-hotserver|-batchmode' }) }   # our headless instance
function Get-WatchProcs    { @(Get-CimInstance Win32_Process -Filter "Name='powershell.exe' OR Name='pwsh.exe'" -ErrorAction SilentlyContinue |
                               Where-Object { $_.CommandLine -like '*hotwatch.ps1*' }) }
function Test-Running      { [bool](Get-ServerProcs) }
function Test-GameRunning  { [bool](Get-GameProcs) }                                                    # any instance, incl. normal play
function Test-WatchRunning { [bool](Get-WatchProcs) }
function Test-Starting     { (Test-Path $Stamp) -and ((Get-Date) - (Get-Item $Stamp).LastWriteTime).TotalSeconds -lt 60 }
function Stop-Server($wait) {
    for ($i = 0; $i -lt $wait -and (Test-Running); $i++) { Start-Sleep -Seconds 1 }
    if (-not (Test-Running)) { return }
    Get-ServerProcs | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Seconds 3
    Write-Output 'Force-stopped HOTServer as it did not stop in time'
}
function Start-Game {
    New-Item -ItemType File -Force -Path $Stamp | Out-Null
    $gameArgs = @($LaunchArgs)
    if ((Get-KeyValue 'headless') -eq 'true') { $gameArgs += '-batchmode', '-nographics' }
    else { $gameArgs += '-screen-fullscreen', '0' }
    if ($IsProfile) { $gameArgs += '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$(Join-Path $Root 'core\BepInEx.Preloader.dll')`"" }
    $steamExe = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamExe
    if ($steamExe -and (Test-Path $steamExe)) { Start-Process $steamExe -ArgumentList (@('-applaunch', $AppId) + $gameArgs) }
    else { Start-Process "steam://run/$AppId//$($gameArgs -join ' ')/" }
}
function Start-Watch {
    if ((Get-KeyValue 'crashdetection') -ne 'true' -or (Test-WatchRunning)) { return }
    Start-Process powershell -WindowStyle Hidden -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSScriptRoot\hotwatch.ps1`""
}
function Stop-Watch { Get-WatchProcs | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue } }
function Sync-Watch {
    if ((Get-KeyValue 'crashdetection') -eq 'true') { if (Test-Running) { Start-Watch } }
    else { Stop-Watch }
}

# Send one command to the running server and print its reply
function Send-Line($client, $line) {
    $stream = $client.GetStream()
    $stream.ReadTimeout = 10000
    $writer = New-Object IO.StreamWriter($stream); $writer.NewLine = "`n"; $writer.AutoFlush = $true
    $reader = New-Object IO.StreamReader($stream)
    $writer.WriteLine($line)
    try {
        while ($null -ne ($reply = $reader.ReadLine())) {
            if ($reply -eq '.') { break }
            Write-Output $reply
        }
    } catch { }
    $client.Close()
}

# Offline-able commands
function Test-Truthy($v) { if (@('1', 'true', 'yes', 'on', 't') -contains $v.ToLower()) { 'true' } else { 'false' } }
function Assert-Cfg      { if (-not (Test-Path $Cfg)) { try { New-Item -ItemType File -Force -Path $Cfg -ErrorAction Stop | Out-Null } catch { Fail "ERR Couldn't create $Cfg" } } }
function Get-CfgValue($key) {
    if (-not (Test-Path $Cfg)) { return '' }
    foreach ($l in [IO.File]::ReadAllLines($Cfg)) { if ($l.StartsWith("$key = ")) { return $l.Substring($key.Length + 3) } }
    return ''
}
function Test-CfgHas($key) { (Test-Path $Cfg) -and [bool]([IO.File]::ReadAllLines($Cfg) | Where-Object { $_.StartsWith("$key = ") }) }
function Set-CfgValue($key, $value, $section = 'General') {
    $lines = New-Object 'Collections.Generic.List[string]'
    $lines.AddRange([IO.File]::ReadAllLines($Cfg))
    $found = $false
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].StartsWith("$key = ")) { $lines[$i] = "$key = $value"; $found = $true } }
    if (-not $found) {
        $at = $lines.IndexOf("[$section]")
        if ($at -ge 0) { $lines.Insert($at + 1, "$key = $value") }
        else { $lines.Add(''); $lines.Add("[$section]"); $lines.Add("$key = $value") }
    }
    [IO.File]::WriteAllLines($Cfg, $lines, (New-Object Text.UTF8Encoding $false))
}
function Get-KeyValue($key) {
    $entry = $Keys[$key]
    $value = if (Test-CfgHas $entry[1]) { Get-CfgValue $entry[1] } else { $entry[2] }
    if ($BoolKeys -contains $key) { $value = $value.ToLower() }
    $value
}
function Set-Key($key, $value) { $entry = $Keys[$key]; Set-CfgValue $entry[1] $value $entry[0] }
function Format-Times($text) {
    $times = @()
    foreach ($part in ($text -split '[,\s]+' | Where-Object { $_ })) {
        if ($part -notmatch '^([01]?\d|2[0-3]):([0-5]\d)$') { return $null }
        $times += '{0:D2}:{1}' -f [int]$Matches[1], $Matches[2]
    }
    if ($times.Count -eq 0) { return $null }
    ($times | Sort-Object -Unique) -join ','
}
function Format-Days($text) {
    $value = $text.ToLower().Trim()
    if (@('daily', 'everyday', '*') -contains $value) { return 'daily' }
    $picked = @()
    foreach ($part in ($value -split '[,\s]+' | Where-Object { $_ })) {
        if ($part.Length -lt 3 -or $DayKeys -notcontains $part.Substring(0, 3)) { return $null }
        $picked += $part.Substring(0, 3)
    }
    $days = @($DayKeys | Where-Object { $picked -contains $_ })
    if ($days.Count -eq 0) { return $null }
    if ($days.Count -eq 7) { return 'daily' }
    $days -join ','
}
function Format-Leads($text) {
    $picked = @($text -split '[,\s]+' | Where-Object { $_ })
    foreach ($part in $picked) { if ($LeadSteps -notcontains $part) { return $null } }
    $leads = @($LeadSteps | Where-Object { $picked -contains $_ })
    if ($leads.Count -eq 0) { return $null }
    $leads -join ','
}
function Show-Config {
    $out = @()
    foreach ($key in $Keys.Keys) {
        $value = Get-KeyValue $key
        if ($key -eq 'tags' -and -not $value) { $value = '(none)' }
        if ($QuotedKeys -contains $key) { $out += "$key=`"$($value -replace '"', "'")`"" } else { $out += "$key=$($value -replace ' ', '')" }
    }
    Write-Output ($out -join ' ')
}
function Set-Config($key, $value) {
    if (-not $Keys.Contains($key)) { Fail 'ERR unknown key' }
    if ($key -eq 'tags') { Fail 'ERR use: hotcli tag add|remove <tag>' }
    if ($BoolKeys -contains $key) { $value = Test-Truthy $value }
    switch ($key) {
        'maxplayers' {
            if ($value -notmatch '^\d{1,3}$' -or [int]$value -lt 1 -or [int]$value -gt 128) { Fail 'ERR maxplayers must be 1-128' }
            $value = [string][int]$value
        }
        'port' {
            if ($value -notmatch '^\d{1,5}$' -or [int]$value -lt 1 -or [int]$value -gt 65535) { Fail 'ERR port must be 1-65535' }
            $value = [string][int]$value
        }
        'targetfps'           { if ($FpsSteps -notcontains $value) { Fail 'ERR targetfps must be 10-60 in steps of 5' } }
        'smartrestartmaxwait' { if ($WaitSteps -notcontains $value) { Fail 'ERR smartrestartmaxwait must be 30, 60, 120 or 240' } }
        'restarttimes' {
            $value = Format-Times $value
            if (-not $value) { Fail 'ERR restarttimes must be HH:MM (24h), comma separated' }
        }
        'restartdays' {
            $value = Format-Days $value
            if (-not $value) { Fail 'ERR restartdays must be daily, or days like mon,thu' }
        }
        'restartwarnleads' {
            if (@('off', 'none') -contains $value.ToLower()) { Set-Key 'restartwarnings' 'false'; $value = $DefaultLeads }
            else {
                $value = Format-Leads $value
                if (-not $value) { Fail 'ERR restartwarnleads must be minutes from 30,15,5,1, comma separated, or off' }
            }
        }
        'crashdetection' { if ($value -eq 'false') { Set-Key 'restartenabled' 'false' } }
        'restartenabled' { if ($value -eq 'true') { Set-Key 'crashdetection' 'true' } }
        'headless'       { if ($value -eq 'true') { Set-Key 'portraits' 'false' } }
        'portraits'      { if ($value -eq 'true') { Set-Key 'headless' 'false' } }
    }
    Set-Key $key $value
    Write-Output 'OK'
}
function Get-ControlPort {
    if ((Test-Running) -and (Test-Path $PortFile)) { return [int](Get-Content $PortFile -Raw).Trim() }
    $port = Get-CfgValue 'Port'
    if ($port) { [int]$port } else { 27555 }
}

$cmd = $argv[0].ToLower()

$client = New-Object Net.Sockets.TcpClient
try { $client.Connect('127.0.0.1', (Get-ControlPort)); $online = $true } catch { $online = $false }

if ($online) {
    switch ($cmd) {
        'restart' {
            New-Item -ItemType File -Force -Path $Stamp | Out-Null
            Send-Line $client 'restart' | Out-Null
            Stop-Server 60
            Start-Game
            Start-Watch
            Write-Output 'Restarting HOTServer'
        }
        'stop' {
            New-Item -ItemType File -Force -Path $Flag | Out-Null
            Send-Line $client 'stop' | Out-Null
            Write-Output 'Stopping HOTServer'
            Stop-Server 30
            Remove-Item -Force -ErrorAction SilentlyContinue $Stamp
        }
        'set' {
            $reply = @(Send-Line $client ($argv -join ' '))
            Write-Output $reply
            if ($reply.Count -gt 0 -and $reply[0] -like 'OK*') { Sync-Watch }
        }
        'status' {
            Send-Line $client 'status'
            Write-Output $(if (Test-WatchRunning) { 'hotwatch=running' } else { 'hotwatch=off' })
        }
        default { Send-Line $client ($argv -join ' ') }
    }
    exit 0
}

if ($cmd -eq 'status') {
    Write-Output 'running=false'
    Write-Output $(if (Test-WatchRunning) { 'hotwatch=running' } else { 'hotwatch=off' })
    exit 0
}

if (Test-Running) {
    if ($cmd -eq 'stop') {
        New-Item -ItemType File -Force -Path $Flag | Out-Null
        Get-ServerProcs | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
        Start-Sleep -Seconds 3
        Remove-Item -Force -ErrorAction SilentlyContinue $Stamp
        Write-Output 'HOTServer not responsive, so it was force-stopped'
        exit 0
    }
    Fail 'ERR HOTServer is starting up.'
}

switch ($cmd) {
    'start' {
        if (Test-GameRunning) { Fail 'ERR On-Together is open already. Close it first.' }
        if (Test-Starting) { Fail 'ERR HOTServer is starting up.' }
        Start-Game
        Start-Watch
        Write-Output 'Starting HOTServer'
    }

    'stop' {
        New-Item -ItemType File -Force -Path $Flag | Out-Null
        Write-Output 'HOTServer not running'
    }

    'config' {
        Assert-Cfg
        Show-Config
    }

    'set' {
        Assert-Cfg
        if ($argv.Count -lt 3) { Fail 'ERR usage: hotcli set <key> <value>   (see: hotcli help)' }
        Set-Config $argv[1].ToLower() ($argv[2..($argv.Count - 1)] -join ' ')
        Sync-Watch
    }

    'tag' {
        Assert-Cfg
        $op  = if ($argv.Count -gt 1) { $argv[1].ToLower() } else { '' }
        $tag = if ($argv.Count -gt 2) { $argv[2].ToLower() } else { '' }
        if (@('add', 'remove') -notcontains $op -or -not $tag) { Fail "ERR usage: hotcli tag <add|remove> <tag>   (tags: $($Tags -join ','))" }
        if ($Tags -notcontains $tag) { Fail "ERR unknown tag (tags: $($Tags -join ','))" }
        $current = @((Get-KeyValue 'tags').ToLower() -split '[,\s]+' | Where-Object { $_ -and $_ -ne $tag })
        if ($op -eq 'add') { $current += $tag }
        Set-Key 'tags' (@($Tags | Where-Object { $current -contains $_ }) -join ',')
        Write-Output 'OK'
    }

    default {
        if ($ServerCommands -contains $cmd) { Fail 'ERR Start HOTServer first.' }
        Fail 'ERR unknown command (try: hotcli help)'
    }
}
