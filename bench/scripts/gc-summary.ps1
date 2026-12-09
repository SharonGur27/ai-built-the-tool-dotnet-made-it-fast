param([Parameter(Mandatory)][string]$NetTrace, [int]$TopTypes = 12)
# Summarizes a dotnet-trace gc-verbose .nettrace: GC counts per generation, pause time, LOH size,
# and allocation-tick sampled allocations (by type and small/large kind). Uses the TraceEvent assembly
# that ships inside the locally installed dotnet-trace global tool (no download).
$store = Join-Path $env:USERPROFILE '.dotnet\tools\.store\dotnet-trace'
$te = Get-ChildItem $store -Recurse -Filter Microsoft.Diagnostics.Tracing.TraceEvent.dll | Select-Object -First 1
Add-Type -Path $te.FullName
$src = [Microsoft.Diagnostics.Tracing.EventPipeEventSource]::new((Resolve-Path $NetTrace).Path)
$state = [pscustomobject]@{ Gc = @{}; Ticks = 0; TickBytes = 0L; Kind = @{}; Types = @{}; MaxLoh = 0L; MaxGen2 = 0L; Suspend = $null; PauseMs = 0.0; MaxPauseMs = 0.0; FirstTs = $null; LastTs = $null }
$clr = $src.Clr
$clr.add_GCStart({ param($e) $k = "gen$($e.Depth)"; $state.Gc[$k] = 1 + [int]$state.Gc[$k] })
$clr.add_GCHeapStats({ param($e) if ($e.GenerationSize3 -gt $state.MaxLoh) { $state.MaxLoh = $e.GenerationSize3 }; if ($e.GenerationSize2 -gt $state.MaxGen2) { $state.MaxGen2 = $e.GenerationSize2 } })
$clr.add_GCSuspendEEStart({ param($e) $state.Suspend = $e.TimeStampRelativeMSec })
$clr.add_GCRestartEEStop({ param($e) if ($null -ne $state.Suspend) { $p = $e.TimeStampRelativeMSec - $state.Suspend; $state.PauseMs += $p; if ($p -gt $state.MaxPauseMs) { $state.MaxPauseMs = $p }; $state.Suspend = $null } })
$clr.add_GCAllocationTick({ param($e)
    $state.Ticks++; $amt = [long]$e.AllocationAmount64; $state.TickBytes += $amt
    $k = "$($e.AllocationKind)"; $state.Kind[$k] = $amt + [long]$state.Kind[$k]
    $t = "$($e.TypeName)|$k"; $state.Types[$t] = $amt + [long]$state.Types[$t] })
[void]$src.GetType().GetMethod('Process', [Type[]]@()).Invoke($src, $null)
"trace=$NetTrace"
"GCs: " + (($state.Gc.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ' ')
'GC pause (SuspendEE start -> RestartEE stop): total {0:N1} ms, max {1:N1} ms' -f $state.PauseMs, $state.MaxPauseMs
'Max LOH size after GC: {0:N1} MB; max gen2 size: {1:N1} MB' -f ($state.MaxLoh / 1MB), ($state.MaxGen2 / 1MB)
'Allocation ticks: {0}; sampled allocated bytes (sum of tick amounts) {1:N1} MB' -f $state.Ticks, ($state.TickBytes / 1MB)
$state.Kind.GetEnumerator() | ForEach-Object { '  kind {0}: {1:N1} MB' -f $_.Name, ($_.Value / 1MB) }
"Top types (tick-sampled):"
$state.Types.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First $TopTypes | ForEach-Object { '  {0,9:N1} MB  {1}' -f ($_.Value / 1MB), $_.Name }
