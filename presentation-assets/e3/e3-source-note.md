# E3 slide – source note

Image: `presentation-assets\e3\e3-rejected-slide.png` (1920×1080, 16:9). Rendered by `presentation-assets\e3\render-e3-slide.ps1`
(PowerShell 7 + System.Drawing; no new measurement). Re-render: `.\presentation-assets\e3\render-e3-slide.ps1`.
All paths are relative to the SecretScan repo root. Original evidence was read only, never modified.

## Variants (same labels everywhere)

| Label | Meaning | Binary | Source |
|---|---|---|---|
| E2 | final optimized build, **kept** | `artifacts\e2-keywords-net11-v2\secretscan.exe` | commit `a3a48cf` |
| E3 | pooled read/decode buffers + span-based Regex, **REJECTED**, not in the final build | `artifacts\e3-pooled-net11\secretscan.exe` | branch `experiments/e3-pooled-buffers-rejected`, commit `4575983` |

**Workload:** real corpus `corpus\runtime\src\libraries` (dotnet/runtime `de165c07…`, 25,226 files, 328,242,058 B), argument
`corpus/runtime/src/libraries`. .NET 11.0.1, framework-dependent win-x64, AMD Ryzen AI 7 PRO 350, Windows 11.

## 1. Main chart – end-to-end wall time (ms)

- **Raw data:**
  - Session 1: `results\06b-e3-pooled-buffers\raw.csv`
  - Session 2: `results\06b-e3-pooled-buffers\session2\raw.csv`
  - Both used the same plan: `plan.json` in each folder.
- **Rows used:** variants `e2-net11-real` and `e3-net11-real`, with `warmup == False` (9 rows each). The synthetic-corpus rows are not shown.
- **Session design:** BenchRunner, 1 warmup (excluded) + 9 runs. E2 and E3 were interleaved round-robin inside each session.
  Session 2 ran immediately after session 1. E2 is compared with E3 **only within the same session**.
- **Calculation:** per variant, sort the 9 `wall_ms` values. Median = 5th value; min and max = first and last. Δ = (E3 − E2) / E2.
  The rendering script computes these directly from the CSVs and checks that there are exactly 9 rows.

| Session | E2 median [min–max] | E3 median [min–max] | Δ median | Ranges overlap |
|---|---|---|---|---|
| 1 | 1069.29 [1025.48–1131.81] | 1044.52 [1000.37–1078.75] | −2.3 % | yes |
| 2 | 1119.00 [1054.62–1295.60] | 1110.13 [1005.72–1211.28] | −0.8 % | yes |

- **Correctness:** every run has exit code 1 (findings present) and one identical stdout SHA-256 (`647994b5ee74…`) for both variants.
  E3 tests: 201/201 passed (`results\06b-e3-pooled-buffers\tests.txt`).
- These match `results\06b-e3-pooled-buffers\notes.md` and `summary.md`.

## 2. Secondary panel – GC diagnostics (n = 1 per variant)

| Metric | E2 | E3 | Δ |
|---|---|---|---|
| Sampled allocations | 1042.5 MB (6,647 ticks) | 263.6 MB (484 ticks) | −74.7 % (headline rounds to 75 %) |
| GC pause total | 91.5 ms (max 7.7) | 27.8 ms (max 6.9) | −69.6 % |
| GC count gen0/gen1/gen2 (not on slide) | 50/20/20 | 2/2/3 | – |

- **Raw data:**
  - E2: `results\06-profile-current\cur-real-gcverbose.nettrace`, captured in step 06 (see `results\06-profile-current\notes.md`).
  - E3: `results\06b-e3-pooled-buffers\e3-real-gcverbose.nettrace`, captured in step 06b.
  - Both are `dotnet-trace collect --profile gc-verbose` runs of the same binaries listed above, on the same corpus.
- **Calculation:** `bench\scripts\gc-summary.ps1 <trace>`, re-run read-only on 2026-12-09 against both original traces. The values are hard-coded
  in the render script exactly as printed.
  - Allocations = sum of `GCAllocationTick.AllocationAmount64` (one event per ~100 KB allocated), i.e. an estimate, not exact bytes.
  - Pause = Σ (`GCRestartEEStop` − `GCSuspendEEStart`).
- **Caveats (also on the slide):**
  - Single traced run per variant: no median, range or confidence interval exists.
  - The traces come from separate trace sessions about 14 minutes apart, and neither was collected during the wall-time sessions above.
  - Pause times were measured under tracing, so they include tracing overhead.
  - Not measured: E3 raised max LOH size after GC from 137.9 to 221.8 MB (the pool retains large arrays), and peak working set did not improve.

## Interpretation (for speaker notes)

E3 removed about 75 % of the (sampled) allocations and most GCs. However, the parallel scan is bound by per-file kernel work
(CreateFile/ReadFile/CloseHandle, kernel ≈ 70 % of CPU per `results\05b-e2-keywords\notes.md`), so GC was not on the critical
path. Wall-time ranges overlap in both sessions, and the change was rejected for its extra buffer-ownership complexity
(`results\06b-e3-pooled-buffers\notes.md`, "Decision").

E3 uses `ArrayPool` and Regex span APIs that predate .NET 11. Nothing on this slide is .NET 11-specific.
