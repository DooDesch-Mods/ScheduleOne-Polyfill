<#
.SYNOPSIS
  Does a hired dealer added by a mod keep customers, cash, deals and items over two save and load rounds?
.DESCRIPTION
  Personnel adds one dealer from a small pack this script writes. tests/probes/DealerRestoreProbe hires it, sets its
  cash, assigns customers, gives it a deal, an inventory item and an overflow item, and prints that state. The script
  saves, goes back to the menu, loads the save, compares, and does the same a second time.

  -Mode repro      released S1API, the Polyfill fix switched off: customers and cash must be lost
  -Mode polyfill   released S1API, the fix on: everything must be kept (-S1ApiDll picks another released build)
  -Mode s1api      the S1API build in -S1ApiDll: everything must be kept and the Polyfill fix must stand down
.EXAMPLE
  pwsh -File tests/s1api_dealer_restore_check.ps1 -Slot mptest6 -Mode polyfill
.EXAMPLE
  pwsh -File tests/s1api_dealer_restore_check.ps1 -Slot mptest6 -Mode s1api -S1ApiDll <S1API.dll>
.NOTES
  Changes save 5 of the slot, which is a copy of a template. The game is closed at the end; -KeepOpen leaves it.
  Exit 0 when every check passes, 1 when one fails, 2 when the setup failed.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Slot,
    [ValidateSet('repro', 'polyfill', 's1api')][string]$Mode = 'polyfill',
    [string]$S1ApiDll = '',
    [switch]$KeepOpen
)
$ErrorActionPreference = 'Stop'
if ($Slot -eq 'main') { Write-Host 'FAIL setup - main is the real installation'; exit 2 }
if ($Mode -eq 's1api' -and -not $S1ApiDll) { Write-Host 'FAIL setup - -Mode s1api needs -S1ApiDll'; exit 2 }
if ($S1ApiDll) { $S1ApiDll = (Resolve-Path -LiteralPath $S1ApiDll).Path }

$repo = (Resolve-Path "$PSScriptRoot\..").Path
$root = (Resolve-Path "$repo\..").Path
$slotsPy = Join-Path $root 'Workspace\tools\slots\slots.py'
$stack = Join-Path $root 'Workspace\tools\slots\stack.ps1'
$session = Join-Path $root 'Workspace\tools\session\session.ps1'
$s1 = Join-Path $root 'Workspace\tools\bridge\s1.py'
$call = Join-Path $PSScriptRoot 'bridge_call.py'
$probe = Join-Path $PSScriptRoot 'probes\DealerRestoreProbe'
$fixId = 's1api-dealer-restore'
$dealer = 'dealerrestore_restore_dealer'
$save = 5
$script:failed = 0

