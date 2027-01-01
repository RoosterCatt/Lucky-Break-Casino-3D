# The files with which the house listens to words (Vosk 0.3.45, Apache 2.0, see assets\licences). They are too big for GitHub, and the game builds and runs without them: then only the written chat is checked.
#   tools\words.ps1 -From "C:\Claude temp files\vosk_dl"     checks the three zips there and puts what is needed into the Unity project
#   tools\words.ps1 -Into "D:\...\game"                      adds them to a finished game for Windows, as hard links where that works (quick.ps1 does it by itself)
param([string]$From = '', [string]$Into = '')
$ErrorActionPreference = 'Stop'; $assets = "$(Split-Path $PSScriptRoot)\unity\Assets"; $libs = "$assets\Plugins\x86_64"; $words = "$assets\StreamingAssets\words"
$win = 'libvosk.dll', 'libstdc++-6.dll', 'libgcc_s_seh-1.dll', 'libwinpthread-1.dll'
if ($From) {
    $zips = @(
        @('vosk-win64-0.3.45', 'f1dcc9cca460630f81ea8f71794f69c80bed6556d2a4e6237b5785e1d2dff34b', $libs, $win),
        @('vosk-linux-x86_64-0.3.45', 'bbdc8ed85c43979f6443142889770ea95cbfbc56cffb5c5dcd73afa875c5fbb2', $libs, @('libvosk.so')),
        @('vosk-model-small-en-us-0.15', '30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498', $words, $null))
    foreach ($z in $zips) { $f = "$From\$($z[0]).zip"; if (-not (Test-Path -LiteralPath $f)) { throw "not there: $f" }; if ((Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ne $z[1]) { throw "this is another file than the one that was tested: $f" } }
    foreach ($z in $zips) {
        $zip = [IO.Compression.ZipFile]::OpenRead("$From\$($z[0]).zip")
        try { foreach ($e in $zip.Entries) {
            $n = $e.FullName.Substring($z[0].Length + 1); if (-not $e.Name -or $z[3] -and $n -notin $z[3]) { continue }
            $t = "$($z[2])\$($n.Replace('/', '\'))"; New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null; [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $t, $true)
        } } finally { $zip.Dispose() }
    }
    Copy-Item "$(Split-Path $PSScriptRoot)\assets\licences\*.txt" $words -Force
    # which library belongs to which system; the same numbers every time, so that Unity keeps what it knows
    foreach ($n in $win + 'libvosk.so') {
        $w = [int]($n -ne 'libvosk.so'); $id = [Convert]::ToHexString([Security.Cryptography.MD5]::HashData([Text.Encoding]::UTF8.GetBytes("lbc3d words $n"))).ToLowerInvariant()
        $m = "fileFormatVersion: 2`nguid: $id`nPluginImporter:`n  externalObjects: {}`n  serializedVersion: 2`n  iconMap: {}`n  executionOrder: {}`n  defineConstraints: []`n  isPreloaded: 0`n  isOverridable: 0`n  isExplicitlyReferenced: 0`n  validateReferences: 1`n  platformData:`n" +
            "  - first:`n      : Any`n    second:`n      enabled: 0`n      settings:`n        Exclude Editor: 1`n        Exclude Linux64: $w`n        Exclude OSXUniversal: 1`n        Exclude Win: 1`n        Exclude Win64: $(1 - $w)`n  - first:`n      Any: `n    second:`n      enabled: 0`n      settings: {}`n" +
            "  - first:`n      Editor: Editor`n    second:`n      enabled: 0`n      settings:`n        DefaultValueInitialized: true`n  - first:`n      Standalone: Linux64`n    second:`n      enabled: $(1 - $w)`n      settings:`n        CPU: x86_64`n  - first:`n      Standalone: Win64`n    second:`n      enabled: $w`n      settings:`n        CPU: x86_64`n  userData: `n  assetBundleName: `n  assetBundleVariant: `n"
        [IO.File]::WriteAllText("$libs\$n.meta", $m)
    }
    "words: libraries in $libs, model in $words"
}
if ($Into) {
    if (-not (Test-Path "$libs\libvosk.dll") -or -not (Test-Path "$words\am\final.mdl")) { 'words: no files here, the house will only read the written chat (tools\words.ps1 -From ...)'; return }
    $data = "$Into\LuckyBreakCasino3D_Data"; $all = @($win | ForEach-Object { , @("$libs\$_", "$data\Plugins\x86_64\$_") }) + @(Get-ChildItem $words -Recurse -File | Where-Object Extension -ne '.meta' | ForEach-Object { , @($_.FullName, "$data\StreamingAssets\words$($_.FullName.Substring($words.Length))") })
    foreach ($p in $all) {
        $s = Get-Item -LiteralPath $p[0]; $o = Get-Item -LiteralPath $p[1] -ErrorAction SilentlyContinue; if ($o -and $o.Length -eq $s.Length -and $o.LastWriteTimeUtc -eq $s.LastWriteTimeUtc) { continue }
        New-Item -ItemType Directory -Force (Split-Path $p[1]) | Out-Null; if ($o) { Remove-Item -LiteralPath $p[1] -Force -Confirm:$false }
        try { if ($s.Length -lt 1MB) { throw 'small' }; New-Item -ItemType HardLink -Path $p[1] -Target ([WildcardPattern]::Escape($p[0])) | Out-Null } catch { Copy-Item -LiteralPath $p[0] $p[1] -Force }
    }
}
