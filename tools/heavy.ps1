# At most TWO heavy programs at a time, and the second one only when there is plenty of room (User, 2026-12-27: "You can run multiple heavy if needed but
# track the PC stats closely to prevent crashes"). On 2026-12-24 a bake, a build and four test games ran together and the whole computer froze.
# Everything that uses the graphics card or much memory must be started through this file.
#   - Unity, Blender and speed measurements (peek.ps1, watch.ps1, -HeavyAlone) always run alone.
#   - The program that started second stops itself first: when memory gets short, the graphics card gets hot or full, or the user opens a game.
#   - Every run writes a line with the lowest and highest values into artifacts\heavy_log.txt.
#   as a command:  tools\heavy.ps1 -HeavyExe "E:\...\blender.exe" -HeavyArguments "-b file.blend -P script.py" [-HeavyMinutes 20] [-HeavyAlone] [-HeavyWhat "Measuring the bar"]
#   -HeavyWhat: a few plain words for the queue page of the handoff app; $env:LBC_HEAVY_WHAT does the same for quick.ps1, unity.ps1 and peek.ps1
#   (from bash or with arguments that start with -: write -HeavyArguments:"-b ..." with a colon)
#   in a script:   . "$PSScriptRoot\heavy.ps1"; $code = Start-Heavy $exe $arguments $minutes
param([string]$HeavyExe = '', [string]$HeavyArguments = '', [double]$HeavyMinutes = 20, [switch]$HeavyAlone, [string]$HeavyWhat = '') # long names: loading this file must not overwrite variables of the caller
$script:HeavyLock = if ($env:LBC_HEAVY_LOCK) { $env:LBC_HEAVY_LOCK } else { 'lbc3d-heavy' } # another name only to test this file itself
$script:HeavyLog = "$(Split-Path $PSScriptRoot)\artifacts\heavy_log.txt"
$script:HeavyQueue = "$(Split-Path $PSScriptRoot)\artifacts\heavy_queue" + $(if ($env:LBC_HEAVY_LOCK) { "_$($env:LBC_HEAVY_LOCK)" }) # one small file for everybody who waits: time and process number
function Get-HeavyFirst { # the oldest ticket whose program still lives
    foreach ($t in [IO.Directory]::GetFiles($script:HeavyQueue) | ForEach-Object { [IO.Path]::GetFileName($_) } | Sort-Object) {
        if (Get-Process -Id ([int]($t -split '[-.]')[1]) -ErrorAction SilentlyContinue) { return $t }; Remove-Item -LiteralPath "$($script:HeavyQueue)\$t" -Force -Confirm:$false -ErrorAction SilentlyContinue }
    return ''
}
function Get-HeavyUser {
    if (Get-Process LuckyBreakCasino3D -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*\Casino3D\play\*' }) { return 'the user is playing' }
    if (Get-Process 'WizardsDuel 3D test', 'WizardsDuel-*', 'WizardsDuel' -ErrorAction SilentlyContinue) { return 'the user is playing WizardsDuel' } # agreed in the Active Chat, 2026-12-25
    return ''
}
function Get-HeavyStats { # GB free: memory, memory with page file, graphics card; degrees of the graphics card
    $o = Get-CimInstance Win32_OperatingSystem; $gpu = 99.0; $hot = 0
    try { $v = ((nvidia-smi --query-gpu=memory.free,temperature.gpu --format=csv,noheader,nounits) | Select-Object -First 1) -split ','; $gpu = [double]$v[0] / 1024; $hot = [int]$v[1] } catch { }
    return [pscustomobject]@{ Ram = $o.FreePhysicalMemory / 1MB; Commit = $o.FreeVirtualMemory / 1MB; Gpu = $gpu; Hot = $hot }
}
function Test-Room([bool]$beside = $false, [int]$copies = 1) {
    $why = Get-HeavyUser; if ($why) { return $why }
    $s = Get-HeavyStats; $ram = 3.0; $commit = 5.0; $gpu = 2.5; $hot = 200
    if ($beside) { $ram = 5.5 + ($copies - 1); $commit = 8.0 + 2 * ($copies - 1); $gpu = 4.0 + ($copies - 1); $hot = 78 }
    if ($s.Ram -lt $ram -or $s.Commit -lt $commit -or $s.Gpu -lt $gpu -or $s.Hot -gt $hot) { return ('memory {0:n1} GB, with page file {1:n1} GB, graphics card {2:n1} GB free, {3} degrees' -f $s.Ram, $s.Commit, $s.Gpu, $s.Hot) }
    return ''
}
function Wait-Heavy([Threading.Mutex[]]$locks, [int]$ms) { # number of the lock that was free, -1 = none
    try { $n = [Threading.WaitHandle]::WaitAny($locks, $ms) } catch [Threading.AbandonedMutexException] { $n = $(if ($null -ne $_.Exception.MutexIndex) { $_.Exception.MutexIndex } else { $_.Exception.InnerException.MutexIndex }) } catch { if ($_.Exception.InnerException -is [Threading.AbandonedMutexException]) { $n = $_.Exception.InnerException.MutexIndex } else { throw } }
    if ($n -eq [Threading.WaitHandle]::WaitTimeout) { return -1 }; return $n
}
# several argument strings = several copies of the same program at the same time, inside one lock (a host and the friends of a net game)
function Start-Heavy([string]$file, [string[]]$arguments, [double]$minutes, [switch]$Alone) {
    $want = "$(Split-Path $PSScriptRoot)\artifacts\watch\wanted.txt"; while ((Test-Path $want) -and ((Get-Date) - (Get-Item $want).LastWriteTime).TotalMinutes -lt 2) { Start-Sleep 3 } # the user watches or waits to watch (tools\watch.ps1): new tests stand back
    $one = New-Object Threading.Mutex($false, $script:HeavyLock); $two = New-Object Threading.Mutex($false, "$($script:HeavyLock)-2"); $gate = New-Object Threading.Mutex($false, "$($script:HeavyLock)-start")
    $mine = @(); $gated = $false; $more = @(); $beside = $false; $big = $Alone -or $file -match '(?i)(^|[\\/])(unity|blender)\.exe$'; $copies = [Math]::Max(1, @($arguments).Count); $until = [DateTime]::Now.AddHours(12)
    [void][IO.Directory]::CreateDirectory($script:HeavyQueue); $ticket = '{0:D19}-{1}.txt' -f $(if ($env:LBC_HEAVY_PLACE) { [long]$env:LBC_HEAVY_PLACE } else { [DateTime]::UtcNow.Ticks }), $PID; <# LBC_HEAVY_PLACE: a job that has to be repeated keeps the place it had, only when nobody in the line minds #> $card = [ordered]@{ program = [IO.Path]::GetFileName($file); copies = $copies; minutes = $minutes; alone = [bool]$big; what = $(if ($HeavyWhat) { $HeavyWhat } elseif ($env:LBC_HEAVY_WHAT) { $env:LBC_HEAVY_WHAT } elseif ("$arguments" -match '([^\\/"'']+\.(py|ps1|sh|cmd|dll|slnx|csproj))\b') { $Matches[1] } else { '' }); session = "$env:CLAUDE_CODE_SESSION_ID" }; $running = "$($script:HeavyQueue)\running"
    [IO.File]::WriteAllText("$($script:HeavyQueue)\$ticket", ($card | ConvertTo-Json -Compress))
    try {
        while ($true) { # the oldest living ticket is next; then a place, then room in it. Whoever finds no room beside another program gives the place back, but stays first in line
            if ([DateTime]::Now -gt $until) { throw 'waited 12 hours for the other heavy programs' }
            if ((Get-HeavyFirst) -ne $ticket) { Start-Sleep 3; continue }
            if ($big) { $mine = @(); foreach ($m in $one, $two) { if ((Wait-Heavy @($m) 0) -ge 0) { $mine += $m } }; $beside = $false; if ($mine.Count -lt 2) { foreach ($m in $mine) { $m.ReleaseMutex() }; $mine = @(); Start-Sleep 3; continue } }
            else {
                $n = Wait-Heavy @($one, $two) 0; if ($n -lt 0) { Start-Sleep 3; continue }; $got = @($one, $two)[$n]; $other = @($one, $two)[1 - $n]; $mine = @($got)
                $beside = (Wait-Heavy @($other) 0) -lt 0; if (-not $beside) { $other.ReleaseMutex() }
            }
            if ((Wait-Heavy @($gate) 60000) -lt 0) { foreach ($m in $mine) { $m.ReleaseMutex() }; $mine = @(); Start-Sleep 5; continue }; $gated = $true # one start at a time, each may take its memory first
            if (-not $beside) { break }
            if (-not (Test-Room $true $copies)) { break }
            $gate.ReleaseMutex(); $gated = $false; foreach ($m in $mine) { $m.ReleaseMutex() }; $mine = @(); Start-Sleep 4
        }
        Remove-Item -LiteralPath "$($script:HeavyQueue)\$ticket" -Force -Confirm:$false -ErrorAction SilentlyContinue
        if (-not $beside) { for ($i = 0; ($why = Test-Room); $i++) { if ($why -like 'the user*' -and $i -gt 1) { $i = 1 } <# as long as they like #>; if ($i -ge 3600) { <# five hours: a game of the user may hold the memory for a whole evening #> throw "not enough room to start safely: $why" }; if ($i -eq 0) { Write-Host "waiting for free memory: $why" }; Start-Sleep 5 } }
        $first = if ($arguments) { $arguments[0] } else { '' }; $began = [DateTime]::Now
        $p = Start-Process $file -ArgumentList $first -PassThru -WindowStyle Hidden; $null = $p.Handle
        foreach ($a in @($arguments | Select-Object -Skip 1)) { Start-Sleep 1; $q = Start-Process $file -ArgumentList $a -PassThru -WindowStyle Hidden; $null = $q.Handle; try { $q.PriorityClass = 'BelowNormal' } catch { }; $more += $q }
        try { $p.PriorityClass = 'BelowNormal' } catch { }
        try { $card.pid = $PID; $card.utc = [DateTime]::UtcNow.ToString('o'); [void][IO.Directory]::CreateDirectory($running); [IO.File]::WriteAllText("$running\$ticket", ($card | ConvertTo-Json -Compress)) } catch { } # only for the queue page: it must never stop a run
        $end = $began.AddMinutes($minutes); $low = 0; $least = Get-HeavyStats; $stop = ''; $code = 0
        while (-not $p.WaitForExit(2000)) {
            if ($gated -and ([DateTime]::Now - $began).TotalSeconds -gt 45) { $gate.ReleaseMutex(); $gated = $false }
            if ([DateTime]::Now -gt $end) { $stop = "TIMEOUT after $minutes minutes, stopped"; $code = 124; break }
            $s = Get-HeavyStats; $least.Ram = [Math]::Min($least.Ram, $s.Ram); $least.Commit = [Math]::Min($least.Commit, $s.Commit); $least.Gpu = [Math]::Min($least.Gpu, $s.Gpu); $least.Hot = [Math]::Max($least.Hot, $s.Hot)
            # other programs may grow while ours runs: give way before the computer runs out of memory (three looks in a row); the second program gives way much earlier
            if ($s.Ram -lt 0.8 -or $s.Commit -lt 2 -or $s.Hot -ge 88 -or $beside -and ($s.Ram -lt 1.8 -or $s.Commit -lt 3 -or $s.Gpu -lt 0.8 -or $s.Hot -ge 83)) { $low++ } else { $low = 0 }
            # a program that runs away fills the memory within seconds: one look is enough then (floors:limits, 2026-12-28, 5.7 to 0.1 GB)
            $own = 0; foreach ($q in @($p) + $more) { try { $q.Refresh(); $own = [Math]::Max($own, $q.PrivateMemorySize64 / 1GB) } catch { } }
            if ($s.Ram -lt 0.5 -or $s.Commit -lt 1.2) { $low = 3 }
            if ($own -gt 7 -and $p.ProcessName -like 'LuckyBreak*') { $stop = 'STOPPED: RUNAWAY, one copy of the game took {0:n1} GB (normal is under 4). Do not put it in again before the cause is found' -f $own; $code = 126; break }
            if ($low -ge 3) { $stop = 'STOPPED: the computer was running out of memory' + $(if ($s.Hot -ge 83) { ' or the graphics card was too hot' }) + $(if ($beside) { ' (second program, put it in again)' }); $code = 125; break }
            if ($beside -and (Get-HeavyUser)) { $stop = 'STOPPED: the user opened a game (second program, put it in again)'; $code = 125; break }
        }
        if ($stop) { $p.Kill($true); [void]$p.WaitForExit(10000); Write-Host $stop }
        else { $code = $p.ExitCode; foreach ($q in $more) { if (-not $q.WaitForExit(60000)) { Write-Host 'the second program did not end by itself'; $code = 124 } elseif ($q.ExitCode -ne 0) { $code = $q.ExitCode } } }
        try { Add-Content $script:HeavyLog ('{0:yyyy-MM-dd HH:mm} to {1:HH:mm}  {2,-22} x{3} {4}  lowest memory {5:n1} GB, with page file {6:n1}, graphics card {7:n1}; highest {8} degrees; code {9} {10}' -f $began, [DateTime]::Now, [IO.Path]::GetFileName($file), $copies, $(if ($beside) { 'beside' } elseif ($big) { 'alone ' } else { 'first ' }), $least.Ram, $least.Commit, $least.Gpu, $least.Hot, $code, $stop) } catch { }
        return $code
    } finally {
        Remove-Item -LiteralPath "$($script:HeavyQueue)\$ticket", "$running\$ticket" -Force -Confirm:$false -ErrorAction SilentlyContinue
        foreach ($q in $more) { if (-not $q.HasExited) { $q.Kill($true); [void]$q.WaitForExit(10000) } }
        if ($gated) { $gate.ReleaseMutex() }; foreach ($m in $mine) { $m.ReleaseMutex() }; $one.Dispose(); $two.Dispose(); $gate.Dispose()
    }
}
if ($HeavyExe) { exit (Start-Heavy $HeavyExe $HeavyArguments $HeavyMinutes -Alone:$HeavyAlone) }
