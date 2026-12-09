# SecretScan overnight results

Talk: **"AI Built the Tool. .NET Made It Fast."**. Machine: AMD Ryzen AI 7 PRO 350 (8C/16T), Windows 11 10.0.26300,
AC power. SDK 11.0.101; runtimes 10.0.16 / 11.0.1. The machine restarted mid-run (during E2 measurement); the work
was resumed from the last completed step and the interrupted partial data is preserved in `results/05-e2-keywords/`.

Evidence tags: **[MEASURED]** produced by this project's tooling (paths given) · **[DOC]** read in official
documentation · **[AUTHOR-BENCH]** a number quoted from someone else's benchmark (none are used here) ·
**[HYPOTHESIS]** not proven.

All timings: BenchRunner (`bench/BenchRunner`), named mutex `Local\NetConf2026Benchmarks`, AC-power check,
interleaved round-robin, 1 warmup + 7–9 runs, median [min–max]. The same binary drifts 10–16 % between sessions
(e.g. baseline real 4085 / 3436 / 3099 ms in results/01, /04, /05b), so **only same-session comparisons are valid**.

## 1. Implemented functionality

C# CLI (`src/SecretScan`, net11.0;net10.0, no packages): recursive scan of one or more roots, `.git` and
reparse points skipped, NUL-sniff binary skip, UTF-8 decode, Gitleaks `detect.go` semantics (keyword gate,
regex, secret group, Shannon entropy, rule allowlists, `gitleaks:allow`), deterministic ordered output
`<path>:<line>: <rule-id> [REDACTED len=N fp=<sha256-8>]` (secret never printed), `--rule`, `--list-rules`,
exit codes 0/1/2. Tools: `tools/CorpusGen` (deterministic synthetic corpus + independently computed expected
findings), `bench/BenchRunner`. See `README.md`.

## 2. Rule set and semantic limitations

14 rules adapted from the Gitleaks default config (MIT; `THIRD-PARTY-NOTICES.md`): aws-access-token,
gcp-api-key, github-fine-grained-pat, github-oauth, github-pat, gitlab-pat, jwt, npm-access-token, private-key,
sendgrid-api-token, shopify-access-token, slack-bot-token, slack-webhook-url, stripe-access-token.
RE2 → .NET translations and every known difference are in `docs/RULES.md` ("Differences from Gitleaks"):
mainly non-ASCII word boundaries / case folding (U+017F), the octokit path allowlist, no decoding passes, no
100 KB fragmenting, NUL vs MIME binary detection. Verbatim source: `docs/gitleaks-rules-excerpt.toml`;
equivalent Gitleaks config: `docs/gitleaks-equivalent.toml`.

## 3. Tests and correctness

- [MEASURED] 191/191 xunit tests pass on the final revision (`results/05b-e2-keywords/tests.txt`); 167 at
  baseline, 201 on the rejected E3 branch.
- [MEASURED] Synthetic corpus (4,000 files, 102,783,182 bytes): every variant's stdout is byte-identical to the
  independently generated oracle `corpus/synthetic-expected.txt` (176 findings, sha256 `ed2c7941b116…`).
- [MEASURED] Real corpus (`corpus/runtime/src/libraries`, public dotnet/runtime clone at commit
  `de165c0788fcf53afe76ebed23f1d10d075140d6`, 25,226 files, 328,242,058
  bytes): all variants on both runtimes produce identical output (97 findings, `647994b5ee74…`). This is
  self-consistency only; there is no external ground truth.
- [MEASURED] During resumption a real semantic defect in the first E2 version was found and fixed (see §6).
- [MEASURED] Gitleaks 8.30.1 with the equivalent config reports identical (path, line, rule, len, fingerprint)
  findings on both corpora (§7). Native AOT output is byte-identical to the framework-dependent build (§9).

## 4. Baseline commit

`66e30af` – functional MVP written by the general-purpose agent without performance guidance.
Baseline measurements: `03e7e86` (`results/01-baseline`, `02-profile`, `03-startup-attribution`).

## 5. Optimized commit

`a3a48cf` (E1 parallel scan + E2 SearchValues keyword gate). Later commits on `master` (`ec387c8`, `6e3a6bd`,
`e415427`, `76874c9`) add only evidence; the source is identical to `a3a48cf`.
Rejected E3 preserved on branch `experiments/e3-pooled-buffers-rejected` (`4575983`).

## 6. Measured optimization effects

### Profiling evidence (what was actually slow)
- [MEASURED] Real corpus is kernel-I/O bound: E2 user 1,344 ms vs kernel 3,125 ms CPU (`results/05b`).
  Sampled thread time: CreateFile 62 %, ReadFile 12 %, CloseHandle 10 %; **all Regex frames < 1 %**
  (`results/06-profile-current/notes.md`).
