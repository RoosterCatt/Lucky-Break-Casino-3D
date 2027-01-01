# Puts the tested base build into play\ : the folder the user starts the game from.
# The player's money and casino are in play\Saves: they are carried over, and a copy goes to artifacts\saves_backup first.
#   tools\release.ps1 -Prepare   only makes artifacts\play_new, for packing; play\ stays as it is (friends need the same version as the one online)
param([switch]$Prepare)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $base = "$root\artifacts\base"; $play = "$root\play"
if (-not $Prepare -and (Get-Process LuckyBreakCasino3D -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$play\*" })) { throw 'The game is open. Close it first.' }
& pwsh -NoProfile -File "$PSScriptRoot\quick.ps1" -Me release | Out-Host; if ($LASTEXITCODE -ne 0) { throw 'does not compile' }
$new = "$root\artifacts\play_new"; if (Test-Path $new) { Remove-Item -LiteralPath $new -Recurse -Force -Confirm:$false }
Copy-Item $base $new -Recurse; Get-ChildItem $new -Directory -Filter '*DoNotShip*' | Remove-Item -Recurse -Force -Confirm:$false
Copy-Item "$root\artifacts\quick\release\bin\Assembly-CSharp.dll" "$new\LuckyBreakCasino3D_Data\Managed\" -Force
Copy-Item "$root\unity\Assets\Plugins\Rules\*.dll" "$new\LuckyBreakCasino3D_Data\Managed\" -Force
& "$PSScriptRoot\words.ps1" -Into $new # the files that listen to words; a base build may be older than they are
$classic = "$(Split-Path $root)\Casino\src\Casino.App\bin\Release\net10.0-windows\win-x64\publish\LuckyBreakCasino.exe"
if (-not (Test-Path $classic)) { throw "2D game not found: $classic" }; [IO.File]::WriteAllText("$new\classic.txt", $classic)
if ($Prepare) { "PREPARED $new"; exit 0 }
$old = "$root\artifacts\play_old"
if (Test-Path "$play\Saves") { $keep = "$root\artifacts\saves_backup\$(Get-Date -Format yyyyMMdd-HHmmss)"; New-Item -ItemType Directory -Force $keep | Out-Null; Copy-Item "$play\Saves" $keep -Recurse; Copy-Item "$play\Saves" "$new\Saves" -Recurse
    foreach ($s in Get-ChildItem "$play\Saves" -Recurse -File) { $n = "$new\Saves" + $s.FullName.Substring("$play\Saves".Length); if (-not (Test-Path $n) -or (Get-FileHash $n).Hash -ne (Get-FileHash $s.FullName).Hash) { throw "save not carried over: $n" } } }
if (Test-Path $old) { Remove-Item -LiteralPath $old -Recurse -Force -Confirm:$false }; if (Test-Path $play) { Move-Item $play $old }; Move-Item $new $play
$f = Get-ChildItem $play -Recurse -File; "RELEASED $play : $($f.Count) files, $([math]::Round(($f | Measure-Object Length -Sum).Sum / 1MB)) MB"