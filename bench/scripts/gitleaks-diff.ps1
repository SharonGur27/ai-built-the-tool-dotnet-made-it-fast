<#
.SYNOPSIS
  Compares SecretScan findings with a redacted Gitleaks JSON report as (path, line, rule) tuples
  and, optionally, (path, line, rule, len, fp) when a secret-level TSV is provided.
  No secret values are read or written.
.EXAMPLE
  .\bench\scripts\gitleaks-diff.ps1 -SecretScanOut results\07-net10-vs-net11\net11-real.stdout.txt -GitleaksJson results\09-gitleaks\reports\real.redacted.json
#>
param(
    [Parameter(Mandatory)] [string] $SecretScanOut,
    [Parameter(Mandatory)] [string] $GitleaksJson
)

function Get-SecretScanTuples([string] $file) {
    foreach ($l in Get-Content $file) {
        if ($l -match '^(.*):(\d+): (\S+) \[REDACTED len=(\d+) fp=([0-9a-f]+)\]') {
            [pscustomobject]@{ Key = "$($matches[1].Replace('\','/'))|$($matches[2])|$($matches[3])"; Len = [int]$matches[4]; Fp = $matches[5] }
        }
    }
}

function Get-GitleaksTuples([string] $file) {
    $json = Get-Content $file -Raw | ConvertFrom-Json
    foreach ($f in @($json)) {
        if ($null -ne $f) { "$($f.File.Replace('\','/'))|$($f.StartLine)|$($f.RuleID)" }
    }
}

$ss = @(Get-SecretScanTuples $SecretScanOut)
$gl = @(Get-GitleaksTuples $GitleaksJson)
$ssKeys = @($ss | ForEach-Object Key)
$cmp = @(Compare-Object -ReferenceObject $ssKeys -DifferenceObject $gl)  # multiset-aware

[pscustomobject]@{
    SecretScan          = $ssKeys.Count
    SecretScanDistinct  = @($ssKeys | Sort-Object -Unique).Count
    Gitleaks            = $gl.Count
    GitleaksDistinct    = @($gl | Sort-Object -Unique).Count
    OnlySecretScan      = @($cmp | Where-Object SideIndicator -eq '<=').Count
    OnlyGitleaks        = @($cmp | Where-Object SideIndicator -eq '=>').Count
}
$cmp | ForEach-Object { "{0} {1}" -f $(if ($_.SideIndicator -eq '<=') { 'ONLY-SECRETSCAN' } else { 'ONLY-GITLEAKS' }), $_.InputObject }
