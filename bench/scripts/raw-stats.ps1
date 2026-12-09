param([Parameter(Mandatory)][string]$RawCsv)
# Per-variant median/min/max of every metric in a BenchRunner raw.csv (measured runs only, warmup excluded).
$rows = Import-Csv $RawCsv | Where-Object { $_.warmup -eq 'False' }
function Med([double[]]$v) { $s = $v | Sort-Object; $n = $s.Count; if ($n % 2) { $s[($n - 1) / 2] } else { ($s[$n / 2 - 1] + $s[$n / 2]) / 2 } }
$order = @(); foreach ($r in $rows) { if ($order -notcontains $r.variant) { $order += $r.variant } }
foreach ($name in $order) {
    $g = $rows | Where-Object variant -eq $name
    $o = [ordered]@{ variant = $name; n = $g.Count }
    foreach ($m in 'wall_ms', 'cpu_ms', 'user_ms', 'kernel_ms', 'peak_ws_mb') {
        $v = [double[]]($g | ForEach-Object { [double]$_.$m })
        $o[$m] = '{0:F1} [{1:F1}-{2:F1}]' -f (Med $v), ($v | Measure-Object -Minimum).Minimum, ($v | Measure-Object -Maximum).Maximum
    }
    $o.sha = (($g.stdout_sha256 | Sort-Object -Unique) | ForEach-Object { $_.Substring(0, 12) }) -join ','
    $o.exit = (($g.exit_code | Sort-Object -Unique)) -join ','
    [pscustomobject]$o
}
