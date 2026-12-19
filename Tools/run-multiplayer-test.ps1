<#
.SYNOPSIS
  Runs a real two-player match on this machine and prints both sides as one interleaved transcript.

.DESCRIPTION
  Launches the two test players built by "Panic At The Pond/Build Two Test Players", each with its
  own log file, waits for both to finish, then merges the [AUTOTEST] lines from both logs in
  timestamp order so host and client can be read against each other.

  The two players are separate builds with different productName values, which is what gives them
  separate PlayerPrefs hives -- two instances of one build would share saves and could not express
  a per-player bug.

.EXAMPLE
  ./Tools/run-multiplayer-test.ps1
  ./Tools/run-multiplayer-test.ps1 -Room MYROOM -TimeoutSeconds 120 -KeepWindows
#>
[CmdletBinding()]
param(
    # Keep this within the create-room InputField characterLimit (10) or the host silently
    # creates a truncated room the client will never find.
    [string]$Room = "AT$(Get-Random -Minimum 1000 -Maximum 9999)",
    [int]$TimeoutSeconds = 150,
    [int]$ClientDelaySeconds = 6,
    # Cosmetic sprite names to equip, one per side. Different values on each side is the point:
    # it is what makes "shows for the other player but not for me" detectable.
    [string]$HostFishHat = "",
    [string]$ClientFishHat = "",
    [string]$HostFishermanHat = "",
    [string]$ClientFishermanHat = "",
    # Keep the built player sitting in the match instead of quitting, so the Editor can join it
    # and the result can be looked at.
    # Window shape for both players. The default is 16:9; pass something else (1024x768,
    # 2560x1080) to check UI on a screen shape this machine does not have.
    [int]$ScreenWidth = 960,
    [int]$ScreenHeight = 540,
    [switch]$Hold,
    # Skip the golden fish chase: "host" or "client" eats the golden fish at once and becomes the
    # fisherman (the game's real catch, triggered by moving that fish onto the golden fish).
    # Empty keeps the old behaviour: the run ends in the golden fish round.
    [ValidateSet("", "host", "client")]
    [string]$GoldCatcher = "",
    # Game-flow switches (test players only):
    #   -Mode 0|1|2            Quick Survivalist / Quick Cast / Deep Sea Fishing (host sets + broadcasts)
    #   -Settings "a=b,c=d"    Debug Mode score settings by field name, e.g. "hungerDepletionRate=25"
    #   -HostSpecies/-ClientSpecies 0|1   bass / trout
    #   -EndRound "Fishes Win!"           host ends the round once the match is running
    #   -Tie                   both sides make the top score shared when the score screen shows
    #   -Watch N               log + screenshot every screen change for N seconds after the start
    [int]$Mode = -1,
    [string]$Settings = "",
    [int]$HostSpecies = -1,
    [int]$ClientSpecies = -1,
    [string]$EndRound = "",
    [switch]$Tie,
    [int]$Watch = 0,
    # -Players N: the host waits for N players (add the Editor as a third with StartInEditor + EditorArgs)
    # -Scores "AutoHost=10,AutoClient=10": every side sets these scores once the match is running
    # -TieCatch NICK: in a tiebreaker round, that player eats the golden fish
    [int]$Players = 2,
    [string]$Scores = "",
    [string]$TieCatch = "",
    [switch]$PlayAgain,
    # Extra raw switches per side, e.g. -HostExtra "-testhook snag" -ClientExtra "-testrejoin 10"
    [string]$HostExtra = "",
    [string]$ClientExtra = "",
    [switch]$KeepWindows,
    [switch]$RawLogs
)

$ErrorActionPreference = "Stop"
$root      = Split-Path -Parent $PSScriptRoot
$hostExe   = Join-Path $root "TestBuilds\Host\PanicAtThePond.exe"
$clientExe = Join-Path $root "TestBuilds\Client\PanicAtThePond.exe"
$logDir    = Join-Path $root "TestBuilds\Logs"

foreach ($exe in @($hostExe, $clientExe)) {
    if (-not (Test-Path $exe)) {
        throw "Missing $exe. Run 'Panic At The Pond/Build Two Test Players' in the Unity Editor first."
    }
}

