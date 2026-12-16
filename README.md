# SecretScan

A small, dependency-free C# secret-scanning CLI inspired by [Gitleaks](https://github.com/gitleaks/gitleaks).
It scans local files with 14 rules adapted from the Gitleaks default configuration and reproduces Gitleaks'
detection semantics (keyword gating, secret groups, entropy, allowlists, `gitleaks:allow`) with RE2-equivalent
regular expressions. See [docs/RULES.md](docs/RULES.md) for the rules and every known difference from Gitleaks.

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
results/                        Raw benchmark CSVs, traces and notes per experiment
OVERNIGHT-RESULTS.md            Summary of the profiling, optimization and Gitleaks comparison results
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

Rule definitions and detection semantics are adapted from Gitleaks (MIT, Copyright (c) 2019 Zachary Rice); see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
