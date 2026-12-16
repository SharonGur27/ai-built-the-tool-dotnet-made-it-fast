# SecretScan

Companion repository for the .NET Conf 2026 talk **"AI Built the Tool. .NET Made It Fast."**

An AI agent wrote a correct but sequential secret scanner. A second agent, the
[.NET Performance Engineer](.github/agents/performance-engineer.agent.md), then profiled it, ran three experiments,
kept two and rejected one. Every step is in the Git history with the raw measurements:

| Step | What happened | Result (same-session medians, see [OVERNIGHT-RESULTS.md](OVERNIGHT-RESULTS.md)) |
|---|---|---|
| Baseline | AI-written MVP, output identical to an independent oracle | real corpus 3098.5 ms |
| Profile | ≈70 % of CPU is kernel file I/O; all Regex frames < 1 % | "optimize the regex" would have been wrong |
| **E1** parallelism | `Parallel.For` per file with deterministic ordered merge | real −63 % wall (2.7×), +89 % CPU |
| **E2** `SearchValues<string>` | one vectorized case-insensitive keyword search; tests caught a U+212A Kelvin-sign bug | real user CPU −20 %, wall within noise |
| **E3** pooled buffers | `ArrayPool` + span matching: −75 % allocations, GCs 90 → 7 | **rejected**: no wall-time win |
| .NET 10 → 11 | same code | CPU −17 to −24 %, wall −4 to −7 % |
| Native AOT | same code, `PublishAot` | startup 405 → 85 ms (−79 %), 2.7 MB exe; the scan-time saving equals the startup saving |
| vs Gitleaks 8.30.1 | same 14 rules, identical findings on both corpora | 7.2 s vs 0.97 s (AOT) on this workload only |

**Slides:** [presentation-assets/slides.pdf](presentation-assets/slides.pdf) (.NET Conf Israel 2026 deck, 25 slides).

Start with [OVERNIGHT-RESULTS.md](OVERNIGHT-RESULTS.md) (full report),
[presentation-assets/MANIFEST.md](presentation-assets/MANIFEST.md) (slide tables, claims to avoid) and
[docs/HISTORY.md](docs/HISTORY.md) (commit-by-commit story and public-release notes).

> **Recorded vs. reproducible.** All numbers in this repository were recorded on one machine: an AMD Ryzen AI 7 PRO 350
> (8C/16T) running Windows 11 x64 on AC power, with SDK 11.0.101 and runtimes 10.0.16 and 11.0.1. The same binary
> drifts 10–16 % between sessions there, so only same-session comparisons are valid. On your machine, expect the
> same *direction* and the same output hashes, not the same milliseconds. The recorded data is in `results/`. Nothing
> in this repository was re-measured for publication.

## Requirements

