# 07 – .NET 10 vs .NET 11, same source (final best revision)

Purpose: attribute the runtime-version effect for the final best revision (E1 parallel + E2 keyword gate;
source identical to a3a48cf, HEAD at publish time ec387c8; E3 rejected so not included).

## Reproduction
```powershell
dotnet publish src\SecretScan -c Release -f net10.0 -r win-x64 --self-contained false -o artifacts\final-net10-ec387c8
dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 --self-contained false -o artifacts\final-net11-ec387c8
.\artifacts\benchrunner\BenchRunner.exe bench\plans\07-net10-vs-net11.json results\07-net10-vs-net11
.\bench\scripts\raw-stats.ps1 results\07-net10-vs-net11\raw.csv
# profiles (sequential, after the benchmark; single trace each)
$t="$env:USERPROFILE\.dotnet\tools\dotnet-trace.exe"
& $t collect --format Speedscope -o results\07-net10-vs-net11\profile\net10-real.nettrace -- artifacts\final-net10-ec387c8\secretscan.exe corpus/runtime/src/libraries
& $t collect --profile gc-verbose -o results\07-net10-vs-net11\profile\net10-real-gcverbose.nettrace -- artifacts\final-net10-ec387c8\secretscan.exe corpus/runtime/src/libraries
# (same for net11)
.\bench\scripts\speedscope-top.ps1 <speedscope.json> 18 -CpuOnly [-Match '*ContainsAny*']
.\bench\scripts\gc-summary.ps1 <gcverbose.nettrace>
```
Runtimes: Microsoft.NETCore.App 10.0.16 vs 11.0.1. Warmup 1, 9 runs, interleaved. Exit code 1 = "findings present" (by design).

## Results (median [min–max]) – [MEASURED]
| variant | wall ms | CPU ms | user ms | kernel ms | peak WS MB | sha |
|---|---|---|---|---|---|---|
| net10-real | 1296.8 [1224.4–1353.1] | 5640.6 [4828.1–6343.8] | 2109.4 [1875.0–2718.8] | 3171.9 [2671.9–4296.9] | 203.7 [145.2–214.6] | 647994b5ee74 |
| net11-real | 1244.5 [1200.3–1328.3] | 4703.1 [4281.2–5625.0] | 1359.4 [1171.9–1578.1] | 3265.6 [2921.9–4234.4] | 218.1 [177.9–236.9] | 647994b5ee74 |
| net10-synth | 669.2 [633.5–765.5] | 1515.6 [1250.0–2015.6] | 703.1 [593.8–1078.1] | 765.6 [593.8–937.5] | 52.0 [50.7–55.1] | ed2c7941b116 |
| net11-synth | 620.8 [601.3–668.3] | 1156.2 [734.4–1296.9] | 390.6 [296.9–640.6] | 625.0 [437.5–875.0] | 49.6 [48.8–50.5] | ed2c7941b116 |
| net10-empty | 391.8 [377.0–425.8] | 78.1 | 46.9 | 46.9 | 27.8 | e3b0c44298fc |
| net11-empty | 362.4 [337.1–454.4] | 78.1 | 46.9 | 31.2 | 27.6 | e3b0c44298fc |

net11 vs net10: real wall −4.0% (ranges overlap), CPU −16.6%, user CPU −35.6%, kernel ≈ same, peak WS +7%;
synth wall −7.2% (ranges overlap), CPU −23.7%, user −44%; empty wall −7.5% (ranges overlap, CPU identical).
Findings byte-identical; both synth outputs equal corpus/synthetic-expected.txt (ED2C7941B11663C2…).

## Profile-level explanation (single trace per runtime, sampled thread time, CpuOnly)
| frame (inclusive) | net10 | net11 |
|---|---|---|
| total sampled | 8271.2 ms | 6973.9 ms |
| MemoryExtensions.ContainsAny(span, SearchValues<string>) (E2 keyword gate) | 1000.8 ms (12.10%) | 212.6 ms (3.05%) |
| TeddyHelper.ProcessInputN3(Vector512) | 215.6 ms | not present |
| PathHelper.GetFullPathName | 1034.5 ms (12.51%) | 105.2 ms (1.51%) |
| CreateFile (exclusive) | 3943.0 ms | 3448.7 ms |

GC (gc-verbose): net10 49/21/20 GCs, pause 102.7 ms, max LOH 164.1 MB, 1042.4 MB allocated;
net11 50/20/21, pause 86.4 ms, max LOH 74.7 MB, 1042.2 MB — allocation volume identical.

Interpretation:
- [MEASURED] The ~750 ms user-CPU reduction on the real corpus matches the ~790 ms smaller ContainsAny
  (SearchValues<string>, OrdinalIgnoreCase) cost in the traces: the keyword gate is ~4.7× cheaper on .NET 11 here.
  Single traces → indicative, but consistent with the 9-run user-CPU delta.
- [HYPOTHESIS] Mechanism unknown: on net10 the multi-string Teddy path runs Vector512 code on this AVX-512 CPU
  (Zen 5); on net11 TeddyHelper frames are absent (inlined or different path). The .NET 11 blog sections read do
  not describe a SearchValues<string>/Teddy change, so this is NOT attributed to any documented change.
- [MEASURED/unexplained] GetFullPathName 12.5% vs 1.5% of sampled thread time: sampled thread time includes blocking;
  could be lock contention in the Win32 path API under 16-way parallelism [HYPOTHESIS]; it does not show up as a
  kernel-CPU difference. Unexplained.
- Wall-time effect is small (I/O/kernel-bound: kernel CPU ≈ 3.2 s on both); the runtime upgrade mostly saves CPU.

## Separation of effects (real corpus, each within its own session)
- Runtime version on the unoptimized baseline (results/01): net10 4499.4 → net11 4084.9 ms (−9.2%), CPU 3891 → 3578.
- Parallelism (E1, results/04, net11): 3436.0 → 1276.0 ms (−63%), CPU +82%.
- Algorithmic keyword gate (E2, results/05b, net11): wall −2.7% (noise), user CPU −20%, peak WS −46%.
- Runtime version on the final revision (this folder): wall −4.0% (noise level), CPU −16.6%.

## Regex
[MEASURED] Regex frames < 1% of sampled time on both runtimes (results/06 ScanInternal 0.23%); app init
including RegexOptions.Compiled construction ≈ 13 ms (results/06 startup-floor). Regex source generation could at
most remove part of those ~13 ms of startup and cannot change scan throughput measurably → not relevant here.
[DOC] The .NET 11 blog's regex text (in "Searching and Comparing") covers pattern-analysis improvements
(e.g. prefix extraction for IgnoreCase alternations, shared-prefix alternations, SearchValues<string> for
case-sensitive alternations in the generator); none can matter when regex is < 1% of time.
[DOC] The blog's I/O section describes a cheaper synchronous read on *overlapped* (async-opened) handles
(dotnet/runtime#126845). File.ReadAllBytes opens a synchronous handle, so [HYPOTHESIS] it does not apply here.

Blog sections consulted: "Searching and Comparing" (keyword searches for Regex/SearchValues/IgnoreCase/packed),
"I/O" (beginning), and keyword hits for Vector512/AVX-512 in "Vectorization". Not read in full.