New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$stamp     = Get-Date -Format "yyyyMMdd-HHmmss"
$hostLog   = Join-Path $logDir "host-$stamp.log"
$clientLog = Join-Path $logDir "client-$stamp.log"

# Start-Process joins ArgumentList with spaces and does no quoting of its own, so any value
# containing a space (cosmetic names like "Fish Cap Hat") would arrive as several arguments.
function Quote-Arg([string]$v) { if ($v -match '\s') { return '"' + $v + '"' } else { return $v } }

# Leave any previous run's players dead, or they will still be sitting in the room.
Get-Process -Name "PanicAtThePond" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

# Players start in the project root: Steam reads steam_appid.txt (App ID 4146130) from the working
# directory, and without it SteamManager's RestartAppIfNecessary quits the player (and starts the
# Steam client) to relaunch it through Steam. Screenshots also land in <root>/TestBuilds/Logs/shots.
# Small windowed players so both fit on one desktop and neither grabs exclusive fullscreen.
$common = @("-screen-fullscreen", "0", "-screen-width", "$ScreenWidth", "-screen-height", "$ScreenHeight")

Write-Host "room:   $Room"
Write-Host "screen: ${ScreenWidth}x${ScreenHeight}"
Write-Host "host:   $hostLog"
Write-Host "client: $clientLog"
Write-Host ""

$hostArgs = $common + @("-logFile", $hostLog, "-autotest", "host",
                        "-testroom", $Room, "-testnick", "AutoHost",
                        "-testtimeout", "$([Math]::Max(30, $TimeoutSeconds - 30))")
if ($Hold)             { $hostArgs += @("-testhold") }
if ($GoldCatcher)      { $hostArgs += @("-testcatchgold", $GoldCatcher) }
if ($Mode -ge 0)       { $hostArgs += @("-testmode", "$Mode") }
if ($Settings)         { $hostArgs += @("-testsettings", $Settings) }
if ($HostSpecies -ge 0){ $hostArgs += @("-testspecies", "$HostSpecies") }
if ($EndRound)         { $hostArgs += @("-testendround", $EndRound) }
if ($Tie)              { $hostArgs += @("-testtie") }
if ($Watch -gt 0)      { $hostArgs += @("-testwatch", "$Watch") }
if ($Players -gt 2)    { $hostArgs += @("-testplayers", "$Players") }
if ($Scores)           { $hostArgs += @("-testscores", $Scores) }
if ($TieCatch)         { $hostArgs += @("-testtiecatch", $TieCatch) }
if ($PlayAgain)        { $hostArgs += @("-testplayagain") }
if ($HostFishHat)      { $hostArgs += @("-testfishhat", $HostFishHat) }
if ($HostFishermanHat) { $hostArgs += @("-testfishermanhat", $HostFishermanHat) }
if ($HostExtra)        { $hostArgs += ($HostExtra -split '\s+' | Where-Object { $_ }) }
$hostArgs = $hostArgs | ForEach-Object { Quote-Arg $_ }
$hostProc = Start-Process -FilePath $hostExe -ArgumentList $hostArgs -WorkingDirectory $root -PassThru

# The host needs to exist before the client can see its room in the lobby list.
Write-Host "host started (pid $($hostProc.Id)); waiting ${ClientDelaySeconds}s before the client..."
Start-Sleep -Seconds $ClientDelaySeconds

$clientArgs = $common + @("-logFile", $clientLog, "-autotest", "client",
                          "-testroom", $Room, "-testnick", "AutoClient",
                          "-testtimeout", "$([Math]::Max(30, $TimeoutSeconds - 30))")
