# gate-chain.ps1 [-Screen] [-From N] : TerroritySmellatory's test chain in the order of libs-Tools\ORDER-OF-OPS-v1.md, one gate job per step.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gate-chain.ps1            steps 1 to 9: nobody is needed, nothing takes the screen
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gate-chain.ps1 -Screen    and 10 and 11, which do: ONLY on the owner's go
# Start it plainly, never inside heavy.ps1: every step that needs the machine is its own job for the gate, whose queue does the waiting.
# It stops at the first step that does not pass, and prints one line a step. After step 5 (staging) any rebuild starts again from step 1.
# Not here, because a person decides them: the shots' review page, the design check, and the fold (STATUS.md).
param([switch]$Screen, [int]$From = 1)
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
Set-Location $Mod
$Heavy = "$env:USERPROFILE\valheim-testbed\heavy.ps1"
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common'
$Dll = "$Mod\bin\TerroritySmellatory.dll"
$Logs = "$env:USERPROFILE\valheim-testbed\autotest-terroritysmellatory\chain-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
New-Item -ItemType Directory -Force $Logs | Out-Null

function Step([int]$n, [string]$name, [string]$cap, [string]$label, [string[]]$command, [string]$must) {
  if ($n -lt $From) { Write-Output ("{0,2}  not run (-From $From)  $name" -f $n); return }
  $log = "$Logs\$n-$label.log"
  if ($cap) { & powershell -NoProfile -ExecutionPolicy Bypass -File $Heavy $cap $label @command *> $log } else { & $command[0] @($command | Select-Object -Skip 1) *> $log }
  $code = $LASTEXITCODE
  $last = @(Get-Content $log | Where-Object { $_ -match $must }) | Select-Object -Last 1
  if ($code -ne 0 -or -not $last) {
    Write-Output ("{0,2}  STOPPED  $name (exit $code). Last lines of $log :" -f $n)
    Get-Content $log -Tail 12
    exit 1
  }
  Write-Output ("{0,2}  PASS  $name : $($last.Trim())" -f $n)
}

Step 1 'build, 0 warnings' 4G terr-build @('dotnet', 'build', '-c', 'Release', '-p:TSSkipFold=true') '^\s+0 Warning'
$ref = @('dotnet', 'run', '--project', '..\libs-Tools\refcheck', '-c', 'Release', '--', 'bin\TerroritySmellatory.dll', '--refs')
Step 2 'reference check, client' 4G terr-refcheck-c ($ref + @("$Steam\Valheim\valheim_Data\Managed", '--refs', '..\libs-Tools')) 'RESULT: OK'
Step 3 'reference check, dedicated server' 4G terr-refcheck-s ($ref + @("$Steam\Valheim dedicated server\valheim_server_Data\Managed", '--refs', '..\libs-Tools')) 'RESULT: OK'
Step 4 'off-game harness' 4G terr-harness @('dotnet', 'run', '-c', 'Release', '--project', 'tests\TerritoryTests.csproj') ' passed, 0 failed'
Step 5 'translations' '' translations @('python', '-X', 'utf8', '-I', 'tools\check_translations.py') ': 0 failed of'
$hash = (Get-FileHash $Dll).Hash.ToLower()
New-Item -ItemType Directory -Force "$Mod\HexiumDist\plugins" | Out-Null
Copy-Item $Dll, "$Mod\bin\TerroritySmellatory.pdb" "$Mod\HexiumDist\plugins\" -Force
if ((Get-FileHash "$Mod\HexiumDist\plugins\TerroritySmellatory.dll").Hash.ToLower() -ne $hash) { Write-Output '    STOPPED  staging: the copy is not the build'; exit 1 }
Write-Output "    staged  DLL sha256 $hash"
Step 6 'test drivers' 4G terr-drivers @('dotnet', 'build', 'tests\autotest-win\TerrAutoTest.csproj', '-c', 'Release') '0 Error'
Step 7 'server smoke' 6G terr-server @("$Mod\tools\server-smoke.ps1") 'VERDICT: PASS'
Step 8 'scatter driver' 4G terr-scatter-build @('dotnet', 'build', 'tests\scatter-win\TerrScatterTest.csproj', '-c', 'Release') '0 Error'
Step 9 'joint test: hidden outposts with GuildyMcWarface on a dedicated server' 6G terr-scatter @("$Mod\tools\scatter-smoke.ps1") 'VERDICT: PASS'
if ($Screen) {
  Step 10 'two-party test (Groups, Guilds, dedicated server and client)' 12G terr-mp @("$Mod\tests\autotest-win\run-mp.ps1") 'VERDICT: PASS'
  # NOT ASSESSED (exit 4) is this one's best: 11 of its rows need a second person. Read its verdict yourself.
  & powershell -NoProfile -ExecutionPolicy Bypass -File $Heavy 6G terr-client "$Mod\tests\autotest-win\run-autotest.ps1" *> "$Logs\11-terr-client.log"
  Write-Output "11  exit $LASTEXITCODE  client autotest, every phase: $(@(Get-Content "$Logs\11-terr-client.log" | Where-Object { $_ -match 'VERDICT' }) | Select-Object -Last 1)"
} else { Write-Output '    10 and 11 (the two-party test and the client autotest) not run: they take the screen (-Screen, on the owner''s go)' }
Write-Output "==== CHAIN DONE  DLL $($hash.Substring(0,12))  logs $Logs"
