# run-autotest.ps1 [-Only LETTERS] [-NoKit] [-Timeout SEC] [-Zip PATH] [-Keep] [-Dry]
#
# TerroritySmellatory's unattended in-game CLIENT test on WINDOWS (2026-12-06, for 0.6.0's world PvP rule; 2026-12-07 phase C for 0.7.0's outposts,
# phase U for the menus-schema-v2 panel window, phase L for the ten languages and the player's override files).
# Copied from AwayFromHome's tools/afh-autotest/run-autotest.ps1 (DvergrAllies' before it).
# The real Valheim client, WINDOWED 1920 x 1080 (Autotester Standard v2.2; it was 1280 x 720 before 0.7.1) (the panel is IMGUI: a graphics-less client never calls OnGUI), a single-player world
# (so this game is the server AND a player: the listen-host path), BepInEx 5.4.2360 + TerroritySmellatory + the TerrAutoTest driver.
# -Zip installs a packed release zip instead of bin\TerroritySmellatory.dll: that is the release gate's "clean install of the package".
#
# PHASES. -Only picks the in-world phases by letter (any of P C U L, in any case); nothing = all four, in the order P, C, U, L:
#   P = 0.6.0's world PvP rule      C = 0.7.0's capturable outposts      U = menus schema v2 (the territory panel as one window)
#   L = 9L: the ten languages against the repo's Translations\<Language>\terroritysmellatory.json, and the player's override files.
#   The game's language is set to English for the run by the driver (Localization.SetLanguage, phase G) and put back at the end; the registry key it
#   writes is the one exported before and restored after. Phase L needs the repo's Translations folder (TS_AUTOTEST_TRANSLATIONS) and the DLL built
#   from it (the JSON files are embedded: a file newer than the DLL is "rebuild first"). It writes three test override files into the PRIVATE copy's
#   BepInEx\config\TerroritySmellatory\Translations: German\override.json (one key, wins), Swedish\test.json (one real key and one unknown),
#   French\broken.json (not JSON: a warning in the log, never an error).
#   WITH the war-camp kit (the default whenever phase C runs): GuildyMcWarface's built DLL and its art bundle are installed beside the mod, in the
#     private copy only, so ZNetScene has OP_Standard - a held outpost keeps a standard, players found outposts by building one, a supply cache
#     is filled. Needs GuildyMcWarface\bin\Release\net48\GuildyMcWarface.dll and GuildyMcWarface\HexiumDist\plugins\guildymcwarface_kit, built.
#     Guilds is NOT installed (the kit lists it as a package dependency but loads without it).
#   WITHOUT it (-NoKit): the kit is left out and an outpost is taken the old way, by holding the ground.
#   Phases P, U and L alone install no kit. The usual runs, one each:
#     heavy.ps1 6G terr-client-kit   <this file>                  (phases P, C, U and L, with the kit: the full run)
#     heavy.ps1 6G terr-client-nokit <this file> -NoKit -Only C   (phase C, without the kit)
#     heavy.ps1 6G terr-client-menus <this file> -Only U          (the panel window alone)
#     heavy.ps1 6G terr-client-9l    <this file> -Only L          (the languages alone)
#     heavy.ps1 6G terr-client-camps <this file> -Only H          (0.7.2: the no-cost standard and the hidden outposts, with pictures; needs the kit)
#   Checks that need a second player are listed at the end as NOT ASSESSED and make the verdict NOT ASSESSED even when everything else passes.
#
# IT IS ONE HEAVY JOB (a game client): one at a time on this machine, through the gate, and only with the owner's go:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G terr-client <this file> [-Zip <zip>]
#
# What it never touches:
#   - the Steam install: the client is MIRRORED to %USERPROFILE%\valheim-testbed\autotest-terroritysmellatory\client-game, and BepInEx goes only there;
#   - any Gale profile, any real save: the driver sends every character and world to <run>\saves (Utils.SetSaveDataPath) and refuses to run otherwise;
#   - the game's settings in the registry (HKCU\Software\IronGate): exported before and put back after, then compared;
#   - checked independently: every file under AppData\LocalLow\IronGate and Steam's userdata\*\892970 is hashed before and after.
# What it does NOT cover: a second player (no hit is ever landed on anyone), a dedicated server with remote clients, a mouse click on the panel.
#
# Exit: 0 PASS, 1 FAIL, 2 setup error (nothing run), 3 not safe to start, 4 NOT ASSESSED (did not finish, or checks skipped).
param([string]$Only = "", [int]$Timeout = 0, [string]$Zip = "", [switch]$NoKit, [switch]$Keep, [switch]$Dry, [string]$QuestDll = "")
$ErrorActionPreference = "Stop"
if ($Only -and $Only -notmatch '(?i)^[PCULHQ]+$') { Write-Output "-Only takes the letters P, C, U, L, H and Q (any of them, any case); got '$Only'"; exit 2 }

