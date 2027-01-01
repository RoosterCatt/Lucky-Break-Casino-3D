# Packs the finished game for GitHub into artifacts\dist, without saved games and without the way to the 2D game on this PC.
#   tools\package.ps1 3D-6              Windows from play\        ->  LuckyBreakCasino3D-3D-6-windows.zip
#   tools\package.ps1 3D-6 -Folder artifacts\play_new     the same from tools\release.ps1 -Prepare
#   tools\package.ps1 3D-6 -Linux       from artifacts\linux      ->  LuckyBreakCasino3D-3D-6-linux.tar.gz
param([Parameter(Mandatory)][string]$Version, [switch]$Linux, [string]$Folder = '')
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $from = if ($Linux) { "$root\artifacts\linux" } elseif ($Folder) { (Resolve-Path -LiteralPath $Folder).Path } else { "$root\play" }; $name = "LuckyBreakCasino3D-$Version-$(if ($Linux) { 'linux.tar.gz' } else { 'windows.zip' })"
# the build must be this version, and its rules the newest ones
$managed = "$from\LuckyBreakCasino3D_Data\Managed"; if (-not [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes("$managed\Assembly-CSharp.dll")).Contains("$($Version -replace '(.)', "`$1`0")")) { throw "$from is not version $Version" }
foreach ($d in Get-ChildItem "$root\unity\Assets\Plugins\Rules\*.dll") { if ((Get-FileHash $d).Hash -ne (Get-FileHash "$managed\$($d.Name)").Hash) { throw "$from has other rules: $($d.Name)" } }
$to = "$root\artifacts\dist"; New-Item -ItemType Directory -Force $to | Out-Null
# the notes that go into the download: how to start, credits, licences
$extra = "$to\extra-$(if ($Linux) { 'linux' } else { 'windows' })"; New-Item -ItemType Directory -Force "$extra\licences" | Out-Null; $u = "$root\unity\Assets"
$text = [IO.File]::ReadAllText("$root\CREDITS.md").Replace('assets/audio/SOURCES.md', 'licences/sounds.md').Replace('unity/Assets/Resources/fonts/', 'licences/').Replace('assets/licences/', 'licences/').Replace('unity/Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt', 'licences/LiberationSans-OFL.txt').Replace('unity/Assets/TextMesh%20Pro/Sprites/EmojiOne%20Attribution.txt', 'licences/EmojiOne-Attribution.txt')
[IO.File]::WriteAllText("$extra\CREDITS.md", $text); Copy-Item "$root\assets\audio\SOURCES.md" "$extra\licences\sounds.md" -Force; Copy-Item "$u\Resources\fonts\Lato-OFL.txt", "$u\Resources\fonts\DejaVu-LICENSE.txt" "$extra\licences" -Force
Copy-Item "$u\TextMesh Pro\Fonts\LiberationSans - OFL.txt" "$extra\licences\LiberationSans-OFL.txt" -Force; Copy-Item "$u\TextMesh Pro\Sprites\EmojiOne Attribution.txt" "$extra\licences\EmojiOne-Attribution.txt" -Force; Copy-Item "$root\assets\licences\*.txt" "$extra\licences" -Force
$start = if ($Linux) { "Start (64 bit, glibc 2.35 or newer: Ubuntu 22.04, Mint 21, Debian 12 and later), in a terminal in this folder:`n    ./LuckyBreakCasino3D.x86_64`nIf it does not start or looks wrong, try:`n    ./LuckyBreakCasino3D.x86_64 -force-glcore" } else { "Start: LuckyBreakCasino3D.exe`nUnpack the whole zip first. Windows may warn about an unknown program: More info, then Run anyway." }
$note = "Lucky Break Casino 3D, version $Version`nPlay money only.`n`n$start`n`nYour saved games are in the folder Saves beside the program. For a new version, copy that folder over.`nPlaying with friends: local network or a tool like Hamachi. Everybody needs version $Version; Windows and Linux play together.`n`nhttps://github.com/RoosterCatt/Lucky-Break-Casino-3D`n"
[IO.File]::WriteAllText("$extra\README.txt", $(if ($Linux) { $note } else { $note.Replace("`n", "`r`n") }))
$code = @'
import io, os, re, sys, tarfile, zipfile
src, out, extra = sys.argv[1:4]; top = 'LuckyBreakCasino3D'; n = 0; size = 0
def files():
    for r, d, fs in os.walk(src):
        rel = os.path.relpath(r, src).replace(os.sep, '/')
        if rel == '.': d[:] = [x for x in d if x not in ('Saves', 'Pictures') and 'DoNotShip' not in x]
        for f in fs:
            if rel == '.' and f == 'classic.txt': continue
            yield os.path.join(r, f), (f if rel == '.' else rel + '/' + f)
    for r, d, fs in os.walk(extra):
        for f in fs: yield os.path.join(r, f), os.path.relpath(os.path.join(r, f), extra).replace(os.sep, '/')
def clean(p): # the compiler writes the folder of this PC into the program file; same length, so nothing moves
    b = open(p, 'rb').read(); return re.sub(rb'[A-Za-z]:\\[^\0]{1,300}\\(Assembly-CSharp\.pdb)', lambda m: m.group(1).ljust(len(m.group(0)), b'\0'), b)
if out.endswith('.zip'):
    with zipfile.ZipFile(out + '.part', 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for p, a in files(): z.writestr(top + '/' + a, clean(p), zipfile.ZIP_DEFLATED, 6) if a.endswith('/Assembly-CSharp.dll') else z.write(p, top + '/' + a); n += 1; size += os.path.getsize(p)
else:
    def run(t): # programs must be startable on Linux; no names of this PC in the archive
        t.uid = t.gid = 0; t.uname = t.gname = ''; t.mode = 0o755 if t.name.endswith(('.x86_64', '.so')) else 0o644; return t
    with tarfile.open(out + '.part', 'w:gz', compresslevel=6) as z:
        for p, a in files():
            if a.endswith('/Assembly-CSharp.dll'): c = clean(p); i = run(z.gettarinfo(p, top + '/' + a)); i.size = len(c); z.addfile(i, io.BytesIO(c))
            else: z.add(p, top + '/' + a, filter=run)
            n += 1; size += os.path.getsize(p)
os.replace(out + '.part', out); print(f'{os.path.basename(out)}: {n} files, {size / 1048576:.0f} MB, packed {os.path.getsize(out) / 1048576:.0f} MB')
'@
$code | python - $from "$to\$name" $extra
if ($LASTEXITCODE -ne 0) { throw 'packing failed' }
