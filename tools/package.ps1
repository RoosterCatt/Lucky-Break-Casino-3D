# Packs the finished game for GitHub into artifacts\dist, without saved games and without the way to the 2D game on this PC.
#   tools\package.ps1 3D-6              Windows from play\        ->  LuckyBreakCasino3D-3D-6-windows.zip
#   tools\package.ps1 3D-6 -Linux       from artifacts\linux      ->  LuckyBreakCasino3D-3D-6-linux.tar.gz
param([Parameter(Mandatory)][string]$Version, [switch]$Linux)
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $from = if ($Linux) { "$root\artifacts\linux" } else { "$root\play" }; $name = "LuckyBreakCasino3D-$Version-$(if ($Linux) { 'linux.tar.gz' } else { 'windows.zip' })"
$to = "$root\artifacts\dist"; New-Item -ItemType Directory -Force $to | Out-Null
$code = @'
import io, os, re, sys, tarfile, zipfile
src, out, credits, fonts = sys.argv[1:5]; top = 'LuckyBreakCasino3D'; n = 0; size = 0 # fonts: the folder with their licences
def files():
    for r, d, fs in os.walk(src):
        rel = os.path.relpath(r, src).replace(os.sep, '/')
        if rel == '.': d[:] = [x for x in d if x not in ('Saves', 'Pictures') and 'DoNotShip' not in x]
        for f in fs:
            if rel == '.' and f == 'classic.txt': continue
            yield os.path.join(r, f), (f if rel == '.' else rel + '/' + f)
    yield credits, 'CREDITS.md'; yield fonts + '/Lato-OFL.txt', 'licences/Lato-OFL.txt'; yield fonts + '/DejaVu-LICENSE.txt', 'licences/DejaVu-LICENSE.txt'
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
$code | python - $from "$to\$name" "$root\CREDITS.md" "$root\unity\Assets\Resources\fonts"
if ($LASTEXITCODE -ne 0) { throw 'packing failed' }
