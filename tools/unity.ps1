# Unity from the command line, without a window.
#   tools\unity.ps1 sync            copy changed models, pictures, sounds and rules into the Unity project
#   tools\unity.ps1 setup           sync, then compile and run ProjectSetup.Run
#   tools\unity.ps1 build [folder]  sync, then build the game (default: play\)
#   tools\unity.ps1 check           compile only
#   tools\unity.ps1 build [folder] -Linux    the same for Linux (needs the module "Linux Build Support (Mono)")
#   tools\unity.ps1 build <folder> -AsLinux  a Windows test build with the graphics of the Linux version (Vulkan, OpenGL); with LBC_AS_LINUX=1 it also takes the fonts
# Where Unity is: the path in tools\unity_path.txt (not in Git), else the usual place of Unity Hub.
param([string]$What = 'check', [string]$Out = '', [switch]$Linux, [switch]$AsLinux)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $unity = "$root\unity"; $exe = if (Test-Path "$PSScriptRoot\unity_path.txt") { [IO.File]::ReadAllText("$PSScriptRoot\unity_path.txt").Trim() } else { 'C:\Program Files\Unity\Hub\Editor\6000.3.22f1\Editor\Unity.exe' }
function Sync-Folder($from, $to, $filter) {
    New-Item -ItemType Directory -Force $to | Out-Null; $n = 0
    foreach ($f in Get-ChildItem $from -Filter $filter -File) {
        $t = Join-Path $to $f.Name; $old = Get-Item $t -ErrorAction SilentlyContinue
        if (-not $old -or $old.Length -ne $f.Length -or $old.LastWriteTimeUtc -ne $f.LastWriteTimeUtc) { Copy-Item $f.FullName $t -Force; $n++ }
    }
    "$n new in $(Split-Path $to -Leaf)"
}
if ($What -in 'sync', 'setup', 'build') {
    $res = "$unity\Assets\Resources"
    Sync-Folder "$root\assets\textures" "$res\textures" '*.png'; Sync-Folder "$root\assets\audio" "$res\audio" '*.ogg'; Sync-Folder "$root\assets\models" "$res\models" '*.c3dm'
    Sync-Folder "$root\assets" $res '*.json'
}
if ($What -eq 'sync') { return }
$log = "$root\artifacts\unity-$What.log"; New-Item -ItemType Directory -Force "$root\artifacts" | Out-Null
$a = "-batchmode -quit -projectPath `"$unity`" -logFile `"$log`""
if ($What -eq 'setup') { $a += ' -executeMethod ProjectSetup.Run' }
if ($What -eq 'build') { if (-not $Out) { $Out = "$root\play" }; $a += " -executeMethod ProjectSetup.Build -out `"$Out`""; if ($AsLinux) { $a += ' -asLinux' } }
$a += if ($Linux) { ' -buildTarget Linux64' } else { ' -buildTarget Win64' } # Unity remembers the last one, so always say it
. "$PSScriptRoot\heavy.ps1"; $code = Start-Heavy $exe $a $(if ($Linux) { 90 } else { 25 })
Get-Content $log | Select-String 'error CS|Shader error|^SETUP|^BUILD|Exception:|Picture missing|has no |Another Unity instance|Aborting' | ForEach-Object Line | Sort-Object -Unique | Select-Object -First 40
"$What finished with code $code"
exit $code