function Report([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name - $detail"; $script:failed++ }
}
function Stop-Setup([string]$why) { Write-Host "FAIL setup - $why"; exit 2 }

function LogLength { return (Get-Item -LiteralPath $script:log).Length }
function ReadLogFrom([long]$offset) {
    $fs = [IO.File]::Open($script:log, 'Open', 'Read', 'ReadWrite')
    try { $fs.Seek($offset, 'Begin') | Out-Null; return (New-Object IO.StreamReader($fs)).ReadToEnd() } finally { $fs.Dispose() }
}

function Bridge([string]$command, [string]$argsJson = '{}', [int]$timeoutMs = 12000) {
    $out = (& python -I $call --slot $Slot $command $argsJson --timeout $timeoutMs 2>&1 | Out-String).Trim()
    Write-Host "  bridge $command -> $out"
    return ($LASTEXITCODE -eq 0)
}

# Runs a probe command and returns the fields of the state line it logged, or $null.
function Probe([string[]]$words) {
    $before = LogLength
    & python -I $s1 --slot $Slot run dealerprobe @words *> $null
    if ($LASTEXITCODE -ne 0) { Write-Host "  s1.py run exited $LASTEXITCODE for 'dealerprobe $words'" }
    $lines = @((ReadLogFrom $before) -split "`r?`n" | Where-Object { $_ -match '\[dealerprobe\]' })
    foreach ($l in $lines) { Write-Host "  $($l.Trim())" }
    $dump = @($lines | Where-Object { $_ -match 'DUMP .* END' }) | Select-Object -Last 1
    if (-not $dump) { return $null }
    $state = @{}
    foreach ($m in [regex]::Matches($dump, '(\w+)=(\S+)')) { $state[$m.Groups[1].Value] = $m.Groups[2].Value }
    return $state
}

function SaveAndLoad([string]$round) {
    Report "$round save" (Bridge 'save_now') 'save_now failed'
    Start-Sleep -Seconds 5
    $from = LogLength
    Report "$round return to menu" (Bridge 'return_to_menu') 'return_to_menu failed'
    $loaded = $false
    for ($i = 0; $i -lt 15 -and -not $loaded; $i++) {
        Start-Sleep -Seconds 5
        $loaded = Bridge 'load_save' "{`"slot`": $save}" 90000
    }
    Report "$round load" $loaded 'load_save failed'
    & python -I $s1 --slot $Slot wait-ready --timeout 300 | Out-Host
    Report "$round game ready" ($LASTEXITCODE -eq 0) 'wait-ready failed'
    # Customers are assigned and cash is sent shortly after the dealer spawns.
    for ($i = 0; $i -lt 10; $i++) {
        Start-Sleep -Seconds 2
        $state = Probe @('dump', $dealer)
        if ($state -and $state.spawned -eq 'True') { break }
    }
    Start-Sleep -Seconds 3
    return @{ State = (Probe @('dump', $dealer)); Log = (ReadLogFrom $from) }
}

$lease = (& python -I $slotsPy --json acquire --mod Polyfill --slot $Slot | Out-String | ConvertFrom-Json)
if ($LASTEXITCODE -ne 0 -or -not $lease) { Stop-Setup "slots.py acquire $Slot failed" }
$gameRoot = (& python -I $slotsPy --json table | Out-String | ConvertFrom-Json).$Slot.root
$script:log = Join-Path $gameRoot 'MelonLoader\Latest.log'
Write-Host "slot $Slot -> $gameRoot, mode $Mode"

& dotnet build $probe -c Debug "-p:GameRoot=$gameRoot" -p:DeployVerifyDisable=true -v q -clp:ErrorsOnly
if ($LASTEXITCODE -ne 0) { Stop-Setup 'the probe does not build' }

$packDir = Join-Path $gameRoot 'UserData\Personnel\Packs\DealerRestore'
$probeDll = Join-Path $gameRoot 'Mods\DealerRestoreProbe.dll'
$cfg = Join-Path $gameRoot 'UserData\MelonPreferences.cfg'
$cfgBefore = if (Test-Path -LiteralPath $cfg) { [IO.File]::ReadAllText($cfg) } else { $null }

function Set-DisabledFixes([string]$value) {
    $text = if (Test-Path -LiteralPath $cfg) { [IO.File]::ReadAllText($cfg) } else { '' }
    if ($text -match '(?m)^DisabledFixes = .*$') { $text = $text -replace '(?m)^DisabledFixes = [^\r\n]*', "DisabledFixes = `"$value`"" }
    elseif ($text -match '(?m)^\[Polyfill\]') { $text = $text -replace '(?m)^\[Polyfill\]', "[Polyfill]`nDisabledFixes = `"$value`"" }
    else { $text += "`n[Polyfill]`nDisabledFixes = `"$value`"`n" }
    [IO.File]::WriteAllText($cfg, $text)
}

function Close-Game {
    $exe = Join-Path $gameRoot 'Schedule I.exe'
    $mine = @(Get-Process -Name 'Schedule I' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })
    foreach ($p in $mine) { Write-Host "  closing pid $($p.Id)"; Stop-Process -Id $p.Id -Force; $p.WaitForExit(20000) | Out-Null }
}

try {
    # Rebuilds the slot and copies the save template without starting the game, so one start per run is enough.
    $prepare = {
        param($lib, $slotName, $source)
        $ErrorActionPreference = 'Stop'
        . $lib
        $slot = (Get-StackSlotTable)[$slotName]
        $src = Resolve-StackSource $source
        $stack = Compose-Stack @($src.Mod, 'Personnel') ([ordered]@{ $src.Mod = $src.Dir }) 'Debug' -melonLoader (Join-Path $slot.root 'MelonLoader')
        Apply-Stack $slotName $slot $stack
        $null = Copy-StackTemplate ([string]$slot.steamid) $stack 'played'
    }
    Close-Game
    & pwsh -NoProfile -Command $prepare -args (Join-Path $root 'Workspace\tools\slots\stack.lib.ps1'), $Slot, (Split-Path $repo -Leaf) | Out-Host
    if ($LASTEXITCODE -ne 0) { Stop-Setup "rebuilding $Slot failed (exit $LASTEXITCODE)" }
    New-Item -ItemType Directory -Force -Path $packDir | Out-Null
    @"
{ "schemaVersion": 3, "name": "Dealer Restore", "packId": "dealerrestore", "autoRegister": true,
  "npcs": [
    { "name": "Restore Dealer", "appearance": { "height": 1.0 },
      "dealer": { "type": "player", "cut": 0.2, "signingFee": 100 },
      "relationships": { "unlocked": false },
      "spawn": { "x": -64.25, "y": 1.07, "z": 84.49, "physical": true },
      "schedule": [ { "type": "walkTo", "time": "06:00", "position": [-64.25, 1.07, 84.49] } ] } ] }
"@ | Set-Content -LiteralPath (Join-Path $packDir 'manifest.json') -Encoding utf8
    Copy-Item -LiteralPath (Join-Path $probe 'bin\Debug\net6.0\DealerRestoreProbe.dll') -Destination $probeDll -Force
    if ($S1ApiDll) { Copy-Item -LiteralPath $S1ApiDll -Destination (Join-Path $gameRoot 'Mods\S1API.Il2Cpp.MelonLoader.dll') -Force }
    Set-DisabledFixes $(if ($Mode -eq 'repro') { $fixId } else { '' })
    foreach ($n in 'S1API.Il2Cpp.MelonLoader.dll', 'Polyfill.dll', 'Personnel.dll') {
        Write-Host "  $n SHA256 $((Get-FileHash -LiteralPath (Join-Path $gameRoot "Mods\$n")).Hash.Substring(0, 16))"
    }

    & pwsh -NoProfile -File $session -Slot $Slot -KeepSlot -NoApp -Save $save -WaitMinutes 30
    if ($LASTEXITCODE -ne 0) { Stop-Setup "session.ps1 -KeepSlot failed (exit $LASTEXITCODE)" }

    $boot = ReadLogFrom 0
    Write-Host "  game $([regex]::Match($boot, 'Game Version: (\S+)').Groups[1].Value)"
    switch ($Mode) {
        'repro' { Report 'the fix is off' (-not ($boot -match "\[fix\] $fixId is armed")) 'the fix is armed' }
        'polyfill' { Report 'the fix is armed' ($boot -match "\[fix\] $fixId is armed") 'no armed line' }
        's1api' { Report 'the fix stands down' ($boot -match "\[fix\] ${fixId}: this S1API restores hired dealers itself") 'no stand-down line' }
    }

    $null = Probe @('setup', $dealer, '1234')
    Start-Sleep -Seconds 2
    $want = Probe @('dump', $dealer)
    if (-not $want) { Stop-Setup 'the probe dealer is not in the game' }
    Report 'start: dealer hired with cash, customers and items' `
        ($want.recruited -eq 'True' -and $want.cash -eq '1234' -and $want.customers -ne '-' -and $want.inventory -ne '-' -and $want.overflow -ne '-') `
        'the start state is incomplete'
    if ($script:failed) { Stop-Setup 'nothing to compare against' }
    Report 'start: dealer has a deal' ($want.contracts -ne '-') 'no deal, so the contract check proves nothing'

    foreach ($round in 'load 1:', 'load 2:') {
        $r = SaveAndLoad $round
        $got = $r.State
        if (-not $got) { Report "$round dealer is back" $false 'no state line'; break }
        foreach ($l in @($r.Log -split "`r?`n" | Where-Object { $_ -match "$fixId|Dealer_Load_Prefix|restoring the saved|Could not finish recruiting" })) { Write-Host "  log: $($l.Trim())" }
        $threw = $r.Log -match 'Dealer_Load_Prefix failed'
        if ($Mode -eq 'repro') {
            Report "$round bug reproduced: load threw" $threw 'no Dealer_Load_Prefix failure'
            Report "$round bug reproduced: customers and cash lost" ($got.customers -eq '-' -and $got.cash -eq '0') "customers $($got.customers), cash $($got.cash)"
            break
        }
        Report "$round load did not throw" (-not $threw) 'Dealer_Load_Prefix failed is in the log'
        # Choices and greetings also catch a dealer that is set up twice.
        foreach ($key in 'recruited', 'cash', 'customers', 'contracts', 'overflow', 'inventory', 'choices', 'greetings') {
            Report "$round $key kept" ($got[$key] -eq $want[$key]) "before $($want[$key]), after $($got[$key])"
        }
        if ($Mode -eq 'polyfill') {
            Report "$round the fix finished the dealer" ($r.Log -match "\[fix\] ${fixId}: '$dealer' is hired again") 'no finish line'
        }
    }
    $out = Join-Path $root ".s1mcp\dealer-restore"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    Copy-Item -LiteralPath $script:log -Destination (Join-Path $out "Latest-$Slot-$Mode.log") -Force
    Write-Host "  log copy $out\Latest-$Slot-$Mode.log"
}
finally {
    if (-not $KeepOpen) {
        Close-Game
        Remove-Item -LiteralPath $probeDll -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath (Join-Path $packDir 'manifest.json')) { Remove-Item -LiteralPath $packDir -Recurse -Force }
        if ($null -ne $cfgBefore) { [IO.File]::WriteAllText($cfg, $cfgBefore) }
        Write-Host '  probe, pack and preferences put back; the next stack start replaces S1API'
    }
}
Write-Host "SUMMARY $Mode $(if ($script:failed) { "$script:failed FAIL" } else { 'all PASS' })"
exit ([int]($script:failed -gt 0))