- [MEASURED] Baseline keyword gate (`ToLowerInvariant` + per-keyword `IndexOf`) was the largest managed CPU item
  (≈5 % real, ≈11 % synth) (`results/02-profile`).
- [MEASURED] Allocations: ≈1.04 GB for 328 MB scanned (≈3.3 B/B; String 649 MB = UTF-16 copy, Byte[] 308 MB =
  `ReadAllBytes`), 50/20/20 gen0/1/2 GCs, 91.5 ms total pause (traced run).
- [MEASURED] The 59.6 % `DynamicResolver+DestroyScout.Finalize` in the baseline profile is a speedscope export
  artifact (one finalizer-thread sample held open for 4 s), not real CPU.

### Same-session results – `results/05b-e2-keywords` (net11, 9 runs)

| variant | wall ms | CPU ms | peak WS MB |
|---|---|---|---|
| baseline real | 3098.5 [3012.3–4304.8] | 2515.6 | 234.6 |
| E1 real | 1147.1 [1108.2–1254.5] | 4765.6 | 310.1 |
| **E2 real (final)** | **1116.0** [1081.1–1168.6] | 4656.2 | 167.3* |
| baseline synth | 898.6 [828.5–1005.9] | 687.5 | 46.4 |
| E1 synth | 580.2 [544.2–609.2] | 1296.9 | 53.9 |
| **E2 synth (final)** | **572.2** [527.6–611.9] | 953.1 | 49.7 |

\* Peak WS is noisy: the same E2 binary measured 214–217 MB median in later sessions.

| experiment | mechanism | effect (same session) | decision |
|---|---|---|---|
| E1 parallel per-file scan, ordered merge (`Scanner.cs`) | parallelism over independent files; I/O waits overlap | real −63.0 % wall (2.7×), CPU +89 %; synth −35.4 % | **kept** (`fa0697d`) |
| E2 `SearchValues<string>` OrdinalIgnoreCase keyword gate (`Rule.cs`, `Detector.cs`) | one vectorized multi-string search (Teddy/packed) instead of a lower-cased copy + N `IndexOf` | wall within noise (real −2.7 %, synth −1.4 %); CPU real −2.3 %, synth −26.5 %; user CPU real −20 % | **kept** (`a3a48cf`) |
| E3 `ArrayPool` read/decode buffers + span `EnumerateMatches` | remove ≈1 GB allocations / LOH churn | allocations 1042 → 264 MB, GCs 90 → 7, pause 91.5 → 27.8 ms; wall −2.3 % / −0.8 % real, −5.2 % / −8.5 % synth over two sessions, overlapping ranges, CPU sign flips | **rejected** – GC was not the bottleneck (kernel I/O is); complexity not justified (`results/06b-e3-pooled-buffers`) |

E2 correctness note [MEASURED]: the original E2 argument ("gates only disagree where the regex cannot match")
was false for `slack-webhook-url` (unescaped `.` lets a match omit the keyword) with U+212A KELVIN SIGN. Fixed by
falling back to the original lower-cased gate for any file containing a non-ASCII char that case-maps to ASCII;
exhaustive tests prove equivalence elsewhere.

Overall [MEASURED, results/05b]: baseline → final: real **3098.5 → 1116.0 ms (−64.0 %, 2.8×)**, synth
**898.6 → 572.2 ms (−36.3 %, 1.6×)**, at +85 % / +39 % total CPU. Almost all wall-time gain is parallelism.

## 7. Comparison with Gitleaks

Gitleaks 8.30.1 (winget `Gitleaks.Gitleaks`, installed with user approval after the overnight run), config
`docs/gitleaks-equivalent.toml`, `gitleaks dir <path> --config docs/gitleaks-equivalent.toml --max-decode-depth 0
--redact --no-banner --report-format json`, same working directory and relative paths (`results/09-gitleaks`).

**Equivalence [MEASURED]** (`bench/scripts/gitleaks-diff.ps1`, (path, line, rule) tuples):

| corpus | SecretScan | Gitleaks | only SecretScan | only Gitleaks |
|---|---|---|---|---|
| real | 97 | 97 | 0 | 0 |
| synthetic (also = oracle) | 176 | 176 | 0 | 0 |
| empty | 0 | 0 | 0 | 0 |
| tests/fixtures | 19 | 20 | 0 | 1 (`assets/blob.dat`, documented binary-detection difference) |

Secret length + fingerprint also match 97/97 and 176/176 (computed in memory from a piped unredacted run; nothing
unredacted stored). Scope differences on the real corpus, none affecting findings: 80 NUL-binary files (55 scanned
by Gitleaks, 25 skipped by it as PE), 117 text files Gitleaks skips as "archives" by file name (e.g. `*Tar*`,
`*Brotli*`, `*.targets`) – **not previously documented in RULES.md**; bytes scanned 329,698,434 (Gitleaks) vs
328,242,058. **Verdict: equivalent findings on these two corpora**; general semantic differences remain (§2,
binary/archive detection, `.git` dirs, 100 KB fragments, decoding disabled, U+017F, octokit allowlist).