$Here = $PSScriptRoot
$Mod = (Resolve-Path "$Here\..\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$BepZip = "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip"
$SteamClient = "C:\Program Files (x86)\Steam\steamapps\common\Valheim"
$Base = "$env:USERPROFILE\valheim-testbed\autotest-terroritysmellatory"
$ClientGame = "$Base\client-game"
$Pack = "$Base\pack"
$ModDll = "$Mod\bin\TerroritySmellatory.dll"
# The war-camp kit (phase C): the same two files its own rig installs - the DLL, and its art bundle beside it. Never Guilds.
$KitRoot = (Join-Path (Split-Path $Mod -Parent) "GuildyMcWarface")
$KitDll = "$KitRoot\bin\Release\net48\GuildyMcWarface.dll"
$KitBundle = "$KitRoot\HexiumDist\plugins\guildymcwarface_kit"
$RunP = (-not $Only) -or ($Only -match "(?i)p")
$RunC = (-not $Only) -or ($Only -match "(?i)c")
$RunU = (-not $Only) -or ($Only -match "(?i)u")
$RunL = (-not $Only) -or ($Only -match "(?i)l")
$RunH = (-not $Only) -or ($Only -match "(?i)h")
# 0.7.3 phase Q (quest areas): only when named, as it installs QuestyMcTreasureface 0.1.0 from its released zip beside the mod, in the private copy only.
#     heavy.ps1 6G terr-client-quest <this file> -Only Q
$RunQ = ($Only -match "(?i)q")
$QuestZip = (Join-Path (Split-Path $Mod -Parent) "QuestieMcTreasure\HexiumDist\QuestyMcTreasureface-v0.1.0.zip")
# -QuestDll <QuestMod.dll>: phase Q against that build of the quest mod instead of the released zip, and its bound-sign checks Q08/Q09 too
# (QuestyMcTreasureface 0.1.1 places a giver bound with no town by areas; 0.1.0 did not).
if ($QuestDll -and -not $RunQ) { Write-Output "-QuestDll is for phase Q: add -Only Q"; exit 2 }
$WantKit = ($RunC -or $RunH) -and (-not $NoKit)
$Phases = (@(if ($RunP) { "P" }) + @(if ($RunC) { "C" }) + @(if ($RunU) { "U" }) + @(if ($RunL) { "L" }) + @(if ($RunH) { "H" }) + @(if ($RunQ) { "Q" })) -join " "
$Translations = "$Mod\Translations"
# The game's boot and the world take about ten minutes at worst; each phase adds its own game time on top (P about 5 minutes, C about 15, U about 4, L about 5).
# The timeout grows to fit what is selected: P alone 900 s, C alone 1500 s (as before), all four 2340 s. -Timeout overrides it.
if ($Timeout -le 0) { $Timeout = 600 + $(if ($RunP) { 300 } else { 0 }) + $(if ($RunC) { 900 } else { 0 }) + $(if ($RunU) { 240 } else { 0 }) + $(if ($RunL) { 300 } else { 0 }) + $(if ($RunH) { 900 } else { 0 }) + $(if ($RunQ) { 300 } else { 0 }) }


$DriverDll = "$Here\bin\TerrAutoTest.dll"
$Version = (Select-String "$Mod\TerroritySmellatory.csproj" -Pattern '<TSVersion>([^<]+)</TSVersion>').Matches[0].Groups[1].Value
$Ts = Get-Date -Format yyyyMMdd-HHmmss
$Run = "$Base\runs\$Ts"
$Results = "$Run\results-rig.txt"

function Log($text) { $line = "[rig $(Get-Date -Format HH:mm:ss)] $text"; Write-Output $line; Add-Content "$Run\rig.log" $line -Encoding utf8 }
function Check($id, $what, [bool]$ok, $why = "") {
    $line = if ($ok) { "PASS`trig`t$id $what`t" } else { "FAIL`trig`t$id $what`t$why" }
    Write-Output ($line -replace "`t", "  "); Add-Content $Results $line -Encoding utf8
}

# ---- preflight (nothing changes before these pass) ------------------------------------------------------------------------------------------------
$need = @($BepZip, "$SteamClient\valheim.exe", $DriverDll)
if ($Zip) { $need += $Zip } else { $need += $ModDll }
if ($WantKit) { $need += $KitDll; $need += $KitBundle }
if ($RunL) { $need += $Translations }
if ($RunQ) { $need += $(if ($QuestDll) { $QuestDll } else { $QuestZip }) }
foreach ($f in $need) { if (-not (Test-Path $f)) { Write-Output "missing $f"; exit 2 } }
$newer = @(Get-ChildItem $Mod -Include *.cs, *.csproj -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|tests|unity|unity-project|HexiumDist)\\' } | Where-Object { $_.LastWriteTime -gt (Get-Item $ModDll).LastWriteTime })
if (-not $Zip -and $newer.Count -gt 0) { Write-Output "the mod source is newer than $ModDll ($($newer[0].Name)): rebuild first"; exit 2 }
# The translation files are embedded in the DLL: a file changed since the build is a DLL that does not hold it (phase L would compare the new file with the old words).
if ($RunL -and -not $Zip) {
    $newerTr = @(Get-ChildItem $Translations -Filter *.json -Recurse -File | Where-Object { $_.LastWriteTime -gt (Get-Item $ModDll).LastWriteTime })
    if ($newerTr.Count -gt 0) { Write-Output "a translation file is newer than $ModDll ($($newerTr[0].Directory.Name)\$($newerTr[0].Name)): the files are embedded, rebuild first"; exit 2 }
}
$newerDrv = @(Get-ChildItem "$Here\src" -Filter *.cs -File | Where-Object { $_.LastWriteTime -gt (Get-Item $DriverDll).LastWriteTime })
if ($newerDrv.Count -gt 0) { Write-Output "the driver source is newer than $DriverDll ($($newerDrv[0].Name)): rebuild first"; exit 2 }
if ($WantKit) {
    $kitNewer = @(Get-ChildItem "$KitRoot\src", "$KitRoot\Translations" -Include *.cs, *.json -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt (Get-Item $KitDll).LastWriteTime })
    if ($kitNewer.Count -gt 0) { Write-Output "the kit source is newer than $KitDll ($($kitNewer[0].Name)): rebuild GuildyMcWarface first"; exit 2 }
}
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { Write-Output "REFUSING: Steam is not running (the game cannot start SteamAPI without it)"; exit 3 }
$foreign = @(Get-Process valheim, valheim_server -ErrorAction SilentlyContinue)
if ($foreign.Count -gt 0) { Write-Output "REFUSING: a Valheim client or server is already running (pid $($foreign.Id -join ', ')): the owner may be playing, or another job is running"; exit 3 }
$freeMb = [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1024)
if ($freeMb -lt 6000) { Write-Output "REFUSING: only $freeMb MB of RAM free (the client needs about 3 GB, plus room for the desktop)"; exit 3 }
$modShown = if ($Zip) { "package $Zip" } else { $ModDll }
Write-Output "TerroritySmellatory $Version ($modShown, sha256 $((Get-FileHash $(if ($Zip) { $Zip } else { $ModDll })).Hash.Substring(0,12))), driver $((Get-FileHash $DriverDll).Hash.Substring(0,12)), phases A W G $Phases, kit $(if ($WantKit) { "INSTALLED (GuildyMcWarface $((Get-FileHash $KitDll).Hash.Substring(0,12)))" } elseif ($RunC) { "left out (-NoKit)" } else { "not needed (phase C is not run)" }), timeout ${Timeout}s, $freeMb MB free"
if ($Dry) { exit 0 }

