# server-smoke.ps1 [-Wait SEC] : headless dedicated-server smoke for TerroritySmellatory on WINDOWS.
# Adapted 2026-12-06 from AwayFromHome's tools/server-smoke.ps1 (itself DvergrAllies', itself BlightedHeart's).
#
# ALWAYS through the machine's gate:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G terr-server <this file>
#
# Boots a private copy of the dedicated server (%USERPROFILE%\valheim-testbed\autotest-terroritysmellatory\server-game) with
# BepInEx 5.4.2360 + TerroritySmellatory (bin/), a fresh world AND a hand-written territory file for it (a war world: "worldPvp"
# ForcedOn, a safe-haven town, a plot that sets no PvP rule, and - version 8, 0.7.0 - three outposts: one admin-marked and held by
# a player with a lock still running, one admin-marked and nobody's, one FOUNDED by a player and neutral for hours), waits for the
# world, lets zones settle 30 s, and stops it (a hidden Windows server cannot be sent Ctrl+C: it is killed; the shutdown save is
# not checked - the capture rule saves when it deletes, so the file on disk is read after the kill).
# What it shows: the plugin loads on this game build, every Harmony patch class binds, the file format self-check passes, and the
# server reads a version 8 file with the world's PvP rule; the capture rule reports its outposts and (no kit is installed in this
# server) says once that the kit is absent, deletes the founded outpost whose neutral time ran out, and leaves the held outpost's
# holder and capture time in the saved file. What it does NOT show: anything a player's game does (PvP itself, the panel, banners,
# the map, the capture bar), a capture, a standard, a supply cache - no client joins and the kit is not installed.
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

# The world's territory file, written by hand as an admin would: version 8, the world's PvP rule, a safe haven, a plain plot, and three
# outposts (0.7.0). The times are UTC ticks as the server writes them, taken from the clock now so "a lock still running" and "neutral
# for hours" stay true whenever the smoke runs: the Fort was taken 5 minutes ago (CaptureLockMinutes 45: 40 left), its holder seen a
# minute ago; the Abandoned Camp was founded by a player and has been neutral for 5 hours (FoundedNeutralExpiryMinutes 30).
$utf8 = New-Object System.Text.UTF8Encoding($false)
$capturedTicks = [DateTime]::UtcNow.AddMinutes(-5).Ticks
$seenTicks = [DateTime]::UtcNow.AddMinutes(-1).Ticks
$neutralTicks = [DateTime]::UtcNow.AddHours(-5).Ticks
$file = @'
{
  "version": 8, "worldName": "TSDedi", "worldUid": 0, "nextId": 6,
  "worldPvp": "ForcedOn",
  "territories": [
    { "id": 1, "name": "Haven", "shape": "Circle", "x": 0, "y": 30, "z": 0, "halfX": 60, "halfZ": 60, "yaw": 0,
      "pvp": "ForcedOff", "flags": [ "BuildProtect", "NoMonsterSpawns", "NoRaids", "Announce", "ShowOnMap" ] },
    { "id": 2, "name": "Plot", "shape": "Square", "x": 400, "y": 30, "z": 0, "halfX": 20, "halfZ": 20, "yaw": 0,
      "flags": [ "BuildProtect" ] },
    { "id": 3, "name": "Fort", "shape": "Circle", "x": 800, "y": 30, "z": 800, "halfX": 30, "halfZ": 30, "yaw": 0,
      "flags": [ "BuildProtect", "AccessProtect", "Announce", "ShowOnMap", "Sanctuary", "Capturable" ],
      "holderPlayer": 4242, "holderPlayerName": "Held Hero", "capturedUtc": __CAPTURED__, "holderSeenUtc": __SEEN__ },
    { "id": 4, "name": "Frontier", "shape": "Circle", "x": -800, "y": 30, "z": 800, "halfX": 30, "halfZ": 30, "yaw": 0,
      "flags": [ "BuildProtect", "Capturable" ], "standardX": -790, "standardZ": 805 },
    { "id": 5, "name": "Abandoned Camp", "shape": "Circle", "x": 800, "y": 30, "z": -800, "halfX": 30, "halfZ": 30, "yaw": 0,
      "flags": [ "BuildProtect", "AccessProtect", "Capturable" ], "founded": true, "neutralUtc": __NEUTRAL__ }
  ]
}
'@
$file = $file.Replace('__CAPTURED__', "$capturedTicks").Replace('__SEEN__', "$seenTicks").Replace('__NEUTRAL__', "$neutralTicks")
[IO.File]::WriteAllText("$worlds\$World.json", $file, $utf8)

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
$loaded = @($L | Where-Object { $_ -match "Loaded 5 territories for world '$World'" }).Count -ge 1
$worldRule = @($L | Where-Object { $_ -match "The world's PvP rule: PvP is forced on everywhere" }).Count -ge 1
$readOnly = @($L | Where-Object { $_ -match 'could not be read|Nothing will be saved|written by a newer' }).Count
# 0.7.0, the capture rule (Rules/Capture.cs): its one report line at load, the kit's absence said once, the founded outpost's expiry.
$outpostLine = @($L | Where-Object { $_ -match 'Capture: 3 outposts \(1 held, 1 founded\)' }).Count
$kitLines = @($L | Where-Object { $_ -match 'Capture: the war-camp kit is not installed: outposts are taken by holding the ground' }).Count
$expiredLog = @($L | Where-Object { $_ -match "Capture: founded outpost #5 'Abandoned Camp' stayed neutral for .* has expired" }).Count
# The file as the server left it (the hidden server is killed, so only a save the rule made itself is on disk: the expiry saves at once).
$saved = $null
try { $saved = Get-Content "$worlds\$World.json" -Raw -Encoding utf8 | ConvertFrom-Json } catch { }
$savedIds = if ($saved) { @($saved.territories | ForEach-Object { [int]$_.id } | Sort-Object) } else { @() }
$expiredGone = ($null -ne $saved) -and ($savedIds -notcontains 5) -and @($saved.territories | Where-Object { $_.name -eq 'Abandoned Camp' }).Count -eq 0
$fort = if ($saved) { $saved.territories | Where-Object { [int]$_.id -eq 3 } } else { $null }
$frontier = if ($saved) { $saved.territories | Where-Object { [int]$_.id -eq 4 } } else { $null }
$haven = if ($saved) { $saved.territories | Where-Object { [int]$_.id -eq 1 } } else { $null }
$holderKept = ($null -ne $fort) -and ([long]$fort.holderPlayer -eq 4242) -and ($fort.holderPlayerName -eq 'Held Hero') -and ([long]$fort.capturedUtc -eq $capturedTicks)
# Not byte for byte any more (the expiry saves), but nothing ELSE was changed unasked: the four that stay are as written.
$othersKept = ($null -ne $saved) -and (($savedIds -join ',') -eq '1,2,3,4') -and ($saved.worldPvp -eq 'ForcedOn') -and ($null -ne $haven) -and ($haven.pvp -eq 'ForcedOff') -and ($null -ne $frontier) -and ([float]$frontier.standardX -eq -790) -and ([float]$frontier.standardZ -eq 805) -and -not $frontier.holderPlayer -and -not $frontier.holderGuild

