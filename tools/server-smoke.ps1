# server-smoke.ps1 [-Wait SEC] : headless dedicated-server smoke for TerroritySmellatory on WINDOWS.
# Adapted 2026-12-06 from AwayFromHome's tools/server-smoke.ps1 (itself DvergrAllies', itself BlightedHeart's).
#
# ALWAYS through the machine's gate:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G terr-server <this file>
#
# Boots a private copy of the dedicated server (%USERPROFILE%\valheim-testbed\autotest-terroritysmellatory\server-game) with
# BepInEx 5.4.2360 + TerroritySmellatory (bin/), a fresh world AND a hand-written territory file for it (a war world: "worldPvp"
# ForcedOn, a safe-haven town, a plot that sets no PvP rule), waits for the world, lets zones settle 30 s, and stops it (a hidden
# Windows server cannot be sent Ctrl+C: it is killed; the shutdown save is not checked).
# What it shows: the plugin loads on this game build, every Harmony patch class binds, the file format self-check passes, and the
# server reads a version 7 file with the world's PvP rule. What it does NOT show: anything a player's game does (PvP itself, the
# panel, banners, the map) - no client joins.
# The registry (HKCU\Software\IronGate) is exported before and put back after.
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
param([int]$Wait = 300)
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-terroritysmellatory"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Mod\bin\TerroritySmellatory.dll"
$Pdb = "$Mod\bin\TerroritySmellatory.pdb"
$Out = "$Base\server-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
$World = 'TSDedi'
$Version = (Select-String "$Mod\TerroritySmellatory.csproj" -Pattern '<TSVersion>([^<]+)</TSVersion>').Matches[0].Groups[1].Value

foreach ($f in @($Dll, $Pdb, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "smoke: missing $f"; exit 2 } }
$newer = @(Get-ChildItem $Mod -Include *.cs, *.csproj -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|tests|unity|unity-project)\\' -and $_.LastWriteTime -gt (Get-Item $Dll).LastWriteTime })
if ($newer.Count) { Write-Output "smoke: $($newer[0].Name) is newer than the DLL - rebuild first"; exit 2 }
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'smoke: a valheim_server is already running: not starting'; exit 3 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
robocopy $Steam $Game /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Output "smoke: copying the server failed (robocopy $LASTEXITCODE)"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
$worlds = "$Prof\BepInEx\config\TerroritySmellatory\worlds"
foreach ($d in 'BepInEx\plugins\Wubarrk-TerroritySmellatory', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
New-Item -ItemType Directory -Force $worlds | Out-Null
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll, $Pdb "$Prof\BepInEx\plugins\Wubarrk-TerroritySmellatory\"

# The world's territory file, written by hand as an admin would: version 7, the world's PvP rule, a safe haven, a plain plot.
$utf8 = New-Object System.Text.UTF8Encoding($false)
$file = @'
{
  "version": 7, "worldName": "TSDedi", "worldUid": 0, "nextId": 3,
  "worldPvp": "ForcedOn",
  "territories": [
    { "id": 1, "name": "Haven", "shape": "Circle", "x": 0, "y": 30, "z": 0, "halfX": 60, "halfZ": 60, "yaw": 0,
      "pvp": "ForcedOff", "flags": [ "BuildProtect", "NoMonsterSpawns", "NoRaids", "Announce", "ShowOnMap" ] },
    { "id": 2, "name": "Plot", "shape": "Square", "x": 400, "y": 30, "z": 0, "halfX": 20, "halfZ": 20, "yaw": 0,
      "flags": [ "BuildProtect" ] }
  ]
}
'@
[IO.File]::WriteAllText("$worlds\$World.json", $file, $utf8)
$fileHash = (Get-FileHash "$worlds\$World.json").Hash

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
  if (Select-String -Path "$Out\console.log" -Pattern 'Game server connected|Done generating locations|Opened Steam server' -Quiet -ErrorAction SilentlyContinue) {
    $ready = $true; Write-Output "smoke: server up after ~$([int]((Get-Date) - $t0).TotalSeconds) s; letting zones settle 30 s"; Start-Sleep -Seconds 30; break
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
$patchFails = @($L | Where-Object { $_ -match 'failed to bind' }).Count
$selfCheck = @($L | Where-Object { $_ -match 'Territory file format self-check passed' }).Count -ge 1
$loaded = @($L | Where-Object { $_ -match "Loaded 2 territories for world '$World'" }).Count -ge 1
$worldRule = @($L | Where-Object { $_ -match "The world's PvP rule: PvP is forced on everywhere" }).Count -ge 1
$readOnly = @($L | Where-Object { $_ -match 'could not be read|Nothing will be saved|written by a newer' }).Count
$fileKept = (Test-Path "$worlds\$World.json") -and ((Get-FileHash "$worlds\$World.json").Hash -eq $fileHash)

$why = ''
if (-not (Test-Path $log)) { $why = 'no BepInEx log: BepInEx never started' }
elseif ($exitedEarly) { $why = 'the server exited by itself before it was stopped' }
elseif (-not $ready) { $why = "the world never came up within ${Wait}s" }
elseif ($nMod -eq 0) { $why = "no 'TerroritySmellatory $Version loaded.' line" }
$checks = @(
  @("TerroritySmellatory $Version loaded on a dedicated server, with no patch class reported failed in its load line", ($nMod -eq 1)),
  @("every Harmony patch class bound ($patchFails 'failed to bind' lines)", ($patchFails -eq 0)),
  @('the territory file format self-check passed', $selfCheck),
  @("the hand-written version 7 file loaded: 2 territories for world '$World'", $loaded),
  @("the world's PvP rule was read from the file and logged (Forced on)", $worldRule),
  @("the store is writable: no 'could not be read' / 'nothing will be saved' / 'newer build' line ($readOnly)", ($readOnly -eq 0)),
  @('the hand-written file is byte for byte as written (nothing saved over it unasked)', $fileKept),
  @("0 error / exception lines naming TerroritySmellatory ($($errs.Count); $($allErrs.Count - $errs.Count) other)", ($errs.Count -eq 0)),
  @("registry $RegKey exactly as before ($(if ($regKeys.Count) { "the run wrote $($regKeys -join ', '); put back" } else { 'untouched' }))", $regRestored),
  @("registry: no player setting written ($(if ($regForeign.Count) { $regForeign -join ', ' } else { 'only Unity session bookkeeping' }))", ($regForeign.Count -eq 0))
)
$nf = 0
foreach ($c in $checks) { if (-not $c[1]) { $nf++ }; Write-Output ("{0}  {1}" -f $(if ($c[1]) { 'PASS' } else { 'FAIL' }), $c[0]) }
$v = if ($nf -gt 0) { 'FAIL' } elseif ($why) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT: $v  ($nf failed of $($checks.Count) checks; ready=$ready)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output '     note: the shutdown save is not checked on Windows (the hidden server is killed); no client joined, so nothing a player''s game does is covered'
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
