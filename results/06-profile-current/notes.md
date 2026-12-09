# 06 – Profile of the current best revision (E2, commit a3a48cf, net11)

Binary: `artifacts\e2-keywords-net11-v2\secretscan.exe` (published from the tree committed as a3a48cf).
Runtime: Microsoft.NETCore.App 11.0.1, framework-dependent, win-x64, Workstation concurrent GC (default).

## Reproduction
```
$t="$env:USERPROFILE\.dotnet\tools\dotnet-trace.exe"; $exe="$PWD\artifacts\e2-keywords-net11-v2\secretscan.exe"
& $t collect --format Speedscope -o results\06-profile-current\cur-real.nettrace  -- $exe corpus/runtime/src/libraries
& $t collect --format Speedscope -o results\06-profile-current\cur-synth.nettrace -- $exe corpus/synthetic
& $t collect --profile gc-verbose -o results\06-profile-current\cur-real-gcverbose.nettrace -- $exe corpus/runtime/src/libraries
& "$env:USERPROFILE\.dotnet\tools\dotnet-counters.exe" collect --counters System.Runtime --refresh-interval 1 --format csv -o results\06-profile-current\cur-real-counters.csv -- $exe corpus/runtime/src/libraries
bench\scripts\speedscope-top.ps1 results\06-profile-current\cur-real.speedscope.json 25 -CpuOnly
bench\scripts\gc-summary.ps1 results\06-profile-current\cur-real-gcverbose.nettrace
artifacts\benchrunner\BenchRunner.exe bench\plans\06-startup-floor.json results\06-profile-current\startup-floor
```
Default dotnet-trace profile = `dotnet-common` + `dotnet-sampled-thread-time` (~100 Hz stack samples of
managed threads). This is *sampled thread time*, not true CPU: the `CPU_TIME` pseudo-frame includes
threads blocked inside P/Invokes (e.g. CreateFile), so percentages below are shares of sampled
managed-thread time across all 16 workers. True CPU comes from BenchRunner (user/kernel per run).

## Hotspots (sampled thread time, `-CpuOnly`, exclusive)
Real (7616 ms over 18 threads): CreateFilePrivate 62.3%, ReadFile 11.5%, CloseHandle 9.7%,
Buffer.BulkMoveWithWriteBarrier 4.0%, GetFileInformationByHandleEx 2.1%, PathHelper.GetFullPathName 1.3%,
SearchValues keyword search (SingleStringSearchValuesPackedThreeChars + Teddy) ≈2.6% total,
FileSystemEnumerator ≈1.6%, SetThreadErrorMode 0.85%, UTF-8 decode (WidenAsciiToUtf16 + CreateStringFromEncoding
+ TranscodeToUtf16) ≈1.2%, Regex.ScanInternal 0.23% (all regex frames < 1%), Detector.Detect 0.19%.
Inclusive: File.ReadAllBytes 87.9% (OpenHandle 64.3%).
Synth (1747 ms): CreateFilePrivate 34.6%, ArraySortHelper.PickPivotAndPartition 15.3% (artifact, see below),
BulkMoveWithWriteBarrier 11.3%, ReadFile 9.7%, CloseHandle 6.9%, directory enumeration ≈7.2%,
GetFileInformationByHandleEx 2.9%, Detector.Detect 1.6%, Regex < 1.5%.

User vs kernel CPU (BenchRunner, results/05b, e2 medians): real user 1343.8 ms vs kernel 3125.0 ms (kernel ≈70%);
synth user 453.1 vs kernel 468.8 ms.

## DestroyScout.Finalize anomaly – verdict: export artifact, not real CPU
In `results/02-profile/base-real.speedscope.json` the `.NET Finalizer Thread` profile contains exactly ONE
stack sample (`GC.RunFinalizers > DynamicResolver+DestroyScout.Finalize > CPU_TIME`) opened at 560.6 ms and
closed at 4606.8 ms (end of the profile). The speedscope "evented" format holds the last sample's stack
open until the next sample; the finalizer thread was never sampled again (idle in a native wait), so
4046 ms of nothing was attributed to that frame (59.6% of the CPU-only total). The finaliser itself is
real (DestroyScout cleans up DynamicMethods emitted by RegexOptions.Compiled) but it cost ~one sample.
The same artifact explains synth `PickPivotAndPartition` 15.3% here: one main-thread sample at 29.9 ms
followed by a 266.7 ms gap without samples during startup. The current real trace has no finalizer samples.

## Allocations / GC (gc-verbose trace, real corpus; traced run, so pauses include tracing overhead)
GCs: gen0=50, gen1=20, gen2=20. GC pause (SuspendEE→RestartEE) total 91.5 ms, max 7.7 ms.
Max LOH size after a GC 137.9 MB; max gen2 15.2 MB. Counters snapshot at end: LOH 89.5 MB, gen2 15.4 MB,
committed 121.8 MB, working set 164.2 MB (process lives ~1.1 s, so rate counters produced no interval).
AllocationTick-sampled allocations: 1042.5 MB total for 328,242,058 bytes scanned → ≈3.3 bytes allocated
per byte scanned (≈3.3 GB per scanned GB). Small 567.4 MB / Large (LOH) 475.1 MB.
By type: String 648.9 MB (347.4 large + 301.5 small) = the decoded UTF-16 copy (2 bytes/char);
Byte[] 308.0 MB (125.9 large + 182.1 small) = File.ReadAllBytes; everything else ≲ 80 MB (tick sampling
attributes each ~100 KB bucket to the object that crossed it, so small types are noisy).
Comparison with baseline (results/02, counters): ~1.25–1.3 GB allocated, 76 gen0 + 34 gen2 GCs; E2 removed the
per-file lower-cased string.

## Startup floor (BenchRunner, 9 runs, startup-floor/)
| variant | wall median [min–max] | CPU |
|---|---|---|
| cur --help | 305.6 [286.6–367.2] | 62.5 |
| cur corpus/empty | 318.4 [299.6–402.3] | 78.1 |
| dotnet.exe secretscan.dll --help | 265.8 [244.3–347.9] | 46.9 |
| cmd.exe /c exit 0 (process-launch floor) | 19.0 [17.8–27.5] | 15.6 |
`--help` executes no scanning code yet costs ~300 ms wall with ~60 ms CPU: ~240 ms is non-CPU wait during
runtime/host startup on this machine (not app code; cause not determined – possibly security scanning of
loaded images [HYPOTHESIS]). App initialisation (rules + regex compile) adds only ~13 ms wall over `--help`.

## Conclusions
1. The scan is dominated by per-file OS work: CreateFile/ReadFile/CloseHandle ≈ 84% of sampled worker time
   on the real corpus and kernel CPU ≈ 70% of process CPU. The app cannot avoid one open/read/close per file.
2. Regex matching is < 1% (real) – regex source generation / regex engine changes cannot move the total.
3. Remaining app-controlled cost is allocation: ≈1 GB per run (3.3 B/B), ~475 MB on the LOH, 20 gen2 GCs,
   ~91 ms of traced stop-the-world pauses during a ~1.1 s scan. → E3 candidate (pooled buffers, no per-file
   byte[]/string).
