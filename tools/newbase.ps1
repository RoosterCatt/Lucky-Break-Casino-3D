# Setup and a fresh base build for quick.ps1; the old base stays in use until the new one is ready.
$root = Split-Path $PSScriptRoot; $a = "$root\artifacts"
& "$PSScriptRoot\rules.ps1"
function Step($what, $out) { for ($i = 0; $i -lt 4; $i++) { for ($k = 0; $k -lt 20; $k++) { & pwsh -NoProfile -File "$PSScriptRoot\quick.ps1" -Me newbase | Out-Null; if ($LASTEXITCODE -eq 0) { break }; Start-Sleep 5 }; & pwsh -NoProfile -File "$PSScriptRoot\unity.ps1" $what $out | Out-Host; if ($LASTEXITCODE -eq 0) { return $true } }; "$what FAILED" | Out-Host; return $false }
if (-not (Step 'setup' '')) { exit 1 }
if (-not (Step 'build' "$a\base_new")) { exit 1 }
if (Test-Path "$a\base_old") { Remove-Item -LiteralPath "$a\base_old" -Recurse -Force -Confirm:$false }
for ($i = 0; $i -lt 30; $i++) { try { if (Test-Path "$a\base") { Rename-Item "$a\base" base_old -ErrorAction Stop }; Rename-Item "$a\base_new" base -ErrorAction Stop; 'NEW BASE READY'; exit 0 } catch { Start-Sleep 2 } }
'SWAP FAILED'; exit 1