if ($Hold)               { $clientArgs += @("-testhold") }
if ($GoldCatcher)        { $clientArgs += @("-testcatchgold", $GoldCatcher) }
if ($ClientSpecies -ge 0){ $clientArgs += @("-testspecies", "$ClientSpecies") }
if ($Tie)                { $clientArgs += @("-testtie") }
if ($Watch -gt 0)        { $clientArgs += @("-testwatch", "$Watch") }
if ($Scores)             { $clientArgs += @("-testscores", $Scores) }
if ($TieCatch)           { $clientArgs += @("-testtiecatch", $TieCatch) }
if ($ClientFishHat)      { $clientArgs += @("-testfishhat", $ClientFishHat) }
if ($ClientFishermanHat) { $clientArgs += @("-testfishermanhat", $ClientFishermanHat) }
if ($ClientExtra)        { $clientArgs += ($ClientExtra -split '\s+' | Where-Object { $_ }) }
$clientArgs = $clientArgs | ForEach-Object { Quote-Arg $_ }
$clientProc = Start-Process -FilePath $clientExe -ArgumentList $clientArgs -WorkingDirectory $root -PassThru
Write-Host "client started (pid $($clientProc.Id))"

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    $hostDone   = $hostProc.HasExited
    $clientDone = $clientProc.HasExited
    if ($hostDone -and $clientDone) { break }
    Start-Sleep -Seconds 2
}

foreach ($p in @($hostProc, $clientProc)) {
    if (-not $p.HasExited) {
        Write-Host "pid $($p.Id) still running at timeout; stopping it." -ForegroundColor Yellow
        if (-not $KeepWindows) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    }
}
Start-Sleep -Milliseconds 500

function Read-AutoTestLines([string]$path, [string]$side) {
    if (-not (Test-Path $path)) { return @() }
    Get-Content -LiteralPath $path | Where-Object { $_ -match '\[AUTOTEST\]' } | ForEach-Object {
        $t = 0.0
        if ($_ -match 't=([0-9.]+)') { $t = [double]$Matches[1] }
        [pscustomobject]@{ Side = $side; Time = $t; Line = $_.Trim() }
    }
}

$merged = @()
$merged += Read-AutoTestLines $hostLog   "HOST  "
$merged += Read-AutoTestLines $clientLog "CLIENT"
$merged = $merged | Sort-Object Time

Write-Host ""
Write-Host "================ merged transcript ================" -ForegroundColor Cyan
foreach ($row in $merged) {
    $text = $row.Line -replace '^.*\[AUTOTEST\]\s*', ''
    $colour = "Gray"
    if ($text -match '\bFAIL\b|RESULT-FAIL') { $colour = "Red" }
    elseif ($text -match '\bOK\b|RESULT-PASS') { $colour = "Green" }
    elseif ($text -match '\bCOSMETIC\b') { $colour = "Magenta" }
    elseif ($text -match '\bSTEP\b') { $colour = "White" }
    Write-Host ("{0} | {1}" -f $row.Side, $text) -ForegroundColor $colour
}

Write-Host ""
Write-Host "================ summary ================" -ForegroundColor Cyan
$pass = ($merged | Where-Object { $_.Line -match 'RESULT-PASS' }).Count
$fail = ($merged | Where-Object { $_.Line -match 'RESULT-FAIL' }).Count
$fails = $merged | Where-Object { $_.Line -match '\bFAIL\b' }
if ($merged.Count -eq 0) {
    Write-Host "No [AUTOTEST] lines found. The harness did not run - check the raw logs:" -ForegroundColor Red
    Write-Host "  $hostLog"
    Write-Host "  $clientLog"
} else {
    Write-Host "sides reporting PASS: $pass    sides reporting FAIL: $fail"
    foreach ($f in $fails) { Write-Host ("  {0} {1}" -f $f.Side, ($f.Line -replace '^.*\[AUTOTEST\]\s*','')) -ForegroundColor Red }
}

if ($RawLogs) {
    foreach ($pair in @(@($hostLog, "HOST"), @($clientLog, "CLIENT"))) {
        Write-Host ""
        Write-Host "---------------- raw $($pair[1]) errors ----------------" -ForegroundColor DarkYellow
        if (Test-Path $pair[0]) {
            Get-Content -LiteralPath $pair[0] |
                Where-Object { $_ -match 'Exception|NullReference|error CS|Error:' } |
                Select-Object -First 40
        }
    }
}

Write-Host ""
Write-Host "raw logs:"
Write-Host "  $hostLog"
Write-Host "  $clientLog"

if ($fail -gt 0 -or $pass -lt 2) { exit 1 } else { exit 0 }