| Task | Needs |
|---|---|
| Build, test, run SecretScan, CorpusGen | [.NET 11 SDK](https://dotnet.microsoft.com/download) (11.0.100 or later; see `global.json`). The `net10.0` target of the CLI also needs the .NET 10 targeting pack (restored from NuGet) and the .NET 10 runtime to run. |
| Benchmarks (`bench/BenchRunner`) | Windows x64 (power-status and job APIs from `kernel32`) |
| Native AOT publish | Windows x64 with the Visual Studio "Desktop development with C++" workload ([prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites)) |
| Gitleaks comparison | [Gitleaks](https://github.com/gitleaks/gitleaks) 8.30.1 on `PATH` |
| Profiling | `dotnet tool install -g dotnet-trace` |

Supported platforms: everything was developed and measured on **Windows 11 x64**. The CLI and tests use no
Windows-only APIs, and Windows-specific tests are guarded, so they are expected to work on Linux and macOS. That has
not been verified.

## Quick start

```
dotnet build SecretScan.slnx -c Release
dotnet test SecretScan.slnx -c Release
dotnet run --project src/SecretScan -c Release -f net11.0 -- tests/fixtures
```

## Reproduce the key results

1. **Correctness against the oracle** (any OS, about 1 minute):

   ```
   dotnet run --project tools/CorpusGen -c Release -- corpus/synthetic --files 4000 --seed 1 --expected corpus/synthetic-expected.txt
   dotnet run --project src/SecretScan -c Release -f net11.0 -- corpus/synthetic > actual.txt
   ```

   `actual.txt` must be byte-identical to `corpus/synthetic-expected.txt`, and both must have SHA-256
   `ED2C7941B11663C2582BD43D7C7FAEBA9C1F0DAFDA38E04E3252C075AC5163E8` (176 findings). On Linux or macOS, compare
   the files only; the paths in both use `/` on every OS.

2. **Real corpus** (dotnet/runtime sources, the recorded output hash is `647994b5ee74…`, 97 findings):

   ```
   git clone https://github.com/dotnet/runtime corpus/runtime
   git -C corpus/runtime checkout de165c0788fcf53afe76ebed23f1d10d075140d6
   dotnet run --project src/SecretScan -c Release -f net11.0 -- corpus/runtime/src/libraries > real.txt
   ```

3. **Benchmarks** (Windows, run from the repository root). Build each variant from its commit
   (see [docs/HISTORY.md](docs/HISTORY.md)) into the `artifacts/<name>` folder that the plan expects, for example:

   ```
   git worktree add ../ss-baseline baseline
   dotnet publish ../ss-baseline/src/SecretScan -c Release -f net11.0 -r win-x64 --self-contained false -o artifacts/baseline-net11
   dotnet publish src/SecretScan -c Release -f net11.0 -r win-x64 --self-contained false -o artifacts/final-net11-ec387c8
   dotnet publish src/SecretScan -c Release -f net11.0 -r win-x64 -p:PublishAot=true -p:TargetFrameworks=net11.0 -o artifacts/aot-net11-26984eb
   dotnet publish bench/BenchRunner -c Release -r win-x64 --self-contained false -o artifacts/benchrunner
   mkdir corpus/empty
   artifacts/benchrunner/BenchRunner.exe bench/plans/09-gitleaks.json results-local/09-gitleaks
   ```

   Folder names keep the original commit ids (for example `ec387c8`, `26984eb`) so that they match the recorded
   plans. `src/` at the tip of `master` is identical to `src/` at both of those commits, so they can be built from
   `master`. Write new results to a new folder, not over `results/`. A full plan takes several minutes and is
   CPU-intensive. Close other applications and use AC power. BenchRunner writes your machine name into
   `summary.md`, so check before you publish your own results.

4. **Live demo**: [presentation-assets/demo.ps1](presentation-assets/demo.ps1). It needs the three artifacts above,
   `corpus/synthetic` and Gitleaks (`-Gitleaks <path>` or `-SkipGitleaks`).

## Using the .NET Performance Engineer agent

The agent and its skill are plain Markdown and can be reused in any .NET repository:

- [.github/agents/performance-engineer.agent.md](.github/agents/performance-engineer.agent.md) defines the role,
  operating principles and safety boundaries. For example, it must ask before editing code and never pushes.
- [.github/skills/dotnet-performance-engineering/](.github/skills/dotnet-performance-engineering/SKILL.md) defines
  the methodology: environment baseline, hypotheses, version-aware research, experiment design, and evidence levels
  `[MEASURED]`/`[DOC]`/`[AUTHOR-BENCH]`/`[HYPOTHESIS]`. It also has
  [retrieval guidance](.github/skills/dotnet-performance-engineering/references/retrieval.md) and a
  [source catalog](.github/skills/dotnet-performance-engineering/references/knowledge-sources.md).

To use them in your own repository, copy `.github/agents/performance-engineer.agent.md` and
`.github/skills/dotnet-performance-engineering/` into that repository's `.github/` folder. With GitHub Copilot CLI,
start it in the repository root and run `copilot --agent performance-engineer`, or use `/agent performance-engineer`
in a session. Then ask, for example: *"Establish a performance baseline for this CLI on corpus X and tell me where
the time goes before proposing changes."* The agent is designed to measure first, keep at most three candidates,
and report rejected experiments as clearly as successful ones.

## About the test secrets

Every credential in `tests/`, `tools/CorpusGen` and the generated corpus is **synthetic**. The values are visibly
fake (`FAKE`/`DUMMY`/`0000` markers, seeded random) or are the public documentation and example keys that the
Gitleaks configuration itself allowlists, such as `AKIAIOSFODNN7EXAMPLE`. None of them is or ever was a working
credential. Secret scanners, including GitHub secret scanning, may still flag them;
[.github/secret_scanning.yml](.github/secret_scanning.yml) excludes `tests/fixtures/` and the Gitleaks TOML copies
from GitHub secret scanning. The outputs of SecretScan and
Gitleaks in `results/` and `presentation-assets/` are redacted. Never run Gitleaks with `--log-level debug` or
`--log-level trace` on this repository, because trace output prints raw matched values.

## Usage

```
secretscan [options] <root> [<root> ...]

  --rule <id>     Only run this rule (repeatable).
  --list-rules    Print "<id><TAB><description>" for every rule and exit 0.
  --help, -h      Show help and exit 0.
  --              Treat all following arguments as roots.
```

From source:

```
dotnet run --project src/SecretScan -c Release -f net11.0 -- tests/fixtures
```

- Each root is a directory (scanned recursively) or a single file. Multiple roots are supported.
- Directories named `.git` are skipped; symlinks and junctions below a root are not followed.
- Files whose first 8000 bytes contain a NUL byte are skipped as binary.
- Files are decoded as UTF-8 (invalid bytes become U+FFFD, a BOM is stripped).
- Unreadable files (access denied, locked, vanished) produce a `warning:` on stderr and are skipped; they do not
  change the exit code.

### Output

stdout contains only finding lines, one per finding, so it can be diffed:

```
<path>:<line>: <rule-id> [REDACTED len=<N> fp=<8 hex chars>]
```

- `<path>` is the root exactly as given (with `/` separators) + `/` + the path relative to the root; if the root is
  a file it is just the root as given.
- `<line>` is the 1-based line where the match starts.
- `len` is the UTF-8 byte length of the secret and `fp` the first 8 hex characters of the lowercase SHA-256 of its
  UTF-8 bytes. The secret itself is never printed and there is no option to print it.
- Order: root order on the command line, then relative path (ordinal, `/` separators), line, rule id (ordinal), match
  offset. Lines end with `\n` on every OS.

A summary (files scanned, skipped binary files, unreadable files, bytes scanned, finding count, elapsed ms) is
written to **stderr**.

### Exit codes

| Code | Meaning |
|---|---|
| 0 | No findings |
| 1 | Findings found |
| 2 | Usage error, unknown rule id, or root not found |

## Layout

```
SecretScan.slnx
src/SecretScan/                 CLI (net11.0;net10.0, no package references), assembly name "secretscan"
  Rules/                        Rule model and the static 14-rule table (original + translated regexes)
  Scanning/                     Detector (gitleaks algorithm), entropy, file enumeration/reading, scanner, output
tools/CorpusGen/                Deterministic synthetic corpus generator (net11.0, no packages)
tests/SecretScan.Tests/         xunit tests (net11.0)
tests/fixtures/                 Small fixture tree with synthetic dummy credentials (incl. .git dir and a binary file)
docs/RULES.md                   Rule table, translation notes, differences from Gitleaks
docs/gitleaks-rules-excerpt.toml  Verbatim excerpt of the Gitleaks default config (MIT)
docs/gitleaks-equivalent.toml   Gitleaks config with exactly these 14 rules
THIRD-PARTY-NOTICES.md          Gitleaks MIT license and what was adapted
bench/BenchRunner/              Interleaved out-of-process benchmark runner (wall/CPU/peak WS/stdout SHA-256)
bench/plans/, bench/scripts/    Benchmark plans and analysis scripts (stats, Speedscope/GC summaries, Gitleaks diff)
results/                        Raw benchmark CSVs, Speedscope profiles and notes per experiment (recorded; do not overwrite)
OVERNIGHT-RESULTS.md            Summary of the profiling, optimization and Gitleaks comparison results
.github/agents/                 The .NET Performance Engineer custom agent
.github/skills/                 The dotnet-performance-engineering skill (methodology + references)
presentation-assets/            Talk deck (slides.pdf), slide data, code before/after, recorded demo outputs, demo.ps1
docs/HISTORY.md                 Commit-by-commit story, original→public commit-id map, public-release redactions
global.json                     SDK pin (11.0.100, latestFeature roll-forward)
LICENSE                         MIT
```

All credentials in fixtures and tests are synthetic (generated from a seeded `Random`, or visibly fake with
`FAKE`/`DUMMY`/`0000` markers). `.gitattributes` marks `tests/fixtures/**` as `-text` so line endings (and therefore
fingerprints) stay byte-stable. Note that git cannot commit a directory named `.git`, so `tests/fixtures/.git/` only
exists in the working tree; the fixture test recreates it in its scratch copy.

## Build and test

```
dotnet build SecretScan.slnx -c Release
dotnet test SecretScan.slnx -c Release
```

Tests cover true positives for every rule, near misses, entropy and allowlists, `gitleaks:allow`, boundary and case
semantics, CRLF/multi-line/end-of-file cases, malformed input (invalid UTF-8, binary, empty, >1 MB lines, locked
files, missing roots), deterministic ordering, a fixture snapshot, the generated corpus, and regex equivalence (the
translated regexes agree with the originals on ASCII input and differ exactly on the documented Unicode cases; the
original regexes are checked verbatim against `docs/gitleaks-rules-excerpt.toml`). Test scratch files are written
under the test output directory.

## Synthetic corpus

```
dotnet run --project tools/CorpusGen -c Release -- <outDir> [--files 2000] [--seed 42] [--avg-kb 25]
    [--secret-rate 0.05] [--decoy-rate 0.05] [--display-root <path>] [--expected <file>]
```

Writes `--files` source-like files (`.cs`, `.js`, `.py`, `.json`, `.yaml`, `.md`) into nested directories, each
about `--avg-kb` KB (uniformly 0.5x–1.5x), with filler that triggers keyword gates (`token`, `key`, `secret`, `ey`, ...)
but is constructed so that it cannot match any rule. Dummy credentials for all 14 rules are planted round-robin at `--secret-rate` per
file (default 1 per 20 files), plus near-miss decoys (allowlisted, low-entropy, wrong length/case, missing delimiter or
boundary, `gitleaks:allow`, keyword-gate lookalikes). `expected-findings.txt` (default: inside `<outDir>`; it never
contains findings itself) is computed independently of the scanner, in the exact CLI output format, with paths
prefixed by `--display-root` (default: `<outDir>` as given). Output is fully determined by the arguments.

Example (~100 MB):

```
dotnet run --project tools/CorpusGen -c Release -- corpus-out --files 4000 --seed 1 --expected expected.txt
dotnet run --project src/SecretScan -c Release -f net11.0 -- corpus-out > actual.txt
# actual.txt and expected.txt are byte-identical
```

## Comparing with Gitleaks

[docs/gitleaks-equivalent.toml](docs/gitleaks-equivalent.toml) contains only these 14 rules, verbatim, with no
`[extend]`. The closest equivalent Gitleaks invocation is:

```
gitleaks dir <path> --config docs/gitleaks-equivalent.toml --max-decode-depth 0 --redact --no-banner --report-format json --report-path <file>
```

This equivalence was verified against Gitleaks 8.30.1 (see [results/09-gitleaks/notes.md](results/09-gitleaks/notes.md)
and [OVERNIGHT-RESULTS.md](OVERNIGHT-RESULTS.md) §7). Comparing (path, line, rule id) with
`bench/scripts/gitleaks-diff.ps1`, both tools report the same 97 findings on `corpus/runtime/src/libraries` and the
same 176 findings on the synthetic corpus (which also match the CorpusGen oracle). On `tests/fixtures`, Gitleaks
reports one extra finding, in `assets/blob.dat`, which SecretScan skips as binary by design. That verification also
benchmarked both tools. The equivalence holds only for these corpora, with decoding disabled. Known differences
(chunking of large files, MIME-based binary detection, name-based archive skipping, Unicode edge cases, the
github-pat path allowlist, ...) are listed in [docs/RULES.md](docs/RULES.md#differences-from-gitleaks).

## License notice

Licensed under the [MIT License](LICENSE). Rule definitions and detection semantics are adapted from Gitleaks
(MIT, Copyright (c) 2019 Zachary Rice); see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
