# Builds the plain C# libraries for Unity and puts them into the Unity project.
#   tools\rules.ps1                 all of them      tools\rules.ps1 -Only Casino.Net     one of them, together with Casino.Core
param([string[]]$Only = @("Casino.Extra", "Casino.Manager", "Casino.Net", "Casino.Mob"))
$root = Split-Path $PSScriptRoot; $core = "$root\src\Casino.Core"; if (Test-Path "$PSScriptRoot\git_core.ps1") { & "$PSScriptRoot\git_core.ps1" }; $art = "$root\artifacts\rules"
# One rule differs from the 2D game (user, 2026-12-24): in Ultimate Hold'em a straight pays 4 to 1 on the Trips bet. Made fresh from the 2D source, which stays as it is.
$src = [IO.File]::ReadAllText((Resolve-Path "$core\Poker\UltimateHoldem.cs")); $at = $src.IndexOf('decimal TripsPayoutMultiple'); if ($at -lt 0) { throw 'TripsPayoutMultiple not found' }
$head = $src.Substring(0, $at); $tail = $src.Substring($at)
if ($tail -notmatch 'HandCategory\.Straight\s*=>') { $new = $tail -replace '(HandCategory\.Flush => 7m,)', "`$1`r`n            HandCategory.Straight => 4m,"; if ($new -eq $tail) { throw 'Trips pay table looks different, rule not added' }; $tail = $new }
New-Item -ItemType Directory -Force "$root\src\Casino.Core.Linked\Changed" | Out-Null; [IO.File]::WriteAllText("$root\src\Casino.Core.Linked\Changed\UltimateHoldem.cs", $head + $tail)
& "$PSScriptRoot\rules_shared.ps1"
$to = "$root\unity\Assets\Plugins\Rules"
foreach ($p in $Only) {
    if (-not (Test-Path "$root\src\$p\$p.csproj")) { "$p is not there yet"; continue }
    $out = dotnet build "$root\src\$p\$p.csproj" -c Release -f netstandard2.1 -v q --nologo --artifacts-path $art 2>&1
    if ($LASTEXITCODE -ne 0) { "$p DOES NOT COMPILE"; $out | Where-Object { $_ -match 'error' } | Sort-Object -Unique | Select-Object -First 20; exit 1 }
    foreach ($n in 'Casino.Core', $p) {
        $f = Get-ChildItem "$art\bin\$p" -Recurse -Filter "$n.dll" | Where-Object FullName -match 'netstandard' | Select-Object -First 1; if (-not $f) { continue }
        $t = "$to\$n.dll"; if (-not (Test-Path $t) -or (Get-FileHash $t).Hash -ne (Get-FileHash $f.FullName).Hash) { Copy-Item $f.FullName $t -Force; "$n updated" }
        if (-not (Test-Path "$t.meta")) { [IO.File]::WriteAllText("$t.meta", "fileFormatVersion: 2`nguid: $([Guid]::NewGuid().ToString('N'))`n") }
    }
}
