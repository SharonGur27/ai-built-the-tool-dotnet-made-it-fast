<#
.SYNOPSIS
  Renders presentation-assets\e3\e3-rejected-slide.png (1920x1080) from existing SecretScan evidence.
  Wall times are computed from the original BenchRunner raw.csv files (read-only).
  GC values are the gc-summary.ps1 outputs of the two existing gc-verbose traces (see e3-source-note.md).
#>
param([string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Get-WallStats([string]$csv, [string]$variant) {
    $w = @(Import-Csv $csv | Where-Object { $_.variant -eq $variant -and $_.warmup -eq 'False' } |
        ForEach-Object { [double]$_.wall_ms } | Sort-Object)
    if ($w.Count -ne 9) { throw "$csv/$variant has $($w.Count) measured runs, expected 9" }
    [pscustomobject]@{ Median = $w[4]; Min = $w[0]; Max = $w[-1]; N = $w.Count }
}
$s1 = Join-Path $Root 'results\06b-e3-pooled-buffers\raw.csv'
$s2 = Join-Path $Root 'results\06b-e3-pooled-buffers\session2\raw.csv'
$sessions = @(
    [pscustomobject]@{ Name = 'Session 1'; E2 = Get-WallStats $s1 'e2-net11-real'; E3 = Get-WallStats $s1 'e3-net11-real' },
    [pscustomobject]@{ Name = 'Session 2'; E2 = Get-WallStats $s2 'e2-net11-real'; E3 = Get-WallStats $s2 'e3-net11-real' })
# gc-summary.ps1 output, one gc-verbose traced run per variant (n=1), separate trace sessions.
$gc = @{ AllocE2 = 1042.5; AllocE3 = 263.6; PauseE2 = 91.5; PauseE3 = 27.8 }

$W = 1920; $H = 1080
$bmp = [System.Drawing.Bitmap]::new($W, $H)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'ClearTypeGridFit'
$g.Clear([System.Drawing.Color]::FromArgb(255, 255, 255))

function C([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }
function F([float]$size, [string]$style = 'Regular', [string]$family = 'Segoe UI') { [System.Drawing.Font]::new($family, $size, [System.Drawing.FontStyle]$style, [System.Drawing.GraphicsUnit]::Pixel) }
function B($c) { [System.Drawing.SolidBrush]::new($c) }
function T([string]$s, $font, $color, [float]$x, [float]$y, [string]$align = 'Near') {
    $sf = [System.Drawing.StringFormat]::new(); $sf.Alignment = $align
    $g.DrawString($s, $font, (B $color), $x, $y, $sf)
}
function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = [System.Drawing.Drawing2D.GraphicsPath]::new(); $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90); $p.CloseFigure(); $p
}

$ink = C '#1A202C'; $muted = C '#4A5568'; $faint = C '#718096'; $grid = C '#E2E8F0'
$cE2 = C '#2B6CB0'; $cE3 = C '#C05621'; $red = C '#C53030'

# Header
T '75% fewer allocations. Did it make the app faster?' (F 54 'Bold') $ink 60 34
T 'E3: pooled read/decode buffers (ArrayPool) + span-based Regex  ·  real corpus: dotnet/runtime src/libraries, 25,226 files, 328 MB' (F 20) $muted 62 108
$g.FillPath((B $red), (RoundRect 1500 34 360 64 10))
T 'E3: REJECTED' (F 34 'Bold') ([System.Drawing.Color]::White) 1680 41 'Center'
T 'Not part of the final optimized implementation' (F 18 'Italic') $red 1680 104 'Center'

# Legend
$g.FillRectangle((B $cE2), 62, 152, 22, 22); T 'E2 = final optimized build (kept, a3a48cf)' (F 21) $ink 92 149
$g.FillRectangle((B $cE3), 560, 152, 22, 22); T 'E3 = pooled buffers (rejected, branch commit 4575983)' (F 21) $ink 590 149

# MAIN panel
$px = 60; $py = 200; $pw = 1110; $ph = 690
$g.DrawPath([System.Drawing.Pen]::new($grid, 2), (RoundRect $px $py $pw $ph 14))
T 'MAIN EVIDENCE  ·  End-to-end wall time (ms), lower is better' (F 28 'Bold') $ink ($px + 28) ($py + 18)
T 'BenchRunner: 9 measured runs per variant, E2/E3 interleaved, warmup excluded. Bar = median, whisker = min–max.' (F 19) $muted ($px + 28) ($py + 58)

$ax = $px + 120; $ay = $py + 120; $aw = 950; $ah = 400; $ymax = 1400.0
function Y([double]$v) { $ay + $ah - ($v / $ymax) * $ah }
$axisFont = F 17; $gridPen = [System.Drawing.Pen]::new($grid, 1)
foreach ($t in 0, 200, 400, 600, 800, 1000, 1200, 1400) {
    $yy = Y $t; $g.DrawLine($gridPen, $ax, $yy, $ax + $aw, $yy)
    T ("{0:N0}" -f $t) $axisFont $faint ($ax - 12) ($yy - 11) 'Far'
}
$g.DrawLine([System.Drawing.Pen]::new($faint, 2), $ax, (Y 0), $ax + $aw, (Y 0))
$sfv = [System.Drawing.StringFormat]::new(); $sfv.Alignment = 'Center'
$g.TranslateTransform($px + 34, $ay + $ah / 2); $g.RotateTransform(-90)
$g.DrawString('Wall time (ms)', (F 18), (B $muted), 0, 0, $sfv); $g.ResetTransform()

$barW = 130; $groupW = $aw / 2
$whisk = [System.Drawing.Pen]::new($ink, 3)
for ($i = 0; $i -lt 2; $i++) {
    $s = $sessions[$i]; $gx = $ax + $i * $groupW + ($groupW - 2 * $barW - 50) / 2
    $k = 0
    foreach ($pair in @(@('E2', $s.E2, $cE2), @('E3', $s.E3, $cE3))) {
        $lab, $st, $col = $pair; $bx = $gx + $k * ($barW + 50)
        $g.FillRectangle((B $col), [float]$bx, [float](Y $st.Median), [float]$barW, [float]((Y 0) - (Y $st.Median)))
        $cx = $bx + $barW / 2
        $g.DrawLine($whisk, $cx, (Y $st.Max), $cx, (Y $st.Min))
        $g.DrawLine($whisk, $cx - 18, (Y $st.Max), $cx + 18, (Y $st.Max))
        $g.DrawLine($whisk, $cx - 18, (Y $st.Min), $cx + 18, (Y $st.Min))
        T ("{0:N1}" -f $st.Median) (F 24 'Bold') $ink $cx ((Y $st.Max) - 62) 'Center'
        T ("[{0:N1}–{1:N1}]" -f $st.Min, $st.Max) (F 16) $muted $cx ((Y $st.Max) - 32) 'Center'
        T $lab (F 22 'Bold') ([System.Drawing.Color]::White) $cx ((Y 0) - 40) 'Center'
        $k++
    }
    $d = ($s.E3.Median - $s.E2.Median) / $s.E2.Median * 100
    $mid = $ax + $i * $groupW + $groupW / 2
    T $s.Name (F 24 'Bold') $ink $mid ((Y 0) + 12) 'Center'
    T ("Median Δ {0:+0.0;−0.0}%  ·  ranges overlap" -f $d) (F 19) $muted $mid ((Y 0) + 46) 'Center'
}
$g.FillPath((B (C '#F7FAFC')), (RoundRect ($px + 28) ($py + 610) ($pw - 56) 56 8))
T 'Min–max ranges overlap in both sessions: no meaningful end-to-end speedup was established.' (F 22 'Bold') $ink ($px + $pw / 2) ($py + 624) 'Center'

# SECONDARY panel
$sx = 1210; $sy = 200; $sw = 650; $sh = 690
$g.FillPath((B (C '#F7FAFC')), (RoundRect $sx $sy $sw $sh 14))
$dash = [System.Drawing.Pen]::new((C '#A0AEC0'), 2); $dash.DashStyle = 'Dash'
$g.DrawPath($dash, (RoundRect $sx $sy $sw $sh 14))
T 'SECONDARY EVIDENCE  ·  GC diagnostics' (F 26 'Bold') $ink ($sx + 26) ($sy + 18)
$g.FillPath((B (C '#FFFAF0')), (RoundRect ($sx + 26) ($sy + 62) ($sw - 52) 112 8))
$g.DrawPath([System.Drawing.Pen]::new((C '#DD6B20'), 1.5), (RoundRect ($sx + 26) ($sy + 62) ($sw - 52) 112 8))
T 'One traced run per variant (n = 1)' (F 19 'Bold') (C '#7B341E') ($sx + 42) ($sy + 70)
T 'Captured in separate dotnet-trace gc-verbose sessions,' (F 17) (C '#7B341E') ($sx + 42) ($sy + 98)
T 'not during the wall-time sessions. No medians,' (F 17) (C '#7B341E') ($sx + 42) ($sy + 121)
T 'error bars or confidence intervals.' (F 17) (C '#7B341E') ($sx + 42) ($sy + 144)

function MiniBars([string]$title, [string]$unit, [double]$e2, [double]$e3, [float]$top) {
    T $title (F 21 'Bold') $ink ($sx + 26) $top
    $lx = $sx + 26; $bx0 = $sx + 90; $maxW = 380.0; $max = [math]::Max($e2, $e3)
    $rows = @(@('E2', $e2, $cE2), @('E3', $e3, $cE3))
    for ($r = 0; $r -lt 2; $r++) {
        $lab, $v, $col = $rows[$r]; $yy = $top + 40 + $r * 56
        T $lab (F 20 'Bold') $ink $lx ($yy + 6)
        $bw = [float]($v / $max * $maxW)
        $g.FillRectangle((B $col), [float]$bx0, [float]$yy, $bw, 40)
        T ("{0:N1} {1}" -f $v, $unit) (F 20 'Bold') $ink ($bx0 + $bw + 10) ($yy + 6)
    }
    T ("E3 vs E2: {0:+0.0;−0.0}%" -f (($e3 - $e2) / $e2 * 100)) (F 17) $muted ($sx + 26) ($top + 156)
}
MiniBars 'Sampled allocations (MB)' 'MB' $gc.AllocE2 $gc.AllocE3 ($sy + 196)
MiniBars 'GC pause total (ms)' 'ms' $gc.PauseE2 $gc.PauseE3 ($sy + 400)
T 'Allocations = sum of GCAllocationTick samples (estimate, not exact bytes).' (F 15) $faint ($sx + 26) ($sy + 618)
T 'Pause = SuspendEE→RestartEE, measured under tracing. Real corpus.' (F 15) $faint ($sx + 26) ($sy + 640)

# Takeaway
$g.FillPath((B $ink), (RoundRect 60 908 1800 70 12))
T 'Large memory/GC reductions, but no meaningful end-to-end speedup.' (F 32 'Bold') ([System.Drawing.Color]::White) 960 921 'Center'

# Footer
T 'Sources: results\06b-e3-pooled-buffers\raw.csv, \session2\raw.csv (wall) · results\06-profile-current\cur-real-gcverbose.nettrace (E2 GC) · results\06b-e3-pooled-buffers\e3-real-gcverbose.nettrace (E3 GC)' (F 15) $faint 60 996
T 'AMD Ryzen AI 7 PRO 350 (8C/16T) · Windows 11 · .NET 11.0.1 framework-dependent win-x64 · identical findings (stdout SHA-256) in every run · 201/201 tests on E3' (F 15) $faint 60 1020

$out = Join-Path $PSScriptRoot 'e3-rejected-slide.png'
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
$sessions | ForEach-Object { '{0}: E2 {1:N2} [{2:N2}-{3:N2}]  E3 {4:N2} [{5:N2}-{6:N2}]' -f $_.Name, $_.E2.Median, $_.E2.Min, $_.E2.Max, $_.E3.Median, $_.E3.Min, $_.E3.Max }
"wrote $out"