New-Item -ItemType Directory -Force $Run, "$Run\saves" | Out-Null
New-Item -ItemType File -Force $Results | Out-Null
Log "run $Ts"

# ---- private game copy, BepInEx, the mods ---------------------------------------------------------------------------------------------------------
Log "mirroring the client into $ClientGame (first time: a few GB; afterwards only what changed)"
# 2026-12-14: hard links to one shared read-only game copy (Autotester Standard 2.3, rule 2.2), not a full private copy
. (Join-Path $env:USERPROFILE "WubarrkCODING\ValheimMods\libs-Tools\rig\Sync-LinkedGame.ps1")
$sync = Sync-LinkedGame -Steam $SteamClient -Game $ClientGame
if (-not $sync.Ok) { Log "copying the client failed ($($sync.Error))"; exit 2 }
if (-not (Test-Path "$Pack\BepInExPack_Valheim")) { Expand-Archive $BepZip $Pack -Force }
$bp = "$Pack\BepInExPack_Valheim"
Copy-Item "$bp\winhttp.dll", "$bp\doorstop_config.ini" $ClientGame -Force
if (Test-Path "$ClientGame\BepInEx") { Remove-Item "$ClientGame\BepInEx" -Recurse -Force }
New-Item -ItemType Directory -Force "$ClientGame\BepInEx\config", "$ClientGame\BepInEx\plugins\Wubarrk-TerroritySmellatory", "$ClientGame\BepInEx\plugins\TerrAutoTest" | Out-Null
Copy-Item "$bp\BepInEx\core" "$ClientGame\BepInEx\" -Recurse -Force
Copy-Item "$bp\BepInEx\config\BepInEx.cfg" "$ClientGame\BepInEx\config\" -Force
if ($Zip) {
    Expand-Archive $Zip "$Run\pkg" -Force
    Copy-Item "$Run\pkg\plugins\*" "$ClientGame\BepInEx\plugins\Wubarrk-TerroritySmellatory\" -Force
} else { Copy-Item $ModDll "$ClientGame\BepInEx\plugins\Wubarrk-TerroritySmellatory\" -Force }
if ($WantKit) {
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\Wubarrk-GuildyMcWarface" | Out-Null
    Copy-Item $KitDll, $KitBundle "$ClientGame\BepInEx\plugins\Wubarrk-GuildyMcWarface\" -Force
}
Copy-Item $DriverDll "$ClientGame\BepInEx\plugins\TerrAutoTest\" -Force
if ($RunQ) {
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\Wubarrk-QuestyMcTreasureface" | Out-Null
    if ($QuestDll) {
        Copy-Item $QuestDll "$ClientGame\BepInEx\plugins\Wubarrk-QuestyMcTreasureface\QuestMod.dll" -Force
        Log "QuestyMcTreasureface from -QuestDll $QuestDll (QuestMod.dll sha256 $((Get-FileHash $QuestDll).Hash.Substring(0,12))); bound-sign checks Q08/Q09 on"
    } else {
        Expand-Archive $QuestZip "$Run\questmod-zip" -Force
        Copy-Item "$Run\questmod-zip\plugins\*" "$ClientGame\BepInEx\plugins\Wubarrk-QuestyMcTreasureface\" -Force
        Log "QuestyMcTreasureface 0.1.0 installed from the released zip (QuestMod.dll sha256 $((Get-FileHash "$Run\questmod-zip\plugins\QuestMod.dll").Hash.Substring(0,12)))"
    }
}
if ($RunL) {
    # The player's override folder (9L), in the private copy only: a key that wins, a language that exists only as an override (with an unknown key the mod must
    # ignore), and a file that is not JSON (a warning in the log, never an error). Written without a BOM; the driver reads these files back to know what to expect.
    $ovrRoot = "$ClientGame\BepInEx\config\TerroritySmellatory\Translations"
    New-Item -ItemType Directory -Force "$ovrRoot\German", "$ovrRoot\Swedish", "$ovrRoot\French" | Out-Null
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText("$ovrRoot\German\override.json", "{`n  `"ts_panel_close`": `"Schliessen (Testdatei)`"`n}`n", $utf8)
    [IO.File]::WriteAllText("$ovrRoot\Swedish\test.json", "{`n  `"ts_panel_close`": `"St\u00e4ng`",`n  `"ts_not_a_real_key`": `"ignored`"`n}`n", $utf8)
    [IO.File]::WriteAllText("$ovrRoot\French\broken.json", "{ `"ts_panel_close`": `"oops`"`n", $utf8)
}
Get-ChildItem "$ClientGame\BepInEx\plugins" -Recurse -Filter *.dll | Get-FileHash | ForEach-Object { "$($_.Hash)  $($_.Path)" } | Set-Content "$Run\dll.sha256"

# ---- safety baseline: the real game data and the registry -----------------------------------------------------------------------------------------
$RealData = @("$env:USERPROFILE\AppData\LocalLow\IronGate") + @(Get-ChildItem "C:\Program Files (x86)\Steam\userdata" -Directory -ErrorAction SilentlyContinue | ForEach-Object { "$($_.FullName)\892970" } | Where-Object { Test-Path $_ })
function Hash-Real { $rows = foreach ($d in $RealData) { if (Test-Path $d) { Get-ChildItem $d -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object { "$((Get-FileHash $_.FullName -ErrorAction SilentlyContinue).Hash)  $($_.FullName)" } } }; @($rows | Sort-Object) }
$realBefore = Hash-Real
$realBefore | Set-Content "$Run\real-data-before.txt"
$RegKey = "HKCU\Software\IronGate"
$hadReg = $false
cmd /c "reg query `"$RegKey`" >nul 2>&1"
if ($LASTEXITCODE -eq 0) { cmd /c "reg export `"$RegKey`" `"$Run\registry-before.reg`" /y >nul 2>&1"; $hadReg = $true }
Log "safety baseline: $($realBefore.Count) real game-data file(s) hashed in $($RealData.Count) folder(s); registry $RegKey $(if ($hadReg) { 'exported' } else { 'absent' })"

# ---- the run --------------------------------------------------------------------------------------------------------------------------------------
$client = $null; $finished = $false
try {
    $env:SteamAppId = "892970"
    $env:TS_AUTOTEST_OUT = $Run
    $env:TS_AUTOTEST_TIMEOUT = "$Timeout"
    $env:TS_EXPECT_VERSION = ($Version -replace '-(alpha|beta|rc)\.\d+$', '')   # a pre-release package carries a plain X.Y.Z plugin version
    $env:TS_AUTOTEST_SAVEDIR = "$Run\saves"
    $env:TS_AUTOTEST_ONLY = $Only
    $env:TS_AUTOTEST_KIT = $(if ($WantKit) { "1" } else { "0" })
    $env:TS_AUTOTEST_QUEST = $(if ($RunQ) { "1" } else { "0" })
    $env:TS_AUTOTEST_QUEST_BOUND = $(if ($RunQ -and $QuestDll) { "1" } else { "0" })
    $env:TS_AUTOTEST_TRANSLATIONS = $(if ($RunL) { $Translations } else { "" })
    $cliArgs = @("--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$ClientGame\BepInEx\core\BepInEx.Preloader.dll`"",
        "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080", "-logFile", "`"$Run\Player.log`"")
    $client = Start-Process "$ClientGame\valheim.exe" -ArgumentList $cliArgs -WorkingDirectory $ClientGame -PassThru
    Log "started the client (pid $($client.Id)); waiting for $Run\done.txt (up to $($Timeout + 180) s)"
    $t0 = Get-Date
    $doneAt = $null
    while (-not $client.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt ($Timeout + 180)) {
        if (-not $doneAt -and (Test-Path "$Run\done.txt")) { $doneAt = Get-Date; $finished = $true; Log "results written after $([int]((Get-Date) - $t0).TotalSeconds) s; letting the game log out and quit" }
        if ($doneAt -and ((Get-Date) - $doneAt).TotalSeconds -gt 120) { Log "the game did not quit 120 s after its results: stopping it"; break }
        Start-Sleep -Seconds 2
    }
    if (-not $finished -and (Test-Path "$Run\done.txt")) { $finished = $true }
    if (-not $client.HasExited) {
        if (-not $doneAt) { Log "no results after $($Timeout + 180) s: stopping the game" }
        $client.CloseMainWindow() | Out-Null
        if (-not $client.WaitForExit(20000)) { $client.Kill(); $client.WaitForExit(10000) | Out-Null }
    }
    Log "the client exited"
}
finally {
    $ErrorActionPreference = "Continue"
    if ($client -and -not $client.HasExited) { $client.Kill() }
    foreach ($v in "SteamAppId", "TS_AUTOTEST_OUT", "TS_AUTOTEST_TIMEOUT", "TS_EXPECT_VERSION", "TS_AUTOTEST_SAVEDIR", "TS_AUTOTEST_ONLY", "TS_AUTOTEST_KIT", "TS_AUTOTEST_QUEST", "TS_AUTOTEST_QUEST_BOUND", "TS_AUTOTEST_TRANSLATIONS") { Remove-Item "Env:\$v" -ErrorAction SilentlyContinue }
    Copy-Item "$ClientGame\BepInEx\LogOutput.log" "$Run\LogOutput.log" -ErrorAction SilentlyContinue
    if ($hadReg) {
        cmd /c "reg export `"$RegKey`" `"$Run\registry-after-run.reg`" /y >nul 2>&1"
        $changed = [bool](Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-after-run.reg" -ErrorAction SilentlyContinue))
        cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"
        cmd /c "reg import `"$Run\registry-before.reg`" >nul 2>&1"
        cmd /c "reg export `"$RegKey`" `"$Run\registry-restored.reg`" /y >nul 2>&1"
        $same = -not (Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-restored.reg"))
        Check "R92-registry" "the game's registry settings ($RegKey) are exactly as before ($(if ($changed) { 'the run wrote to them; put back from the export' } else { 'untouched' }))" $same "the restored export differs; see $Run\registry-*.reg"
    } else {
        $exists = $false; cmd /c "reg query `"$RegKey`" >nul 2>&1"; if ($LASTEXITCODE -eq 0) { $exists = $true; cmd /c "reg export `"$RegKey`" `"$Run\registry-created.reg`" /y >nul 2>&1"; cmd /c "reg delete `"$RegKey`" /f >nul 2>&1" }
        Check "R92-registry" "the game's registry settings ($RegKey) did not exist before and do not now$(if ($exists) { ' (the run created them; removed)' })" $true
    }
    $realAfter = Hash-Real
    $realAfter | Set-Content "$Run\real-data-after.txt"
    $diff = @(Compare-Object $realBefore $realAfter | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" })
    Check "R90-real-data" "the real game data ($($realBefore.Count) file(s) under AppData\LocalLow\IronGate and Steam Cloud's 892970) is byte-identical before and after" ($diff.Count -eq 0) ("SAFETY VIOLATION: " + (($diff | Select-Object -First 5) -join " | "))
}

# ---- report ---------------------------------------------------------------------------------------------------------------------------------------
$errs = @(Select-String -Path "$Run\LogOutput.log" -Pattern "\[(Error|Fatal)|Exception|Feature Lost" -ErrorAction SilentlyContinue | Where-Object { $_.Line -notmatch "RESULT" } | ForEach-Object { $_.Line })
if (-not $Keep) { Remove-Item "$Run\saves" -Recurse -Force -ErrorAction SilentlyContinue }
$rows = @()
if (Test-Path "$Run\results.tsv") { $rows += @(Get-Content "$Run\results.tsv" -Encoding utf8 | Select-Object -Skip 1) }
$rows += @(Get-Content $Results -Encoding utf8)
$p = @($rows | Where-Object { $_ -match "^PASS`t" }).Count
$f = @($rows | Where-Object { $_ -match "^FAIL`t" }).Count
$s = @($rows | Where-Object { $_ -match "^SKIP`t" -and $_ -notmatch "not selected" }).Count
$naRows = @($rows | Where-Object { $_ -match "^NA`t" })
$na = $naRows.Count
$why = ""
if (-not $finished) { $why = "no done.txt: the run never finished" }
elseif ((Get-Content "$Run\done.txt" -Raw) -match "overall timeout|safety refusal") { $why = (Get-Content "$Run\done.txt" -Raw).Trim() }
elseif ($p + $f -eq 0) { $why = "0 checks reported a result" }
elseif ($s -gt 0) { $why = "$s check(s) were skipped" }
elseif ($na -gt 0) { $why = "$na check(s) need more than this rig has (a second player, the Guilds mod, a dedicated server) and are listed below as NOT ASSESSED: every check that could run, did" }
Write-Output ""
Write-Output "==== results ($Run\results.txt)"
if (Test-Path "$Run\results.txt") { Get-Content "$Run\results.txt" -Encoding utf8 }
Get-Content $Results -Encoding utf8 | ForEach-Object { $_ -replace "`t", "  " }
Write-Output ""
if ($naRows.Count -gt 0) {
    Write-Output ""
    foreach ($row in $naRows) { $c = $row -split "`t"; Write-Output "NOT ASSESSED: $($c[2]) ($($c[3]))" }
}
Write-Output ""
Write-Output "==== $($errs.Count) error line(s) in LogOutput.log"
$errs | Select-Object -First 30
$verdict = if ($f -gt 0) { "FAIL" } elseif ($why) { "NOT ASSESSED" } else { "PASS" }
Write-Output ""
Write-Output "==== VERDICT: $verdict  ($p pass, $f fail, $s skipped, $na not assessed, of $($p + $f + $s + $na) checks; $($errs.Count) error lines)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output "all output: $Run"
Add-Content "$Run\results.txt" "VERDICT: $verdict" -Encoding utf8
exit $(if ($f -gt 0) { 1 } elseif ($why) { 4 } else { 0 })
