<#
.SYNOPSIS
  Summarize a dotnet-trace speedscope JSON: top frames by exclusive and inclusive time (all threads merged).
.EXAMPLE
  pwsh bench\scripts\speedscope-top.ps1 results\02-profile\base-real.speedscope.json 30
#>
param([Parameter(Mandatory)][string]$Path, [int]$Top = 30, [string]$Match = '', [switch]$CpuOnly)

$doc = Get-Content -Raw $Path | ConvertFrom-Json
$frames = @($doc.shared.frames | ForEach-Object { $_.name })
$cpuFrame = [array]::IndexOf($frames, 'CPU_TIME')
$excl = @{}; $incl = @{}; $total = 0.0
foreach ($prof in $doc.profiles) {
    if ($prof.type -ne 'evented') { continue }
    $stack = [System.Collections.Generic.List[int]]::new()
    $last = [double]$prof.startValue
    foreach ($ev in $prof.events) {
        $t = [double]$ev.at; $dt = $t - $last
        if ($stack.Count -gt 0 -and $dt -gt 0 -and (-not $CpuOnly -or $stack[$stack.Count - 1] -eq $cpuFrame)) {
            # exclusive = innermost real frame (skip CPU_TIME/UNMANAGED_CODE_TIME pseudo-frames)
            $leafIdx = $stack.Count - 1; if ($frames[$stack[$leafIdx]] -in 'CPU_TIME','UNMANAGED_CODE_TIME' -and $leafIdx -gt 0) { $leafIdx-- }
            $total += $dt
            $top1 = $stack[$leafIdx]
            $excl[$top1] = $excl[$top1] + $dt
            foreach ($fr in ($stack | Select-Object -Unique)) { $incl[$fr] = $incl[$fr] + $dt }
        }
        $last = $t
        if ($ev.type -eq 'O') { $stack.Add([int]$ev.frame) }
        else {
            while ($stack.Count -gt 0) {
                $p = $stack[$stack.Count - 1]; $stack.RemoveAt($stack.Count - 1)
                if ($p -eq [int]$ev.frame) { break }
            }
        }
    }
}
"total=$([math]::Round($total,1)) $($doc.profiles[0].unit) threads=$($doc.profiles.Count)"
foreach ($pair in @(@('exclusive', $excl), @('inclusive', $incl))) {
    "`n== $($pair[0]) =="
    $pair[1].GetEnumerator() | Where-Object { $frames[$_.Key] -like "*$Match*" } |
        Sort-Object Value -Descending | Select-Object -First $Top | ForEach-Object {
            $n = $frames[$_.Key]; if ($n.Length -gt 150) { $n = $n.Substring(0, 150) }
            '{0,6:N2}%  {1,9:N1}  {2}' -f (100 * $_.Value / $total), $_.Value, $n
        }
}

