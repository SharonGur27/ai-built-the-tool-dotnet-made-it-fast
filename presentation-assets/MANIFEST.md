# SecretScan – presentation asset manifest

Talk: **"AI Built the Tool. .NET Made It Fast."** Prepared 2026-12-09 from existing evidence only. No code was optimized,
no benchmark was rerun, and no original trace or raw result was modified. Everything in this folder is new and
untracked. The only executions were two validation runs of `demo.ps1` (§6) and read-only `bench\scripts\speedscope-top.ps1`
summaries of existing profiles.

Tags: **[MEASURED]** executed in this repo · **[DOC]** documentation · **[HYPOTHESIS]** inference, not verified.
Paths are relative to `<repo>`. `artifacts\` and `corpus\` are gitignored
(local machine only).

**Environment (all sessions):** AMD Ryzen AI 7 PRO 350 (8C/16T, AVX-512), Windows 11 10.0.26300, AC power,
single laptop (host name withheld). Win-x64 framework-dependent builds on Microsoft.NETCore.App 11.0.1 (and 10.0.16 for the A/B), plus
a Native AOT build. Workstation concurrent GC (default). Harness: `artifacts\benchrunner\BenchRunner.exe`
(`bench\BenchRunner\Program.cs`): 1 warmup excluded + N runs interleaved round-robin, process wall/CPU/peak
working set, stdout SHA-256 + exit code per run, holds mutex `Local\NetConf2026Benchmarks`.
**Corpora:** real = `corpus\runtime\src\libraries` (dotnet/runtime `de165c0788fcf53afe76ebed23f1d10d075140d6`,
25,226 files, 328,242,058 B); synthetic = `corpus\synthetic` (4,000 files, 102,783,182 B, `tools\CorpusGen --files 4000 --seed 1`);
empty = `corpus\empty`.
**Rule:** compare numbers only within one session (one BenchRunner run folder). The same binary drifts 10–16 %
between sessions (e.g. baseline real: 3098.5 ms in 05b vs 3700.0 ms in 09).

## 1. Asset manifest

| Experiment | Status | Code revision / binary | Raw data | Summary / notes | Correctness evidence |
|---|---|---|---|---|---|
| Baseline (AI-written MVP) | completed + validated | `66e30af` → `artifacts\baseline-net11\secretscan.exe` | `results\01-baseline\raw.csv` | `results\01-baseline\summary.md` | stdout real `647994b5ee74`, synth `ed2c7941b116` = `corpus\synthetic-expected.txt` |
| Baseline profile | completed (has artifacts, §4) | `66e30af` | `results\02-profile\base-real.nettrace`, `.speedscope.json`, `base-real-counters.csv` | `OVERNIGHT-RESULTS.md` §6, `results\06-profile-current\notes.md` (artifact analysis) | – |
| Startup attribution | completed | `66e30af` | `results\03-startup-attribution\raw.csv` | `summary.md` | `--help`/`--list-rules` hashes |
| E1 parallel scan | completed + validated, **kept** | `fa0697d` → `artifacts\e1-parallel-net11` | `results\04-e1-parallel\raw.csv`; re-measured in `results\05b-e2-keywords\raw.csv` | `results\04-e1-parallel\summary.md` | identical stdout SHA in every run |
| E2 first attempt | **interrupted** (warmup only) – do not use | uncommitted v1 | `results\05-e2-keywords\` (stdout files only, no `raw.csv`) | – | v1 had a real defect (Kelvin sign) |
| E2 SearchValues keyword gate | completed + validated, **kept** | `a3a48cf` (src unchanged to HEAD) → `artifacts\e2-keywords-net11-v2` | `results\05b-e2-keywords\raw.csv` | `results\05b-e2-keywords\notes.md`, `summary.md` | 191/191 tests (`results\05b-e2-keywords\tests.txt`); `tests\SecretScan.Tests\KeywordGateCounterexampleTests.cs`, `KeywordGateTests.cs` |
| Profile of final revision | completed | `a3a48cf` | `results\06-profile-current\cur-real.speedscope.json`, `cur-real-gcverbose.nettrace`, `cur-real-counters.csv`, `startup-floor\raw.csv` | `results\06-profile-current\notes.md` | – |
| E3 pooled buffers | completed + validated, **rejected** | branch `experiments/e3-pooled-buffers-rejected` (`4575983`) → `artifacts\e3-pooled-net11` | `results\06b-e3-pooled-buffers\raw.csv`, `session2\raw.csv`, `e3-real-gcverbose.nettrace` | `results\06b-e3-pooled-buffers\notes.md` | 201/201 tests (`tests.txt`); identical SHA |
| .NET 10 vs .NET 11 (final code) | completed + validated | `ec387c8` (= `a3a48cf` src) → `artifacts\final-net10-ec387c8`, `artifacts\final-net11-ec387c8` | `results\07-net10-vs-net11\raw.csv`, `profile\*.speedscope.json`, `profile\*-gcverbose.nettrace` | `results\07-net10-vs-net11\notes.md` | identical SHA both runtimes |
| Native AOT – first attempt | blocked (no MSVC) | – | `results\08-aot\*.txt` | `results\08-aot\notes.md` | – |
| Native AOT | completed + validated | `26984eb` src (= `a3a48cf`) → `artifacts\aot-net11-26984eb\secretscan.exe` (2,688,512 B) | `results\08b-aot\bench\raw.csv`, `publish.log` | `results\08b-aot\notes.md`, `bench\summary.md` | identical SHA (real, synth, empty, `--help`); 0 IL2xxx/IL3xxx warnings |
| Gitleaks 8.30.1 comparison | completed + validated (on these corpora) | `gitleaks.exe` (winget) + B/C/D above | `results\09-gitleaks\bench\raw.csv`, `reports\*.redacted.json` | `results\09-gitleaks\notes.md`, `bench\summary.md` | (path, line, rule) tuples 97/97 real, 176/176 synth (`bench\scripts\gitleaks-diff.ps1`) |
| Final report | – | `281b580` | – | `OVERNIGHT-RESULTS.md` | – |
| **This folder** | new | – | `presentation-assets\recorded\run1\`, `run2\` | `presentation-assets\MANIFEST.md`, `demo.ps1`, `recorded\run*-console.txt` | demo validated 2× (§6) |

## 2. Slide-ready tables (each table = one session)

### T1 – Optimization journey [MEASURED] · `results\05b-e2-keywords\raw.csv` · net11 11.0.1, framework-dependent, 9 runs, median [min–max]

| Variant (commit) | Real wall ms | Real CPU ms (user / kernel) | Synth wall ms | Synth CPU ms | Output SHA |
|---|---|---|---|---|---|
| Baseline (`66e30af`) | 3098.5 [3012.3–4304.8] | 2515.6 (953.1 / 1531.2) | 898.6 [828.5–1005.9] | 687.5 | 647994b5ee74 / ed2c7941b116 |
| + E1 parallel (`fa0697d`) | 1147.1 [1108.2–1254.5] | 4765.6 (1687.5 / 3140.6) | 580.2 [544.2–609.2] | 1296.9 | identical |
| + E2 SearchValues (`a3a48cf`) | **1116.0** [1081.1–1168.6] | 4656.2 (**1343.8** / 3125.0) | **572.2** [527.6–611.9] | 953.1 | identical |

Baseline → final: real **−64.0 % wall (2.8×)** at **+85 % CPU**; synth −36.3 % wall at +39 % CPU.
E1: real −63.0 %, synth −35.4 %. E2 vs E1: wall within noise (−2.7 % / −1.4 %); **real user CPU −20.4 %**.

### T2 – Where the time goes [MEASURED] · `results\06-profile-current\notes.md` (final revision, real corpus)

| Measure | Value | Source / caveat |
|---|---|---|
| Kernel share of process CPU | ≈70 % (user 1343.8 ms, kernel 3125.0 ms) | `results\05b-e2-keywords\notes.md` (BenchRunner, untraced) |
| CreateFile / ReadFile / CloseHandle | 62.3 % / 11.5 % / 9.7 % | sampled **thread time** (`dotnet-sampled-thread-time`, includes blocked P/Invoke), not CPU |
| All Regex frames | < 1 % (`Regex.ScanInternal` 0.23 %) | same trace |
| App init incl. 14 compiled regexes | ≈13 ms | `results\06-profile-current\startup-floor\summary.md` (empty 318.4 vs `--help` 305.6 ms) |
| `--help` wall vs CPU | 305.6 ms vs 62.5 ms | `cmd /c exit` floor 19.0 ms; the ~240 ms gap is non-CPU wait in host/runtime start [cause: HYPOTHESIS] |

### T3 – Negative result E3 (pooled buffers) [MEASURED] · `results\06b-e3-pooled-buffers\`

| Metric (real corpus) | E2 (kept) | E3 (rejected) | Source |
|---|---|---|---|
| Allocated (AllocationTick-sampled) | 1042.5 MB | 263.6 MB (−75 %) | gc-verbose traces `results\06-profile-current\cur-real-gcverbose.nettrace` vs `results\06b-e3-pooled-buffers\e3-real-gcverbose.nettrace` |
| GCs gen0/gen1/gen2 | 50 / 20 / 20 | 2 / 2 / 3 | same traces |
| GC pause total (traced) | 91.5 ms | 27.8 ms | same traces; pauses are under tracing |
| Wall, session 1 | 1069.3 [1025.5–1131.8] | 1044.5 [1000.4–1078.8] (−2.3 %, overlap) | `raw.csv` |
| Wall, session 2 | 1119.0 [1054.6–1295.6] | 1110.1 [1005.7–1211.3] (−0.8 %, overlap) | `session2\raw.csv` |

Message: "−75 % allocations, no wall-time win, because GC was not on the critical path."
Note: the two GC traces are separate single traced runs from different steps, so treat them as indicative.

### T4 – Same code, .NET 10 vs .NET 11 [MEASURED] · `results\07-net10-vs-net11\raw.csv` · 10.0.16 vs 11.0.1, 9 runs

| Corpus | net10 wall ms | net11 wall ms | Δ wall | Δ CPU | Δ user CPU |
|---|---|---|---|---|---|
| real | 1296.8 [1224.4–1353.1] | 1244.5 [1200.3–1328.3] | −4.0 % (overlap) | −16.6 % | −35.6 % |
| synth | 669.2 [633.5–765.5] | 620.8 [601.3–668.3] | −7.2 % (overlap) | −23.7 % | −44 % |
| empty | 391.8 [377.0–425.8] | 362.4 [337.1–454.4] | −7.5 % (overlap) | 0 | – |

Profile, single trace per runtime (`results\07-net10-vs-net11\profile\net{10,11}-real.speedscope.json`, re-checked
read-only for this manifest): `MemoryExtensions.ContainsAny(…, SearchValues<string>)` = **1,000.8 ms (net10) vs 212.6 ms (net11)**.
Cause: **[HYPOTHESIS]**, no documented .NET 11 change was found.

### T5 – Native AOT vs framework-dependent, same source [MEASURED] · `results\08b-aot\bench\raw.csv` · 9 runs

| Workload | FD net11 wall ms | AOT wall ms | Δ |
|---|---|---|---|
| empty dir (startup) | 405.3 [360.0–442.4] | 84.9 [76.5–100.4] | −79 % |
| `--help` | 373.6 [308.3–431.2] | 89.0 [83.4–97.1] | −76 % |
| synthetic | 685.2 [610.6–811.1] | 353.9 [330.1–389.1] | −48 % |
| real | 1330.2 [1288.2–1594.8] | 1049.3 [983.4–1167.7] | −21 % |

Size: AOT `secretscan.exe` 2,688,512 B (self-contained) vs FD 142,451 B + shared runtime (~87 MB). Output SHA identical.
Absolute saving on scans (≈280–330 ms) ≈ startup saving, so AOT removes startup, not scan cost.

### T6 – Gitleaks vs SecretScan, one session [MEASURED] · `results\09-gitleaks\bench\raw.csv` · 9 runs

| Variant | Real wall ms | Real CPU ms | Real peak WS MB | Synth wall ms | Empty wall ms |
|---|---|---|---|---|---|
| A Gitleaks 8.30.1 (equivalent 14-rule config) | 7226.6 [6736.2–7601.1] | 20140.6 | 67.8 | 1351.7 [1303.2–1484.4] | 392.7 |
| B SecretScan baseline (JIT) | 3700.0 [3289.3–4040.6] | 3187.5 | 234.2 | 960.7 [897.1–1110.6] | 328.5 |
| C SecretScan optimized (JIT) | 1257.1 [1202.7–1400.4] | 5328.1 | 175.6 | 608.5 [559.5–695.8] | 341.2 |
| D SecretScan optimized, Native AOT | **972.2** [947.4–1034.7] | 5609.4 | 190.2 | **320.4** [297.8–339.9] | **77.1** |

B → D in this session: real −73.7 % (3.8×), synth −66.6 % (3.0×). Gitleaks uses the least memory.
Mandatory footnote: "Gitleaks 8.30.1 with `docs/gitleaks-equivalent.toml`, `--max-decode-depth 0`, `dir` mode; identical
findings on these two corpora; one machine, one session."

## 3. Recommended code excerpts (real code, smallest that shows the mechanism)

| Slide | Before | After | Mechanism |
|---|---|---|---|
| E1 parallel scan | `git show 66e30af:src/SecretScan/Scanning/Scanner.cs` lines **50–58** (sequential `foreach` + `FileContentReader.Read`) | `src\SecretScan\Scanning\Scanner.cs` lines **50–58** (`Parallel.For` into `outcomes[i]`) + lines **60–66** (ordered merge loop) | per-file kernel work spread over 16 hardware threads; ordered merge keeps output byte-identical |
| E2 keyword gate | `git show 66e30af:src/SecretScan/Scanning/Detector.cs` lines **24** and **27–32** (`ToLowerInvariant()` copy + `Keywords.Any(Contains)`) | `src\SecretScan\Rules\Rule.cs` line **37** (`SearchValues.Create(keywords, OrdinalIgnoreCase)`) + `src\SecretScan\Scanning\Detector.cs` lines **50** and **55–64** | one vectorized multi-string search over the original text; no per-file lower-cased copy |
| Correctness twist | – | `src\SecretScan\Scanning\Detector.cs` lines **17–18** + `tests\SecretScan.Tests\KeywordGateCounterexampleTests.cs` line **23** (`"hoo\u212As.slack.com"`) | U+212A KELVIN SIGN lower-cases to `k`: the "obvious" rewrite changed results; the fallback restores equivalence |

Verified: `git diff a3a48cf HEAD -- src` is empty, so HEAD line numbers equal the measured revision.
`KeywordGateTests.cs:127` contains a fake AWS-style key (`A\u212AIAZ7FAKEDUMMY2ABCD`). It is a dummy, but avoid it on
slides so screenshots cannot trip push-protection or secret scanners.

## 4. Verified visualizations / screenshots

| # | Asset | How to capture | Verified content | Artifact check |
|---|---|---|---|---|
| V1 | **Best hotspot view:** `results\06-profile-current\cur-real.speedscope.json` | speedscope (https://www.speedscope.app runs client-side, or VS Code speedscope extension) → *Left Heavy*, a `Parallel` worker thread | `File.ReadAllBytes` → `CreateFilePrivate` dominates; Regex < 1 % (re-checked: 62.26 % / 11.52 % / 9.74 % exclusive) | Units are **sampled thread time**, not CPU. Label the slide "where threads spend time". No finalizer artifact in this trace. |
| V2 | net10 vs net11 side by side: `results\07-net10-vs-net11\profile\net10-real.speedscope.json`, `net11-real.speedscope.json` | *Sandwich* view, search `ContainsAny` | 1,000.8 ms (12.10 %) vs 212.6 ms (3.05 %), re-checked | Single trace each; label "indicative". Do not caption it with a .NET 11 feature name. |
| V3 | Baseline before-profile: `results\02-profile\base-real.speedscope.json` | **Only** the main thread `Thread (60888)` in *Left Heavy* | sequential main thread | **Two artifacts.** (1) `.NET Finalizer Thread` has 14 events; `DestroyScout.Finalize` shows 59.6 % because one sample is held open from 560.6 to 4,606.8 ms (export artifact; `results\06-profile-current\notes.md`). Never show the merged/"all threads" totals or the finalizer thread. (2) `ManifestBuilder.CreateManifestString` 307 ms (4.5 %) is EventSource manifest generation, likely caused by the tracer enabling EventSource providers (observer effect [HYPOTHESIS]; untraced app init is ≈13 ms). Crop or call it out. |
| V4 | Untraced wall/CPU split | Slide table from T1/T2 (no screenshot needed) | user vs kernel CPU | untraced, so it is the authoritative CPU evidence |
| V5 | Live demo console | `presentation-assets\recorded\run2-console.txt` | §6 | redacted output only |
| V6 | Correctness | `results\05b-e2-keywords\tests.txt` (191/191), `results\06b-e3-pooled-buffers\tests.txt` (201/201) | test summaries | – |

Avoid: `results\06-profile-current\cur-synth.speedscope.json` main thread (`ArraySortHelper.PickPivotAndPartition` 15.3 %
is the same held-sample artifact, a 266.7 ms gap). Also avoid `.etlx` files.

## 5. Demo (2–3 min) – validated

Prerequisites: `artifacts\baseline-net11`, `artifacts\final-net11-ec387c8`, `artifacts\aot-net11-26984eb`, `corpus\synthetic`,
`corpus\synthetic-expected.txt`, and Gitleaks at `%LOCALAPPDATA%\Microsoft\WinGet\Packages\Gitleaks.Gitleaks_Microsoft.Winget.Source_8wekyb3d8bbwe\gitleaks.exe`.

```powershell
cd <repo>
.\presentation-assets\demo.ps1 -OutDir $env:TEMP\ss-warm | Out-Null   # warm-up (cold file cache: Gitleaks took 5.7 s)
.\presentation-assets\demo.ps1                                       # the run shown on stage
# no Gitleaks: .\presentation-assets\demo.ps1 -SkipGitleaks
```

Expected output (deterministic parts) [MEASURED, run 2 at 12:13, `recorded\run2-console.txt`]:

| Tool | Wall ms (single run, varies) | Exit | Findings | SHA-256 (12) | Matches oracle |
|---|---|---|---|---|---|
| Gitleaks 8.30.1 | 1081 | 1 | 176 | (order not deterministic) | – |
| SecretScan baseline (JIT) | 713 | 1 | 176 | ED2C7941B116 | True |
| SecretScan optimized (JIT) | 340 | 1 | 176 | ED2C7941B116 | True |
| SecretScan Native AOT | 273 | 1 | 176 | ED2C7941B116 | True |

Then: Gitleaks vs SecretScan tuples `176 / 176, OnlySecretScan 0, OnlyGitleaks 0`. Exit code 1 means "findings present", by design.
Deterministic: finding count, SHA, exit code and tuple diff. Not deterministic: wall times (single runs; use T6 for claims).
Safety: SecretScan prints only `[REDACTED len=… fp=…]`; Gitleaks runs with `--redact --log-level warn`.
**Never use `--log-level debug/trace`**: trace output printed raw fixture values once during the investigation.
Do not open files from `corpus\synthetic` or `tests\fixtures` on screen; they contain realistic-looking fake tokens.

Fallback (no live run): show `presentation-assets\recorded\run2-console.txt` (warm) or `run1-console.txt` (cold, illustrates
the warm-up need). Per-tool outputs are in `recorded\run{1,2}\`. Every SecretScan stdout equals `corpus\synthetic-expected.txt`
(SHA `ED2C7941B11663C2582BD43D7C7FAEBA9C1F0DAFDA38E04E3252C075AC5163E8`). A pre-recorded video/GIF does not exist yet (§8).

## 6. Claims to avoid or correct

| Claim | Status | Evidence |
|---|---|---|
| ".NET 11 made it fast" / ".NET 11 made Regex faster" | **Unsupported.** Regex < 1 %. The net11 gain is −17 % CPU but only −4 % wall (overlap), and the SearchValues cause is undocumented [HYPOTHESIS]. | T2, T4 |
| "Faster than Gitleaks" (general) | **Unsupported.** Equivalence holds only for these corpora with decoding disabled. Gitleaks scans 55 NUL-binary files SecretScan skips and skips 117 archive-named text files; bytes scanned differ (329.7 vs 328.2 MB). Its default config (more rules, decoding) was not compared. | `results\09-gitleaks\notes.md` |
| "Output identical to Gitleaks" | Only true for the (path, line, rule) [+len/fp] tuples on real + synth. Fixtures differ by one (`assets/blob.dat`). Gitleaks output order is non-deterministic. | `results\09-gitleaks\notes.md` |
| `OVERNIGHT-RESULTS.md` line 88: "E2 … CPU synth −26.5 %" | **Do not use.** Synth user CPU rose 437.5 → 453.1 ms; the drop is kernel CPU (750 → 468.8 ms) with a wide spread, which E2 cannot explain. | `results\05b-e2-keywords\notes.md` table |
| `results\05b-e2-keywords\notes.md` / `results\07…\notes.md`: "E2 peak WS −46 %" | **Do not use.** Peak WS is noisy: the same E2 binary measured 214–217 MB in `06b`. | `OVERNIGHT-RESULTS.md` line 83 footnote |
| `OVERNIGHT-RESULTS.md` line 87: E1 mechanism "I/O waits overlap" | **Rephrase.** The sequential baseline was ~81 % CPU-busy (2515.6 ms CPU / 3098.5 ms wall, 61 % kernel). The gain is per-file **kernel CPU work spread across cores**, not overlapped waits. | T1 |
| "CreateFile is 62 % of CPU" | Wrong unit: 62 % of **sampled thread time**. Use "≈70 % of CPU is kernel" for CPU. | T2 |
| "AOT makes scanning faster" | Unsupported. The saving equals startup. | T5 |
| "Native AOT is a .NET 11 feature" | Wrong. Available since .NET 7 [DOC]; built here with ILCompiler 11.0.1. | `results\08b-aot\notes.md` |
| ~240 ms startup wait "caused by antivirus" | [HYPOTHESIS] only; not investigated. | T2 |
| Mixing sessions, e.g. "baseline 3.1 s → AOT 0.97 s" | **Invalid** (05b vs 09). Use B 3700.0 → D 972.2 from T6. | §Environment rule |
| net10 vs net11 baseline −9.2 % (`results\01-baseline`) | Weak: 7 runs, overlapping ranges. Use T4 (final code) instead. | `results\01-baseline\summary.md` |

## 7. Sensitive-data review [MEASURED, 2026-12-09]

- **Secret scan:** Gitleaks 8.30.1 default ruleset (`--redact`) over `results\`, `docs\`, `bench\`, `OVERNIGHT-RESULTS.md`,
  `README.md`, `presentation-assets\` → **0 findings**.
- **Redaction:** every Gitleaks JSON (`results\09-gitleaks\reports\*.redacted.json`, `bench\A-gitleaks-*.stdout.txt`,
  `presentation-assets\recorded\run*\gitleaks.json`) has `Secret = REDACTED` and `REDACTED` in `Match` for all findings.
  SecretScan outputs are redacted by design.
- **Personal identifiers:** binary and text scan of `results\` for user name, `C:\Users\` paths, host name and e-mail:
  - all `.nettrace` / `.speedscope.json` / `.etlx` files are clean;
  - the machine host name (contains the user name) appears in every `summary.md` header line;
  - `C:\Users\…` paths appear in `results\08-aot\attempt*.txt`, `results\09-gitleaks\notes.md` and `results\09-gitleaks\bench\plan.json`.
  - **Crop those lines before screenshotting.**
  - *Public repository:* these identifiers were redacted to `<host>`, `<user>` and `<repo>` placeholders, and the
    binary `.nettrace`/`.etlx` traces were removed (see `docs/HISTORY.md`). Commit ids in this file refer to the
    original private history; `docs/HISTORY.md` maps them to public commits.
- Speedscope frames show `Process64 secretscan (PID) Args: corpus/runtime/src/libraries`. That is harmless.
- **Never-commit / never-show:** Gitleaks trace logs (the one produced was deleted, not in git history); `tests\fixtures\*`
  and `corpus\synthetic\*` file contents.

## 8. Missing assets and blockers

1. **No GC visualization.** The GC evidence is text and tables (`bench\scripts\gc-summary.ps1` output in notes). PerfView/WPA
   are not installed, and installing them needs approval. Alternative: build a chart from `results\02-profile\base-real-counters.csv`
   in Excel (real data), or keep T3 as a table.
2. **No pre-recorded video/GIF** of the demo; only console transcripts. Record on the presentation machine after a warm-up.
3. **No AOT profile:** dotnet-trace cannot attach to the AOT exe (`results\08b-aot\dotnet-trace-aot-failure.txt`).
4. **No untraced confirmation of V3's ManifestBuilder cost** as an observer effect. It is only inferred from the 13 ms untraced init.
5. **net11 SearchValues speedup is unexplained.** A dotnet/runtime PR/source search was not performed; keep it [HYPOTHESIS].
6. **Corpus availability:** `corpus\runtime` (≈330 MB) and the artifacts are gitignored. The demo machine needs them, or the demo is
   limited to `corpus\synthetic` (regenerable with `tools\CorpusGen`, seed 1).
7. **Demo timing risk:** the first cold run is 2–5× slower (run 1: Gitleaks 5.7 s, baseline 957 ms). Always warm up once.
