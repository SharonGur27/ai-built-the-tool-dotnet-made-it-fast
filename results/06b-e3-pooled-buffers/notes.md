# 06b – E3 pooled read/decode buffers + span-based detection – REJECTED (not worthwhile)

## Evidence that motivated it (results/06-profile-current)
After E1+E2 the real-corpus run allocated ≈1042.5 MB (tick-sampled; ≈3.3 B per scanned byte):
String 648.9 MB (decoded UTF-16 copy of every file) + Byte[] 308.0 MB (File.ReadAllBytes), 475 MB of it on
the LOH; 50/20/20 gen0/gen1/gen2 GCs and 91.5 ms of traced stop-the-world pause in a ~1.1 s scan.

## Change (single mechanism: no per-file content allocations)
- `FileContentReader.ReadPooled`: same open flags as File.ReadAllBytes on Windows (FileMode.Open, FileAccess.Read,
  FileShare.Read, FileOptions.SequentialScan; verified in dotnet/runtime main `File.ReadAllBytes`), reads into an
  `ArrayPool<byte>.Shared` buffer, same NUL sniff, decodes with the same UTF8Encoding into an `ArrayPool<char>`
  buffer (`GetChars`), unknown-length and non-seekable fallbacks.
- `Detector.Detect(ReadOnlySpan<char>, ...)` using `Regex.EnumerateMatches(ReadOnlySpan<char>)`; the string
  overload delegates to it. `Scanner.ScanOne` returns the char buffer to the pool after detection.
- Category: algorithmic/engineering change using framework APIs available since .NET 7 (Regex span APIs) and
  .NET Core (ArrayPool/RandomAccess .NET 6). Not a .NET 11 feature.

Hypothesis [HYPOTHESIS at the time]: removing ~75% of allocations removes most gen2/LOH GCs and their pauses,
so wall time on the parallel scan drops by up to the GC pause share (~5–8%).

## Correctness
`dotnet test SecretScan.slnx -c Release` → 201/201 passed (tests.txt; +10 new `PooledReaderTests`: empty, BOM,
BOM-only, invalid/truncated UTF-8, binary, NUL after sniff window, >LOH multi-byte file, missing file exception
type+message, span slice of a longer buffer). Stdout SHA identical in every run (real 647994b5ee74, synth
ed2c7941b116); synthetic stdout byte-identical to `corpus/synthetic-expected.txt`.

## Allocation/GC effect (gc-verbose trace, real corpus, `e3-real-gcverbose.nettrace`; compare results/06)
| | E2 (06) | E3 |
|---|---|---|
| tick-sampled allocations | 1042.5 MB | 263.6 MB (−75%) |
| GCs gen0/gen1/gen2 | 50/20/20 | 2/2/3 |
| traced GC pause total / max | 91.5 / 7.7 ms | 27.8 / 6.9 ms |
| max LOH after GC | 137.9 MB | 221.8 MB (pool retains large arrays) |
Remaining large allocations are the pool creating new char[]/byte[] for size buckets (151 MB char[], 76 MB byte[]).

## Wall/CPU/WS (BenchRunner, warmup 1, runs 9, interleaved, same session; median [min–max])
Session 1 (`raw.csv`, `summary.md`):
| variant | wall ms | CPU ms | user ms | kernel ms | peak WS MB |
|---|---|---|---|---|---|
| e2-net11-real | 1069.3 [1025.5–1131.8] | 4171.9 [3968.8–4875.0] | 1437.5 | 2968.8 | 216.7 [148.1–255.1] |
| e3-net11-real | 1044.5 [1000.4–1078.8] | 4265.6 [3937.5–4609.4] | 1125.0 | 3234.4 | 210.5 [205.8–217.0] |
| e2-net11-synth | 557.6 [524.4–608.0] | 812.5 [609.4–1312.5] | 328.1 | 484.4 | 49.6 [48.8–49.9] |
| e3-net11-synth | 528.5 [492.6–573.5] | 953.1 [796.9–1000.0] | 437.5 | 531.2 | 45.0 [44.8–47.4] |
Session 2 (`session2/`), identical plan, run immediately after:
| variant | wall ms | CPU ms | user ms | kernel ms | peak WS MB |
|---|---|---|---|---|---|
| e2-net11-real | 1119.0 [1054.6–1295.6] | 4593.8 [4234.4–5515.6] | 1328.1 | 3265.6 | 214.3 [151.9–242.4] |
| e3-net11-real | 1110.1 [1005.7–1211.3] | 4296.9 [3906.2–4546.9] | 1187.5 | 3078.1 | 207.6 [203.4–211.1] |
| e2-net11-synth | 586.0 [523.1–701.0] | 1109.4 [796.9–1468.8] | 515.6 | 625.0 | 49.7 [49.2–50.6] |
| e3-net11-synth | 536.0 [511.2–726.4] | 843.8 [578.1–1234.4] | 359.4 | 515.6 | 45.2 [44.6–47.4] |

Deltas e2→e3: real wall −2.3% / −0.8% (min–max ranges overlap: noise); real CPU +2.2% / −6.5% (noise);
real peak WS −2.9% / −3.1%; synth wall −5.2% / −8.5% (consistent direction, overlapping ranges);
synth CPU +17% / −24% (noise); synth peak WS −9%.
Anomaly: warmups were again partly cold-cache (session 1 e2-real warmup 25.3 s, e2-synth 4.9 s).

## Decision: REJECT (not worthwhile for this workload)
The allocation/GC reduction is real and large, but GC is not on the critical path: the parallel scan is bound
by per-file kernel work (CreateFile/ReadFile/CloseHandle, kernel ≈70% of CPU), so wall time on the real corpus
did not change beyond noise in two sessions, and peak working set did not improve (the pool keeps LOH buffers).
A small synthetic-corpus gain (−5…−8%, within overlapping ranges) does not justify the extra ownership
complexity (rented buffers, second read path). Preserved on branch `experiments/e3-pooled-buffers-rejected`.
It could be worth revisiting for memory-constrained (container/GCHeapHardLimit) runs, which were not measured.

## Reproduction
```
dotnet test SecretScan.slnx -c Release
dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 --self-contained false -o artifacts\e3-pooled-net11
& "$env:USERPROFILE\.dotnet\tools\dotnet-trace.exe" collect --profile gc-verbose -o results\06b-e3-pooled-buffers\e3-real-gcverbose.nettrace -- artifacts\e3-pooled-net11\secretscan.exe corpus/runtime/src/libraries
bench\scripts\gc-summary.ps1 results\06b-e3-pooled-buffers\e3-real-gcverbose.nettrace
artifacts\benchrunner\BenchRunner.exe bench\plans\06b-e3-pooled-buffers.json results\06b-e3-pooled-buffers
artifacts\benchrunner\BenchRunner.exe bench\plans\06b-e3-pooled-buffers.json results\06b-e3-pooled-buffers\session2
bench\scripts\raw-stats.ps1 results\06b-e3-pooled-buffers\raw.csv
```
Artifacts: e2 = `artifacts\e2-keywords-net11-v2` (a3a48cf), e3 = `artifacts\e3-pooled-net11` (branch commit).