$why = ''
if (-not (Test-Path $log)) { $why = 'no BepInEx log: BepInEx never started' }
elseif ($exitedEarly) { $why = 'the server exited by itself before it was stopped' }
elseif (-not $ready) { $why = "the world never came up within ${Wait}s" }
elseif ($nMod -eq 0) { $why = "no 'TerroritySmellatory $Version loaded.' line" }
$checks = @(
  @("TerroritySmellatory $Version loaded on a dedicated server, with no patch class reported failed in its load line", ($nMod -eq 1)),
  @("every Harmony patch class bound ($patchFails 'failed to bind' lines)", ($patchFails -eq 0)),
  @('the territory file format self-check passed', $selfCheck),
  @("the hand-written version 8 file loaded: 5 territories for world '$World'", $loaded),
  @("the world's PvP rule was read from the file and logged (Forced on)", $worldRule),
  @("the store is writable: no 'could not be read' / 'nothing will be saved' / 'newer build' line ($readOnly)", ($readOnly -eq 0)),
  @("the capture rule reported its outposts at load: 'Capture: 3 outposts (1 held, 1 founded)' ($outpostLine line)", ($outpostLine -eq 1)),
  @("the kit's absence was reported exactly once ($kitLines line)", ($kitLines -eq 1)),
  @("the founded outpost neutral for hours was deleted by the capture rule ($expiredLog log line) and the saved file no longer holds it", (($expiredLog -eq 1) -and $expiredGone)),
  @('the held outpost kept its holder (player 4242, Held Hero) and its capturedUtc in the saved file', $holderKept),
  @('nothing else in the file changed unasked: ids 1 to 4 remain, the world PvP rule, the town, the placed capture point, the unheld outpost still unheld (it was not byte for byte: the expiry saved)', $othersKept),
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
