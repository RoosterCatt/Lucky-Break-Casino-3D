# Lucky Break Casino 3D

A walkable 3D casino with play money: blackjack, roulette, craps, baccarat, poker, slots, keno, bingo and more. Play as a guest, alone or with friends, or own the house. The house has its own rules about people who win too much.

There is no real money in this game, and no way to pay or win any.

## Play
Download the newest version under Releases.

- **Windows:** unpack the zip and start `LuckyBreakCasino3D.exe`.
- **Linux:** `tar -xzf` the archive and start `./LuckyBreakCasino3D.x86_64`.

Your saved games are in the folder `Saves` beside the program. Friends play together over a local network or a tool like Hamachi; everybody needs the same version.

## Build it yourself
You need Windows, [Unity 6000.3.22f1](https://unity.com/releases/editor/archive), the .NET 10 SDK and PowerShell 7.

1. If Unity is not in its usual place, write the full path of `Unity.exe` into `tools\unity_path.txt`.
2. `pwsh tools\rules.ps1` builds the rule libraries.
3. `pwsh tools\unity.ps1 setup` copies models, pictures and sounds into the Unity project and sets it up.
4. `pwsh tools\unity.ps1 build C:\some\folder` builds the game. With `-Linux` it builds the Linux version (needs the Unity module "Linux Build Support (Mono)").

Tests of the rules: `dotnet test tests\Casino.Mob.Tests`, `tests\Casino.Net.Tests`, `tests\Casino.Manager.Tests`.

## What is where
- `src` the rules as plain C#: games, house, mob, playing together
- `unity` the Unity project
- `assets` models, pictures and sounds
- `tests` tests of the rules

Credits: [CREDITS.md](CREDITS.md)
