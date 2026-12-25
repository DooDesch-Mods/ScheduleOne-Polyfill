# Runs Custom Brands with this worktree's Polyfill in a 0.4.8 test copy and prints the probe's PASS/FAIL lines.
# Exit 0: every check passed.
param(
    [Parameter(Mandatory)] [string]$ModZip,
    [string]$S1ApiDll,
    [string]$Slot = 'mptest4'
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot\..").Path
$root = Split-Path $repo
$game = Join-Path $root "_MPTest$($Slot -replace '\D')\Schedule I"

pwsh -NoProfile -File "$root\Workspace\tools\slots\stack.ps1" apply -Slot $Slot -Build (Split-Path $repo -Leaf) | Select-Object -Last 2
if ($LASTEXITCODE) { throw "stack.ps1 failed with $LASTEXITCODE" }

$unpacked = Join-Path $env:TEMP "cb048-$PID"
Expand-Archive -LiteralPath $ModZip -DestinationPath $unpacked -Force
Copy-Item (Get-ChildItem $unpacked -Recurse -Filter CustomBrands.dll).FullName "$game\Mods"
if ($S1ApiDll) { Copy-Item $S1ApiDll "$game\Mods\S1API.Il2Cpp.MelonLoader.dll" -Force }

dotnet build "$PSScriptRoot\probes\CustomBrands048Probe" -p:GameRoot="$game" -p:DeployVerifyDisable=true -v q -nologo | Out-Null
if ($LASTEXITCODE) { throw 'the probe did not build' }
Copy-Item "$PSScriptRoot\probes\CustomBrands048Probe\bin\Debug\net6.0\CustomBrands048Probe.dll" "$game\Mods"

$check = Join-Path $unpacked 'wait.ps1'
@"
`$log = '$game\MelonLoader\Latest.log'
`$end = (Get-Date).AddMinutes(4)
while ((Get-Date) -lt `$end -and -not (Select-String -LiteralPath `$log -SimpleMatch '[cb048] DONE', '[cb048] FAIL contract', '[cb048] FAIL load', '[cb048] FAIL product' -Quiet)) { Start-Sleep 3 }
python '$root\Workspace\tools\bridge\s1.py' --slot $Slot shot
"@ | Set-Content $check
pwsh -NoProfile -File "$root\Workspace\tools\session\session.ps1" -Slot $Slot -KeepSlot -NoApp -BootSeconds 240 -Purpose CustomBrands -Check $check

$lines = Select-String -LiteralPath "$game\MelonLoader\Latest.log" -Pattern '\[cb048\]|Hook target not found|Patches applied|is answered with|S1API \(Forked by Bars\) v|\[Custom_?.Brands\].*(ERROR|WARN)'
$lines.Line
if (($lines.Line -match '\[cb048\] FAIL') -or -not ($lines.Line -match '\[cb048\] DONE')) { exit 1 }
