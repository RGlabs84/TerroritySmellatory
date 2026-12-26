# quest-smoke.ps1 -Mode on|off [-Wait SEC] : TerroritySmellatory 0.7.3's quest areas on a real headless dedicated server, WINDOWS.
# A copy of scatter-smoke.ps1's rig (same private server, registry put back) with a driver (tests\quest-win, built first) and, for -Mode on,
# QuestyMcTreasureface 0.1.0 as it was released (..\QuestieMcTreasure\HexiumDist\QuestyMcTreasureface-v0.1.0.zip, unpacked here, never built).
# The driver makes, edits and removes territories and reads what the quest mod took from its own table; it logs QUESTAREAS PASS / FAIL lines.
#   heavy.ps1 4G terr-quest-build dotnet build tests/quest-win/TerrQuestTest.csproj -c Release
#   heavy.ps1 6G terr-quest-on  <this file> -Mode on
#   heavy.ps1 6G terr-quest-off <this file> -Mode off
# NOT shown: what the quest mod does with the areas (which giver offers which set: its own tests), and anything on a player's game.
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
param([Parameter(Mandatory = $true)][ValidateSet('on', 'off')][string]$Mode, [int]$Wait = 300)
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-terroritysmellatory"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Mod\bin\TerroritySmellatory.dll"
$Pdb = "$Mod\bin\TerroritySmellatory.pdb"
$QuestZip = "$Mod\..\QuestieMcTreasure\HexiumDist\QuestyMcTreasureface-v0.1.0.zip"
$Out = "$Base\quest-$Mode-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
$World = 'TSQuest'
$Version = (Select-String "$Mod\TerroritySmellatory.csproj" -Pattern '<TSVersion>([^<]+)</TSVersion>').Matches[0].Groups[1].Value

$need = @($Dll, $Pdb, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")
if ($Mode -eq 'on') { $need += $QuestZip }
foreach ($f in $need) { if (-not (Test-Path $f)) { Write-Output "smoke: missing $f"; exit 2 } }
$newer = @(Get-ChildItem $Mod -Include *.cs, *.csproj -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|tests|unity|unity-project)\\' -and $_.LastWriteTime -gt (Get-Item $Dll).LastWriteTime })
if ($newer.Count) { Write-Output "smoke: $($newer[0].Name) is newer than the DLL - rebuild first"; exit 2 }
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'smoke: a valheim_server is already running: not starting'; exit 3 }
$Driver = "$Mod\tests\quest-win\bin\TerrQuestTest.dll"
if (-not (Test-Path $Driver)) { Write-Output "smoke: missing $Driver - build it first"; exit 2 }
if ((Get-Item $Driver).LastWriteTime -lt (Get-Item $Dll).LastWriteTime) { Write-Output 'smoke: the driver is older than the mod - rebuild it'; exit 2 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $Steam -Game $Game
if (-not $sync.Ok) { Write-Output "smoke: copying the server failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
foreach ($d in 'BepInEx\plugins\Wubarrk-TerroritySmellatory', 'BepInEx\plugins\TerrQuestTest', 'BepInEx\patchers', 'BepInEx\config\TerroritySmellatory\worlds') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll, $Pdb "$Prof\BepInEx\plugins\Wubarrk-TerroritySmellatory\"
Copy-Item $Driver "$Prof\BepInEx\plugins\TerrQuestTest\"
$questInfo = 'not installed'
if ($Mode -eq 'on') {
  Expand-Archive $QuestZip "$Out\questmod-zip" -Force
  New-Item -ItemType Directory -Force "$Prof\BepInEx\plugins\Wubarrk-QuestyMcTreasureface" | Out-Null
  Copy-Item "$Out\questmod-zip\plugins\*" "$Prof\BepInEx\plugins\Wubarrk-QuestyMcTreasureface\"
  $questInfo = "QuestyMcTreasureface 0.1.0 from the released zip, QuestMod.dll sha256 $((Get-FileHash "$Out\questmod-zip\plugins\QuestMod.dll").Hash.ToLower())"
}

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2584, 2586, 2588, 2590) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'smoke: ports 2584-2591 are all in use'; exit 3 }
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); mode $Mode; TerroritySmellatory $Version sha256 $((Get-FileHash $Dll).Hash.ToLower()); $questInfo; port $Port" | Tee-Object "$Out\run-info.txt"

