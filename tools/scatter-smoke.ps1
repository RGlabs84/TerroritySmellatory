# scatter-smoke.ps1 [-Wait SEC] : TerroritySmellatory 0.7.2's hidden outposts and no-cost standards on a real headless dedicated server, WINDOWS.
# A copy of server-smoke.ps1's rig (same private server, registry put back) with the war-camp kit (..\GuildyMcWarface\HexiumDist\plugins) and a
# driver (tests\scatter-win, built first) in the plugins folder. The driver does the checks and logs SCATTER PASS / FAIL lines; this reads them.
#   heavy.ps1 4G terr-scatter-build dotnet build tests/scatter-win/TerrScatterTest.csproj -c Release
#   heavy.ps1 6G terr-scatter <this file>
# NOT shown: anything a player's game does (how a camp looks, the notices, the no-cost key written by the admin's own game).
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
param([int]$Wait = 560)
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-terroritysmellatory"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Mod\bin\TerroritySmellatory.dll"
$Pdb = "$Mod\bin\TerroritySmellatory.pdb"
$Out = "$Base\scatter-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
$World = 'TSScatter'
$Version = (Select-String "$Mod\TerroritySmellatory.csproj" -Pattern '<TSVersion>([^<]+)</TSVersion>').Matches[0].Groups[1].Value

foreach ($f in @($Dll, $Pdb, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "smoke: missing $f"; exit 2 } }
$newer = @(Get-ChildItem $Mod -Include *.cs, *.csproj -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|tests|unity|unity-project)\\' -and $_.LastWriteTime -gt (Get-Item $Dll).LastWriteTime })
if ($newer.Count) { Write-Output "smoke: $($newer[0].Name) is newer than the DLL - rebuild first"; exit 2 }
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'smoke: a valheim_server is already running: not starting'; exit 3 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $Steam -Game $Game
if (-not $sync.Ok) { Write-Output "smoke: copying the server failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
$worlds = "$Prof\BepInEx\config\TerroritySmellatory\worlds"
foreach ($d in 'BepInEx\plugins\Wubarrk-TerroritySmellatory', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
New-Item -ItemType Directory -Force $worlds | Out-Null
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll, $Pdb "$Prof\BepInEx\plugins\Wubarrk-TerroritySmellatory\"
$Kit = (Resolve-Path "$Mod\..\GuildyMcWarface\HexiumDist\plugins").Path
$Driver = "$Mod\tests\scatter-win\bin\TerrScatterTest.dll"
if (-not (Test-Path $Driver)) { Write-Output "scatter: missing $Driver - build it first"; exit 2 }
if ((Get-Item $Driver).LastWriteTime -lt (Get-Item $Dll).LastWriteTime) { Write-Output 'scatter: the driver is older than the mod - rebuild it'; exit 2 }
# A 0.7.1 server's settings file with its own single founding limit: 0.7.2 must carry it over to both new ones.
[IO.File]::WriteAllText("$Prof\BepInEx\config\wubarrk.terroritysmellatory.cfg", "[1 - Server]`r`n`r`nMaxFoundedPerSide = 4`r`n", (New-Object System.Text.UTF8Encoding($false)))
New-Item -ItemType Directory -Force "$Prof\BepInEx\plugins\Wubarrk-GuildyMcWarface", "$Prof\BepInEx\plugins\TerrScatterTest" | Out-Null
Copy-Item "$Kit\*" "$Prof\BepInEx\plugins\Wubarrk-GuildyMcWarface\"
Copy-Item $Driver "$Prof\BepInEx\plugins\TerrScatterTest\"

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2584, 2586, 2588, 2590) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'smoke: ports 2584-2591 are all in use'; exit 3 }
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); TerroritySmellatory $Version sha256 $((Get-FileHash $Dll).Hash.ToLower()); port $Port" | Tee-Object "$Out\run-info.txt"

$env:SteamAppId = '892970'
$p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
  '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
  '-nographics', '-batchmode', '-name', 'TSSmoke', '-port', "$Port", '-world', $World, '-password', 'tssmoke1234',
  '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
Write-Output "smoke: server pid $($p.Id), port $Port, waiting up to ${Wait}s"
$ready = $false; $t0 = Get-Date
while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
  Start-Sleep -Seconds 5
  if ((Test-Path "$Prof\BepInEx\LogOutput.log") -and (Select-String -Path "$Prof\BepInEx\LogOutput.log" -Pattern 'SCATTER DONE' -Quiet -ErrorAction SilentlyContinue)) {
    $ready = $true; break
  }
}
$exitedEarly = $p.HasExited
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force; Start-Sleep -Seconds 3 }
Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
$regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg") | ForEach-Object { $_.InputObject })
$regKeys = @($regDiff | Where-Object { $_ -match '^"' } | ForEach-Object { ($_ -split '=')[0].Trim('"') } | Sort-Object -Unique)
$regForeign = @($regKeys | Where-Object { $_ -notmatch '^(unity\.player_session|unity_connect\.)' })
if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
$regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))

$log = "$Prof\BepInEx\LogOutput.log"
$L = if (Test-Path $log) { Get-Content $log -Encoding utf8 } else { @() }
Write-Output '==== TerroritySmellatory lines (BepInEx log)'
$L | Where-Object { $_ -match 'TerroritySmellatory' } | Select-Object -First 40
$allErrs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' })
$errs = @($allErrs | Where-Object { $_ -match 'TerroritySmellatory|Territory|territor' })
Write-Output "==== $($allErrs.Count) error / exception line(s), $($errs.Count) naming TerroritySmellatory"
$allErrs | Group-Object | ForEach-Object { "  $($_.Count)x $($_.Name)" } | Select-Object -First 30

$nMod = @($L | Where-Object { $_ -match "TerroritySmellatory $([regex]::Escape($Version)) loaded\.\s*$" }).Count
Write-Output '==== the driver'
$L | Where-Object { $_ -match 'SCATTER|^  #\d+ at|Hidden outposts:' } | ForEach-Object { $_ -replace '^\[Info\s+:\s*\w+\]\s*', '' }
$bad = @($L | Where-Object { $_ -match 'SCATTER FAIL' }).Count
$good = @($L | Where-Object { $_ -match 'SCATTER PASS' }).Count
$nf = $bad + [int]($errs.Count -gt 0) + [int](-not $regRestored)
$v = if ($nf -gt 0) { 'FAIL' } elseif (-not $ready -or $nMod -ne 1 -or $good -eq 0) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT: $v  ($bad failed of $($good + $bad) driver checks; $($errs.Count) error lines naming the mod; registry put back: $regRestored; finished: $ready)"
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
