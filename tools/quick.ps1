# Fast way to compile and test the game scripts without opening Unity. Never opens a window.
#   tools\quick.ps1 -Me roulette                                   compile only
#   tools\quick.ps1 -Me roulette -Shots "a=seat:roulette-1:1;b=stand:roulette-1"   pictures into artifacts\quick\roulette\shots
#   tools\quick.ps1 -Me roulette -Soak "roulette-1:500"            plays by itself and checks the money
#   tools\quick.ps1 -Me roulette -Smoke                            every game and mode once
#   tools\quick.ps1 -Me roulette -Robot "roulette-1:60"           a made-up mouse clicks buttons and felts for 60 game seconds
#   tools\quick.ps1 -Me net -Net "host;join" -Plots roulette-1     several copies at once that play together over 127.0.0.1 (see Net\NetTest.cs)
# -Scripts another copy of unity\Assets\Scripts to compile (unfinished work)
# -Me      a name of your own; everybody works in an own copy, so nobody disturbs the others; the games themselves run one after another
# -Only    game scripts to compile besides Core and Guest, e.g. "Games\Roulette.cs" or "Games\Slots\*.cs": keeps you safe from half-written files of others
# -World   a world.json on disk instead of the one in the base build, to try a new floor plan with the present models
# -Plots   build only these plots (kinds or ids, comma separated): starts much faster
param([Parameter(Mandatory)][string]$Me, [string]$Shots = '', [string]$Soak = '', [switch]$Smoke, [string]$Robot = '', [string]$Only = '', [string]$Plots = '', [string]$World = '', [int]$W = 1920, [int]$H = 810, [int]$Seed = 7, [string]$Net = '', [string]$Scripts = '', [double]$Minutes = 5)
$ErrorActionPreference = 'Stop'; if (@($Shots, $Soak, $Robot | Where-Object { $_ }).Count -gt 1) { throw 'One of -Shots, -Soak, -Robot at a time' }
$root = Split-Path $PSScriptRoot; $base = $(if ($env:LBC_BASE) { $env:LBC_BASE } else { "$root\artifacts\base" }); $mine = "$root\artifacts\quick\$Me"; $game = "$mine\game"
$ready = Test-Path "$base\LuckyBreakCasino3D.exe"; if (-not $ready) { $base = "$root\artifacts\refs"; if ($Shots -or $Soak -or $Smoke -or $Robot) { "No base build yet, compiling only. Try again in a few minutes." } }
$proj = "$mine\src"; New-Item -ItemType Directory -Force $proj | Out-Null
$text = [IO.File]::ReadAllText("$root\tools\quick\Assembly-CSharp.csproj").Replace('$(MSBuildThisFileDirectory)..\..\', "$root\")
if ($Only) { $files = ($Only -split '[,;]' | ForEach-Object { "$root\unity\Assets\Scripts\" + $_.Trim() }) -join ';'; $text = $text.Replace('<Only></Only>', '<Only>yes</Only>').Replace('@(OnlyFile->''$(Scripts)%(Identity)'')', $files) }
[IO.File]::WriteAllText("$proj\Assembly-CSharp.csproj", $text)
$out = dotnet build "$proj\Assembly-CSharp.csproj" -c Release -v q --nologo "-p:Base=$base" "-p:UseArtifactsOutput=false" $(if ($Scripts) { "-p:Scripts=$((Resolve-Path -LiteralPath $Scripts).Path)\" }) "-p:ArtifactsPath=" -o "$mine\bin" 2>&1
$bad = $out | Where-Object { $_ -match 'error' } | ForEach-Object { ($_ -replace [regex]::Escape("$root\unity\Assets\Scripts\"), '') -replace ' \[.*$', '' } | Sort-Object -Unique
if ($LASTEXITCODE -ne 0) { $bad | Select-Object -First 30; "COMPILE FAILED"; exit 1 }
"compiled"
if (-not $ready -or -not $Shots -and -not $Soak -and -not $Smoke -and -not $Robot -and -not $Net) { exit 0 }
# own copy of the game: big files are hard links, the Managed folder is real
$stamp = (Get-Item "$base\LuckyBreakCasino3D_Data\globalgamemanagers").LastWriteTimeUtc.Ticks.ToString()
if (-not (Test-Path "$game\stamp.txt") -or [IO.File]::ReadAllText("$game\stamp.txt") -ne $stamp) {
    if (Test-Path $game) { Remove-Item -LiteralPath $game -Recurse -Force -Confirm:$false }
    foreach ($f in Get-ChildItem $base -Recurse -File) {
        $t = $game + $f.FullName.Substring($base.Length); New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null
        if ($f.Length -gt 1MB -and $f.Extension -notin '.dll', '.exe') { New-Item -ItemType HardLink -Path $t -Target $f.FullName | Out-Null } else { Copy-Item $f.FullName $t }
    }
    [IO.File]::WriteAllText("$game\stamp.txt", $stamp)
}
Copy-Item "$mine\bin\Assembly-CSharp.dll" "$game\LuckyBreakCasino3D_Data\Managed\Assembly-CSharp.dll" -Force
Copy-Item "$root\unity\Assets\Plugins\Rules\*.dll" "$game\LuckyBreakCasino3D_Data\Managed\" -Force
if ($env:LBC_NOWORDS) { foreach ($d in "Plugins\x86_64\lib*vosk.dll", "StreamingAssets\words") { Remove-Item "$game\LuckyBreakCasino3D_Data\$d" -Recurse -Force -Confirm:$false -ErrorAction SilentlyContinue } } else { & "$PSScriptRoot\words.ps1" -Into $game } # a test without the files that listen to words
$log = "$mine\run.log"; $a = "-batchmode -silent-crashes -logFile `"$log`" -seed $Seed -w $W -h $H $($env:LBC_ARGS)"
if ($Plots) { $a += " -only $Plots" }
if ($World) { $a += " -world `"$((Resolve-Path -LiteralPath $World).Path)`"" }
if ($Net) { $port = Get-Random -Minimum 28000 -Maximum 29000; $i = 0; $logs = @(); $many = @(foreach ($n in $Net -split ';') { $l = "$mine\run$i.log"; $logs += $l; ($a.Replace($log, $l) + " -nettest `"$n`" -netport $port -out `"$mine\shots`""); $i++ }) }
elseif ($Shots) { $a += " -shots `"$Shots`" -out `"$mine\shots`"" } elseif ($Soak) { $a += " -soak `"$Soak`"" } elseif ($Robot) { $a += " -robot `"$Robot`"" } else { $a += ' -smoke 1' }
# one heavy program at a time, see heavy.ps1
. "$PSScriptRoot\heavy.ps1"; $code = Start-Heavy "$game\LuckyBreakCasino3D.exe" $(if ($Net) { $many } else { $a }) $Minutes
Get-Content $(if ($Net) { $logs } else { $log }) | Select-String '^SHOT|^SOAK|^TESTRUN|^FAILED|Exception|Station .* failed|Model missing|not there' | ForEach-Object Line | Group-Object | ForEach-Object { if ($_.Count -gt 1) { "$($_.Name)  (x$($_.Count))" } else { $_.Name } } | Select-Object -First 50
if ($Shots) { "pictures in $mine\shots" }
"log: $log"
exit $code
