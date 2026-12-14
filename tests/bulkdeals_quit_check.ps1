<#
.SYNOPSIS
  Bulk Deals (Nexus 1855) with Polyfill: loads, and the quit path throws no FileNotFoundException.

.DESCRIPTION
  Polyfill issue 217 reports a FileNotFoundException in BulkDeals.Core.unsubscribe_lifecycle_events(), which
  only runs from OnApplicationQuit. A kill never reaches that callback, so this check boots the mod "as on D:"
  through repair.ps1, waits for the save, asks the game's window to close (a normal quit) and reads the log.

  PASS/FAIL per check, exit 1 on any FAIL. The DLL is foreign code: pass it from a folder of its own and run
  this only on a test slot (repair.ps1 takes the lease of CLAUDE_CODE_SESSION_ID).

.EXAMPLE
  pwsh -File Polyfill/tests/bulkdeals_quit_check.ps1 -ModDll C:\x\BulkDeals\BulkDeals.dll -Polyfill _wt-Polyfill-foo
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ModDll,
    [string]$Polyfill = 'main',
    [string]$Slot = 'auto',
    [int]$ReadySeconds = 400,
    [int]$QuitSeconds = 90
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$fail = 0
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name $detail"; $script:fail++ }
}

$out = Join-Path ([IO.Path]::GetTempPath()) "bulkdeals-quit-$(Get-Date -Format yyyyMMddHHmmss).out"
$repairArgs = @('-NoProfile', '-File', (Join-Path $root 'Workspace\tools\polyfillrepair\repair.ps1'),
                '-ModDll', $ModDll, '-Polyfill', $Polyfill, '-Slot', $Slot, '-WaitSeconds', '600')
$repair = Start-Process pwsh -ArgumentList $repairArgs -RedirectStandardOutput $out -PassThru -WindowStyle Hidden

# repair.ps1 names the slot in its first lines; the log and the game belong to that slot.
$slotName = $null
for ($i = 0; $i -lt 60 -and -not $slotName; $i++) {
    Start-Sleep 5
    if (Test-Path $out) {
        $m = Select-String -Path $out -Pattern '^\[repair\] slot: (\S+)' | Select-Object -First 1
        if ($m) { $slotName = $m.Matches[0].Groups[1].Value }
    }
    if ($repair.HasExited) { break }
}
if (-not $slotName) { Check 'repair.ps1 took a slot' $false (Get-Content $out -Tail 3 -ErrorAction SilentlyContinue | Out-String); exit 1 }
Write-Host "slot $slotName"

$s1 = Join-Path $root 'Workspace\tools\bridge\s1.py'
# repair.ps1 prints this once the save of THIS start is up; wait-ready alone could answer for a game of an earlier run.
$up = $false
for ($i = 0; $i -lt ($ReadySeconds / 5) -and -not $up -and -not $repair.HasExited; $i++) {
    Start-Sleep 5
    $up = [bool](Select-String -Path $out -Pattern '^\[repair\] save is up' -Quiet)
}
Check 'save loaded' $up

$slotRoot = (& python (Join-Path $root 'Workspace\tools\slots\slots.py') --json table | ConvertFrom-Json).$slotName.root
$log = Join-Path $slotRoot 'MelonLoader\Latest.log'
$game = Get-CimInstance Win32_Process -Filter "Name='Schedule I.exe'" |
    Where-Object { $_.ExecutablePath -eq (Join-Path $slotRoot 'Schedule I.exe') } |
    Sort-Object CreationDate -Descending | Select-Object -First 1
Check 'game process of the slot found' ($null -ne $game)
if ($game) {
    # The mod's manager runs on the load-complete event; give it and the first frames time before the quit.
    Start-Sleep 25
    $p = Get-Process -Id $game.ProcessId
    Check 'close request sent' ($p.CloseMainWindow())
    $p.WaitForExit($QuitSeconds * 1000) | Out-Null
    Check 'game ended by itself' $p.HasExited
}
if (-not $repair.HasExited) { $repair.WaitForExit(60000) | Out-Null }

$text = Get-Content $log -Raw
Check 'BulkDeals loaded' ($text -match '\[BulkDeals\] Loaded\.')
Check 'quit callbacks ran (Polyfill share line)' ($text -match '\[Polyfill\] \[share\]')
Check 'no FileNotFoundException in the log' ($text -notmatch 'FileNotFoundException')
Check 'no BulkDeals error in the log' ($text -notmatch '\[ERROR\] \[BulkDeals\]')

if ($fail -gt 0) { Write-Host "FAIL: $fail check(s)"; exit 1 }
Write-Host 'PASS: all checks'
