---
name: dotnet-performance-engineering
description: >-
  Methodology for evidence-driven .NET performance work: establishing the exact
  TFM/SDK/runtime/config baseline, forming hypotheses from profiles and measurements,
  researching version-specific runtime/JIT/GC/BCL capabilities in authoritative sources,
  designing BenchmarkDotNet and diagnostics experiments, validating correctness, and
  reporting results. Use when investigating or optimizing CPU, allocations, GC, memory,
  startup, throughput, I/O, or threading performance of any .NET code, or when evaluating
  whether a .NET version upgrade or runtime setting would help.
---

# .NET Performance Engineering

Reusable methodology for any .NET application, library, service, or tool. Used by the `performance-engineer` agent (`.github/agents/performance-engineer.agent.md`), which defines role and safety boundaries; this skill defines *how* to investigate.

Research files (load progressively, only what the question needs):
- [references/retrieval.md](references/retrieval.md) – how to find and verify a capability without reading whole long articles.
- [references/knowledge-sources.md](references/knowledge-sources.md) – catalog of authoritative sources.

## 1. Establish the environment baseline (mandatory before recommending anything)

Record each item with how it was determined (command/file) or mark it **unknown**:

| Item | How to determine |
|---|---|
| Target framework(s) | `<TargetFramework(s)>` in project files, `Directory.Build.props`; multi-targeting matters |
| SDK version & selection | `dotnet --version` in the repo dir; `global.json` (`sdk.version`, `rollForward`) |
| **Actual runtime** | `dotnet --list-runtimes`; roll-forward settings (`RollForward`, `runtimeconfig.json`); `RuntimeInformation.FrameworkDescription` / `Environment.Version` at run time; self-contained vs framework-dependent |
| NuGet package versions | `Directory.Packages.props`, `PackageReference`s, `dotnet list package` (out-of-band packages such as `System.Text.Json` or `System.IO.Pipelines` may differ from the in-box version) |
| OS / architecture / hardware | `dotnet --info`, CPU model, core count, container limits |
| Build configuration | Release vs Debug, `Optimize`, `TieredCompilation`, `TieredPGO`, `PublishReadyToRun`, `PublishAot`, `InvariantGlobalization`, trimming |
| Runtime/GC settings | `runtimeconfig.json`, `*.csproj` properties, `DOTNET_*` env vars: Server/Workstation GC, Concurrent GC, DATAS, `GCHeapHardLimit`, `GCHeapCount`, thread-pool settings |