**Performance [MEASURED]** (`results/09-gitleaks/bench`, 1 warmup + 9 runs, interleaved, one session):

| variant | real wall ms | real CPU ms | real peak WS MB | synth wall ms | synth CPU ms | empty wall ms |
|---|---|---|---|---|---|---|
| A Gitleaks 8.30.1 | 7226.6 [6736.2–7601.1] | 20140.6 | 67.8 | 1351.7 [1303.2–1484.4] | 5390.6 | 392.7 |
| B C# baseline (FD) | 3700.0 [3289.3–4040.6] | 3187.5 | 234.2 | 960.7 [897.1–1110.6] | 734.4 | 328.5 |
| C C# optimized (FD) | 1257.1 [1202.7–1400.4] | 5328.1 | 175.6 | 608.5 [559.5–695.8] | 1234.4 | 341.2 |
| D C# optimized Native AOT | **972.2** [947.4–1034.7] | 5609.4 | 190.2 | **320.4** [297.8–339.9] | 1093.8 | **77.1** |

Real corpus: Gitleaks takes 7.4× the wall time of D, 5.7× of C, 2.0× of B, and ≈3.6× the CPU of C/D; Gitleaks uses
the least memory (≈68 MB, 100 KB chunked reads vs whole-file reads). Executables: gitleaks.exe 22.6 MB; AOT exe
2.7 MB; FD app 142 KB + shared runtime (≈87 MB). [DOC, gitleaks source] Gitleaks walks with one `filepath.WalkDir`
and scans files in goroutines (max 40 in flight), regex engine go-re2 (wasilibs). Gitleaks report order is
non-deterministic (synthetic stdout: 10 distinct hashes in 10 runs incl. warmup; real: 2).
Caveat: one session, one machine, equivalent only on these corpora with decoding disabled; Gitleaks' first
(warmup) real-corpus run took 36.9 s (cold, excluded). Present as "on this workload and config", not as a general win.
## 8. .NET 11 Regex findings / .NET 11 attribution

- [MEASURED] Regex is < 1 % of sampled time and ≈13 ms of startup; regex source generation and .NET 11 regex
  improvements therefore **cannot materially affect this workload**. No source-generator experiment was run
  (no evidence to justify one of the three slots).
- [MEASURED] Same final commit on net10 vs net11 (`results/07-net10-vs-net11`, 9 runs):

| | net10 | net11 | Δ |
|---|---|---|---|
| real wall | 1296.8 [1224.4–1353.1] | 1244.5 [1200.3–1328.3] | −4.0 % (ranges overlap) |
| real CPU | 5640.6 | 4703.1 | −16.6 % (user −35.6 %, kernel unchanged) |
| synth wall | 669.2 [633.5–765.5] | 620.8 [601.3–668.3] | −7.2 % |
| synth CPU | 1515.6 | 1156.2 | −23.7 % |
| empty (startup) | 391.8 | 362.4 | −7.5 % (ranges overlap) |

  Baseline A/B (`results/01-baseline`, 7 runs): real 4499.4 → 4084.9 ms (−9.2 %), synth 1357.4 → 1043.7 ms
  (−23.1 %), ranges overlap.
- [MEASURED, single trace per runtime] The CPU gap is mostly the `SearchValues<string>.ContainsAny` keyword gate:
  1,001 ms on net10 (frame `TeddyHelper.ProcessInputN3(Vector512)`) vs 213 ms on net11. `GetFullPathName`
  12.5 % vs 1.5 % is unexplained.
- [HYPOTHESIS] The net11 SearchValues path change is a runtime/BCL improvement, but no section of the .NET 11
  performance blog read for this report documents it, so it is **not attributed to a documented .NET 11
  change**. [DOC] Blog sections consulted: "Searching and Comparing" (regex prefix/alternation), start of
  "I/O" (dotnet/runtime#126845 concerns sync reads on async handles; `ReadAllBytes` uses a sync handle, so
  [HYPOTHESIS] it does not apply), Vector512 hits in "Vectorization".
- Attribution summary: **parallelism ≫ runtime version ≈ algorithm**. .NET 11 reduces CPU by 17–24 % on the
  final code but only ~4–7 % wall, because the scan is kernel-I/O bound.

## 9. Native AOT findings

Initially blocked (`results/08-aot`: missing net10 AOT packs for multi-target restore, then no MSVC C++ tools).
After the C++ workload was present, published with
`dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 -p:PublishAot=true -p:TargetFrameworks=net11.0
-o artifacts\aot-net11-26984eb` restoring only from the local cache, no project changes (`results/08b-aot`).

