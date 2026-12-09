# 05b – E2 keyword gate via SearchValues (validated v2) – measurement

Purpose: validate and measure experiment E2 (keyword gate with `SearchValues<string>` OrdinalIgnoreCase
over the original text, instead of `text.ToLowerInvariant()` + per-keyword `Contains`). E2 builds on E1
(parallel scan), so the **e1 → e2 delta is the E2 effect**. `results/05-e2-keywords` is the interrupted
first attempt (warmup round only, no raw.csv/summary) and is NOT a valid measurement; it is preserved as-is.

## Defect found during validation and fixed (v2)
The original E2 argued that "every match of every rule regex contains an ASCII case variant of a keyword".
That is false for `slack-webhook-url`: its regex `hooks.slack.com` uses unescaped `.`, so a match such as
`hooks-slack-com/services/...` does not contain the keyword, and the gate is decided by other text in the
file. There the two gates disagree on non-ASCII case-folding characters (U+212A KELVIN SIGN lower-cases to
`k`: old gate passes, OrdinalIgnoreCase gate fails). New test `KeywordGateCounterexampleTests` reproduced
this (failed on the v1 tree: expected 1 finding, got 0).
Fix: per file, one vectorized `ContainsAny` over the set of non-ASCII UTF-16 code units whose invariant
lower/upper case is ASCII (computed at startup); if any is present the file uses the original lower-cased
gate, otherwise the SearchValues gate. Outside that set, the two gates are equivalent for ASCII keywords
(checked exhaustively for every keyword, position and non-ASCII code unit in
`FastGateEqualsLowerCaseGateOutsideFoldingSet`).

Tests: `dotnet test SecretScan.slnx -c Release` → 191/191 passed (tests.txt).

## Reproduction
```
dotnet build SecretScan.slnx -c Release
dotnet test SecretScan.slnx -c Release
dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 --self-contained false -o artifacts\e2-keywords-net11-v2
artifacts\benchrunner\BenchRunner.exe bench\plans\05b-e2-keywords.json results\05b-e2-keywords
bench\scripts\raw-stats.ps1 results\05b-e2-keywords\raw.csv
```
Artifacts: base = `artifacts\baseline-net11` (66e30af), e1 = `artifacts\e1-parallel-net11` (fa0697d),
e2 = `artifacts\e2-keywords-net11-v2` (working tree on top of fa0697d, committed afterwards as the E2 commit).
Warmup 1, runs 9, interleaved round-robin; same session.

## Results (median [min–max], 9 runs)
| variant | wall ms | CPU ms | user ms | kernel ms | peak WS MB | sha |
|---|---|---|---|---|---|---|
| base-net11-real | 3098.6 [3012.3–4304.8] | 2515.6 [2437.5–3765.6] | 953.1 | 1531.2 | 234.6 [233.2–235.4] | 647994b5ee74 |
| e1-net11-real | 1147.1 [1108.2–1254.5] | 4765.6 [4093.8–5421.9] | 1687.5 | 3140.6 | 310.1 [223.1–373.5] | 647994b5ee74 |
| e2-net11-real | 1116.0 [1081.1–1168.6] | 4656.2 [3781.2–5031.2] | 1343.8 | 3125.0 | 167.3 [150.5–263.5] | 647994b5ee74 |
| base-net11-synth | 898.6 [828.5–1005.9] | 687.5 [625.0–765.6] | 265.6 | 421.9 | 46.4 [46.2–46.6] | ed2c7941b116 |
| e1-net11-synth | 580.1 [544.2–609.2] | 1296.9 [765.6–1500.0] | 437.5 | 750.0 | 53.9 [51.1–54.6] | ed2c7941b116 |
| e2-net11-synth | 572.2 [527.6–611.9] | 953.1 [796.9–1421.9] | 453.1 | 468.8 | 49.7 [49.0–50.2] | ed2c7941b116 |

E2 effect (e1 → e2, same session): real wall −2.7% (ranges overlap: noise), CPU −2.3% (noise), user CPU
−20.4%, kernel ≈0, peak WS −46%; synth wall −1.4% (noise), CPU −26.5% (wide spread), peak WS −7.8%.
Stdout SHA identical for all variants/runs; all synthetic stdout files are byte-identical to
`corpus/synthetic-expected.txt`. CPU times have 15.6 ms granularity.

Anomaly: the warmup round after the machine restart was cold-cache: base-net11-real warmup took 330.6 s
(kernel 12.75 s) and base-net11-synth 56.6 s. Warmups are excluded from statistics.

Decision: KEEP. Findings are identical (now with an exact equivalence argument), wall time is unchanged
within noise (the parallel scan is kernel/I/O-dominated), but user CPU and peak working set drop
(no per-file lower-cased copy of each file).