Rules:
- TFM, SDK, and runtime are different things. A `net8.0` app built with SDK 10 may run on runtime 8, 9, or 10 depending on roll-forward and deployment. Performance features follow the **runtime** (JIT/GC/BCL implementation) unless they are compile-time (C# compiler, source generators, analyzers) or API-surface (only available when the TFM exposes them).
- Measure on the runtime that will run in production, not just the one on the dev box.

## 2. Workflow

1. **Inspect existing evidence**: perf tests, BenchmarkDotNet results, traces, counters, logs, issue reports, CI timings. Do not profile again if adequate evidence exists.
2. **Locate the hot path**: confirm from evidence where time/allocations go. If no evidence exists, the first experiment is a cheap measurement, not an optimization.
3. **Form hypotheses** (max 3 at a time), each tied to observed evidence and a code location.
4. **Research** the relevant capability following [references/retrieval.md](references/retrieval.md): start from the observed symptom, map it to areas, and load only the relevant sections of authoritative sources. Establish introduced-in version, mechanism, applicability conditions, supported versions, whether the current runtime already does it automatically, and later behavior changes. Verify against primary sources; disclose when unable to.
5. **Classify** each candidate (see §4) and **prioritize** by expected impact × confidence ÷ (complexity + correctness risk).
6. **Pick the smallest decisive experiment** (see §3). Get authorization before editing code.
7. **Validate correctness** (existing tests plus targeted checks for the changed behavior: edge cases, culture/encoding, thread safety, ordering, exceptions).
8. **Measure before/after** under identical conditions; then **end-to-end impact** where the micro-result must be shown to matter.
9. **Decide and report** (see §5). Stop when further measurement would not change the decision.

## 3. Choosing tools and experiments

Select by question; do not run everything.

| Question | Tool |
|---|---|
| Which code is hot / where does CPU go? | `dotnet-trace collect` (CPU sampling) → view in PerfView, Visual Studio, or speedscope (`--format speedscope`) |
| Is the process GC-bound, thread-starved, contended, leaking? | `dotnet-counters monitor` / `collect` (`System.Runtime` counters/metrics) |
| What is allocated / retained? | `dotnet-trace` with `gc-verbose` profile or allocation events; `dotnet-gcdump`; BenchmarkDotNet `[MemoryDiagnoser]` |
| Is variant A faster than B for this code? | BenchmarkDotNet micro-benchmark |
| Does a newer runtime help? | Same benchmark across runtimes (BenchmarkDotNet multiple jobs/`--runtimes`), or the app's end-to-end run on each runtime |
| Does it matter overall? | Existing end-to-end runner/integration test with repeated timed runs, or a scripted CLI run with `Measure-Command`/`hyperfine`-style repetition |
| Startup / deployment | Wall-clock cold/warm start repeated; compare ReadyToRun, Native AOT, TieredCompilation settings |

BenchmarkDotNet rules:
- Release build, no debugger, separate benchmark project; never benchmark from tests or Debug.
- Representative inputs (realistic size and shape, ideally derived from the observed workload); use `[Params]` for size sensitivity.
- Put setup in `[GlobalSetup]`/`[IterationSetup]` (the latter only when unavoidable); return or consume results to prevent dead-code elimination; avoid measuring first-call initialization, I/O caches, or logging unless that is the question.
- Use `[MemoryDiagnoser]` for allocation claims; `DisassemblyDiagnoser` when arguing about JIT codegen; `[Baseline]` for ratios.
- Report mean, error/stddev, ratio, allocated bytes; treat differences within noise as no difference. Re-run when results are surprising.
- Account for profiler/instrumentation overhead: do not quote timings taken under a tracer as real performance.

End-to-end measurement: warm up, repeat (≥5–10 runs), report median and spread, control for machine noise (power plan, background load, thermal), keep inputs identical and outputs verified identical.

## 4. Classify every candidate

Exactly one primary category:
- **Runtime improvement** – JIT/GC/VM behavior gained by running on a newer runtime or changing runtime config, no code change.
- **Framework/library API** – using a BCL/package API (introduced in a specific version) that the target TFM exposes.
- **Algorithmic/engineering change** – data structure, complexity, caching, batching, avoiding redundant work. Not a .NET feature; do not cite one as if it were.
- **Configuration change** – GC mode, DATAS, tiering/PGO, thread pool, globalization, etc.
- **Deployment optimization** – ReadyToRun, Native AOT, trimming, self-contained, container settings.

Before recommending: confirm the API exists for the TFM; confirm the runtime does not already do it (e.g., JIT devirtualization, escape analysis, Dynamic PGO, vectorized BCL paths) unless measurements show an explicit change still helps.

## 5. Evidence levels and report format

Tag every technical claim with exactly one evidence level:

| Level | Meaning | Rule |
|---|---|---|
| **[DOC]** | Documented behavior: API docs, design docs, PR description/diff, or an article's description of what the change does | Cite the source and section; keep its stated conditions and limitations |
| **[AUTHOR-BENCH]** | A number measured by a source's author (for example a blog microbenchmark) | Always state the input shape, runtimes compared, and platform; illustrative only, never a forecast for another workload |
| **[HYPOTHESIS]** | Engineering inference: that a capability applies to *this* workload, or how much it could help | Must be paired with the experiment that would confirm or reject it |
| **[MEASURED]** | Measured in the application under investigation | Only from executed experiments; give environment, method, variance. Store with the application's results, not in this skill |

Never promote a level: an [AUTHOR-BENCH] ratio does not become an expected gain, and a [DOC] change does not imply it applies to the workload until its conditions are checked.

Report per candidate:

1. Observed bottleneck + evidence (source of measurement; label hypotheses).
2. Code location(s).
3. Proposed optimization and its category (§4).
4. Mechanism: why it should help.
5. Version applicability: introduced in, supported TFMs/runtimes, required change type (code / config / package / deployment / runtime upgrade), automatic already?, later behavior changes.
6. Authoritative source links with a precise locator (section heading path, PR number, or doc anchor); flag any not retrieved.
7. Expected dimension: CPU, allocations, GC, startup, throughput, or memory.
8. Experiment design and tools.
9. Correctness risks and validation plan.
10. Results (only if executed: environment, before/after numbers with variance, end-to-end effect) and recommendation: adopt / reject / needs more data.

Close with a short summary table of candidates, status, and recommendation, and an explicit list of what was *not* verified.