$env:SteamAppId = '892970'
$env:TERRQ_MODE = $Mode
$p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
  '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
  '-nographics', '-batchmode', '-name', 'TSQuest', '-port', "$Port", '-world', $World, '-password', 'tsquest1234',
  '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
Write-Output "smoke: server pid $($p.Id), port $Port, waiting up to ${Wait}s"
$ready = $false; $t0 = Get-Date
while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
  Start-Sleep -Seconds 5
  if ((Test-Path "$Prof\BepInEx\LogOutput.log") -and (Select-String -Path "$Prof\BepInEx\LogOutput.log" -Pattern 'QUESTAREAS DONE' -Quiet -ErrorAction SilentlyContinue)) {
    $ready = $true; break
  }
}
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force; Start-Sleep -Seconds 3 }
Remove-Item Env:\SteamAppId, Env:\TERRQ_MODE -ErrorAction SilentlyContinue
cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
$regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg") | ForEach-Object { $_.InputObject })
if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
$regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))

$log = "$Prof\BepInEx\LogOutput.log"
$L = if (Test-Path $log) { Get-Content $log -Encoding utf8 } else { @() }
Write-Output '==== Quest areas lines (BepInEx log)'
$L | Where-Object { $_ -match 'Quest areas:|areas: TerroritySmellatory' }
$allErrs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' })
$errs = @($allErrs | Where-Object { $_ -match 'TerroritySmellatory|Territory|territor|Quest areas|TerrQuestTest' })
Write-Output "==== $($allErrs.Count) error / exception line(s), $($errs.Count) naming TerroritySmellatory or the driver"
$allErrs | Group-Object | ForEach-Object { "  $($_.Count)x $($_.Name)" } | Select-Object -First 30

$nMod = @($L | Where-Object { $_ -match "TerroritySmellatory $([regex]::Escape($Version)) loaded\.\s*$" }).Count
# The bridge's one line about the quest mod, exactly once.
$want = if ($Mode -eq 'on') { 'Quest areas: QuestyMcTreasureface 0\.1\.0 found' } else { 'Quest areas: QuestyMcTreasureface is not installed' }
$nBridge = @($L | Where-Object { $_ -match $want }).Count
$nOther = @($L | Where-Object { $_ -match 'Quest areas: QuestyMcTreasureface' -and $_ -notmatch $want -and $_ -notmatch 'took \d+ circle' }).Count
$nTook = @($L | Where-Object { $_ -match 'Quest areas: QuestyMcTreasureface took' }).Count
Write-Output '==== the driver'
$L | Where-Object { $_ -match 'QUESTAREAS' } | ForEach-Object { $_ -replace '^\[Info\s+:\s*\w+\]\s*', '' }
$bad = @($L | Where-Object { $_ -match 'QUESTAREAS FAIL' }).Count
$good = @($L | Where-Object { $_ -match 'QUESTAREAS PASS' }).Count
$rig = @(
  @{ ok = ($nBridge -eq 1); what = "the bridge's line '$($want -replace '\\', '')' appears once ($nBridge)" },
  @{ ok = ($nOther -eq 0); what = "no other line about the quest mod (a refusal, a missing member): $nOther" },
  @{ ok = (($Mode -eq 'on' -and $nTook -ge 1) -or ($Mode -eq 'off' -and $nTook -eq 0)); what = "lines saying the quest mod took the areas: $nTook" }
)
foreach ($r in $rig) { Write-Output ("RIG {0}  {1}" -f $(if ($r.ok) { 'PASS' } else { 'FAIL' }), $r.what); if ($r.ok) { $good++ } else { $bad++ } }
$nf = $bad + [int]($errs.Count -gt 0) + [int](-not $regRestored)
$v = if ($nf -gt 0) { 'FAIL' } elseif (-not $ready -or $nMod -ne 1 -or $good -eq 0) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT ($Mode): $v  ($bad failed of $($good + $bad) checks; $($errs.Count) error lines naming the mod; registry put back: $regRestored; finished: $ready; mod loaded: $nMod)"
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