- [MEASURED] 0 trim/AOT (IL2xxx/IL3xxx) warnings (`results/08b-aot/publish.log`).
- [MEASURED] Identical output to the FD build: real `647994b5ee74`, synth `ed2c7941b116` (= oracle), fixtures,
  `--list-rules`, `--help`, empty.
- [DOC] `RegexOptions.Compiled` needs Reflection.Emit and is a no-op under Native AOT; [MEASURED] the AOT binary
  contains `RegexInterpreter` but no `RegexCompiler`, so all rules run interpreted – with no measurable penalty here
  (AOT user CPU was not higher), consistent with regex < 1 %. AOT could not be profiled (dotnet-trace cannot attach).

| variant (same session, 9 runs) | FD net11 | Native AOT | Δ |
|---|---|---|---|
| real wall ms | 1330.2 [1288.2–1594.8] | 1049.3 [983.4–1167.7] | −21 % |
| synth wall ms | 685.2 [610.6–811.1] | 353.9 [330.1–389.1] | −48 % |
| empty wall ms (startup) | 405.3 [360.0–442.4] | 84.9 [76.5–100.4] | −79 % |
| `--help` wall ms | 373.6 [308.3–431.2] | 89.0 [83.4–97.1] | −76 % |
| synth peak WS MB | 49.7 | 28.9 | −42 % |
| size | 142 KB + 87 MB shared runtime | 2.7 MB exe | |

[MEASURED] The absolute saving on full scans (≈280–330 ms) equals the startup saving: AOT removes host/runtime
startup (and JIT), it does not make the scan loop faster. This is a deployment effect, not a .NET 11-specific one
(no net10 AOT build was possible offline).
- Anomaly: ILCompiler **11.0.1** packages appeared in the NuGet cache at 00:42:03, 5 s after the overnight
  `dotnet publish -r win-x64` of E2 (00:41:58), which suggests that restore downloaded them [HYPOTHESIS].

## 10. GO / NO-GO

**GO** for an 8–10-minute segment, framed honestly. Not supported: ".NET 11 made Regex fast", "faster than
Gitleaks in general".

Storyline:
1. AI-written baseline is correct (oracle match, identical findings to Gitleaks 8.30.1 on both corpora) but
   sequential – 3.1–3.7 s on dotnet/runtime sources.
2. Profiling: kernel-I/O bound, regex < 1 % – "optimize the regex" would be wrong; profiler-artifact lesson.
3. E1 parallelism (−63 % wall), E2 `SearchValues<string>` (−20 % user CPU; Kelvin-sign correctness bug caught by tests).
4. Negative result E3: −75 % allocations, no wall-time win.
5. .NET 10 → 11, same code: −17–24 % CPU, small wall change.
6. Native AOT: startup 405 → 85 ms; synth scan 685 → 354 ms; 2.7 MB exe.
7. Gitleaks, same 14 rules, same findings: 7.2 s vs 0.97 s (AOT) on this workload – with the equivalence caveats.

Live demo (2–3 min): `corpus/synthetic` – Gitleaks (~1.35 s) vs baseline (~0.96 s) vs AOT (~0.32 s), then
`Get-FileHash` on the C# outputs and the tuple diff vs Gitleaks. Needs warm file cache; rehearse on the demo machine.
Security note: never run Gitleaks with `--log-level trace/debug` on screen – trace lines print raw values even
with `--redact` (observed once on fixtures; log deleted, never committed).
## Reproduction

```
dotnet build SecretScan.slnx -c Release
dotnet test SecretScan.slnx -c Release
dotnet run --project tools/CorpusGen -c Release -- corpus\synthetic --files 4000 --seed 1 --expected corpus\synthetic-expected.txt
dotnet publish src/SecretScan -c Release -f net11.0 -r win-x64 --self-contained false -o artifacts/<name>
artifacts/benchrunner/BenchRunner.exe bench/plans/<plan>.json results/<dir>
```

Plans: `bench/plans/01-baseline.json`, `03-startup-attribution.json`, `04-e1-parallel.json`,
`05-e2-keywords.json` (interrupted), `05b-e2-keywords.json`, `06-startup-floor.json`,
`06b-e3-pooled-buffers.json`, `07-net10-vs-net11.json`, `08b-aot.json`, `09-gitleaks.json`. Raw data: `results/*/raw.csv`, `summary.md`,
`notes.md` (each new folder has exact commands). Profiles: `results/02-profile/`, `results/06-profile-current/`,
`results/07-net10-vs-net11/`. Scripts: `bench/scripts/speedscope-top.ps1`, `gc-summary.ps1`, `raw-stats.ps1`, `gitleaks-diff.ps1`.
