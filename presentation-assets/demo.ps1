<#
.SYNOPSIS
  2-3 minute live demo: Gitleaks vs SecretScan baseline vs optimized vs Native AOT on corpus/synthetic.
  Prints wall time, exit code, finding count and output SHA-256 for each tool. It checks every SecretScan
  output against the oracle corpus/synthetic-expected.txt and diffs Gitleaks vs SecretScan as
  (path, line, rule) tuples. It prints no secret values: SecretScan always redacts, Gitleaks runs with --redact,
  and its JSON is only read by the tuple diff.
.NOTES
  Live wall times are single runs and vary by 10-20 % between sessions on this machine. The slide numbers
  come from results/09-gitleaks/bench (9 interleaved runs). Never add --log-level debug/trace to Gitleaks here.
.EXAMPLE
  .\presentation-assets\demo.ps1
  .\presentation-assets\demo.ps1 -SkipGitleaks -OutDir $env:TEMP\secretscan-demo
#>
param(
    [string] $Root = (Split-Path $PSScriptRoot -Parent),
    [string] $OutDir = (Join-Path $env:TEMP 'secretscan-demo'),
    [string] $Gitleaks = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\Gitleaks.Gitleaks_Microsoft.Winget.Source_8wekyb3d8bbwe\gitleaks.exe",
    [switch] $SkipGitleaks
)
$ErrorActionPreference = 'Stop'
Set-Location $Root
New-Item -ItemType Directory -Force $OutDir | Out-Null
$corpus = 'corpus/synthetic'
$oracle = (Get-FileHash 'corpus/synthetic-expected.txt' -Algorithm SHA256).Hash

$variants = [ordered]@{
    'SecretScan baseline (JIT)'  = 'artifacts\baseline-net11\secretscan.exe'
    'SecretScan optimized (JIT)' = 'artifacts\final-net11-ec387c8\secretscan.exe'
    'SecretScan Native AOT'      = 'artifacts\aot-net11-26984eb\secretscan.exe'
}

function Invoke-Timed([string] $exe, [string[]] $argv, [string] $stdout) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & $exe @argv 1> $stdout 2> "$stdout.stderr.txt"
    $code = $LASTEXITCODE
    $sw.Stop()
    [pscustomobject]@{ WallMs = [math]::Round($sw.Elapsed.TotalMilliseconds); Exit = $code }
}

$rows = @()
if (-not $SkipGitleaks) {
    if (-not (Test-Path $Gitleaks)) { throw "gitleaks.exe not found at $Gitleaks (use -SkipGitleaks)" }
    $glJson = Join-Path $OutDir 'gitleaks.json'
    $r = Invoke-Timed $Gitleaks @('dir', $corpus, '--config', 'docs/gitleaks-equivalent.toml', '--max-decode-depth', '0',
        '--redact', '--no-banner', '--log-level', 'warn', '--report-format', 'json', '--report-path', $glJson) (Join-Path $OutDir 'gitleaks.stdout.txt')
    $n = @(Get-Content $glJson -Raw | ConvertFrom-Json).Count
    $rows += [pscustomobject]@{ Tool = 'Gitleaks 8.30.1'; 'Wall ms' = $r.WallMs; Exit = $r.Exit; Findings = $n; 'SHA-256 (12)' = '(order not deterministic)'; 'Matches oracle' = '-' }
}

$finalOut = $null
foreach ($name in $variants.Keys) {
    $out = Join-Path $OutDir (($name -replace '[^A-Za-z]', '') + '.stdout.txt')
    $r = Invoke-Timed $variants[$name] @($corpus) $out
    $hash = (Get-FileHash $out -Algorithm SHA256).Hash
    $rows += [pscustomobject]@{ Tool = $name; 'Wall ms' = $r.WallMs; Exit = $r.Exit; Findings = @(Get-Content $out).Count; 'SHA-256 (12)' = $hash.Substring(0, 12); 'Matches oracle' = ($hash -eq $oracle) }
    if ($name -like '*optimized*') { $finalOut = $out }
}

$rows | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
Write-Host "Oracle corpus/synthetic-expected.txt SHA-256: $($oracle.Substring(0, 12))  (exit code 1 = findings present, by design)"
Write-Host 'Sample redacted output (optimized):'
Get-Content $finalOut -TotalCount 3 | ForEach-Object { Write-Host "  $_" }

if (-not $SkipGitleaks) {
    Write-Host "`nGitleaks vs SecretScan optimized, (path, line, rule) tuples:"
    & (Join-Path $Root 'bench\scripts\gitleaks-diff.ps1') -SecretScanOut $finalOut -GitleaksJson $glJson | Format-List | Out-String | Write-Host
}
