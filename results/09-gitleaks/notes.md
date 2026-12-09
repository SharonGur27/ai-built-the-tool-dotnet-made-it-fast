# 09 – Gitleaks 8.30.1 vs SecretScan (baseline, optimized, Native AOT)

Purpose: Phase 5. Compare A. Gitleaks, B. the AI-generated C# baseline (`artifacts\baseline-net11`, commit 66e30af),
C. the optimized C# build (`artifacts\final-net11-ec387c8`, source = a3a48cf), and D. Native AOT (`artifacts\aot-net11-26984eb`,
same source). All runs use the same working directory (the repo root) and the same relative paths.

Gitleaks: `C:\Users\<user>\AppData\Local\Microsoft\WinGet\Packages\Gitleaks.Gitleaks_Microsoft.Winget.Source_8wekyb3d8bbwe\gitleaks.exe`
(`gitleaks version` → 8.30.1; 22,575,104 bytes). It logs "using github.com/wasilibs/go-re2 regex engine".

## Equivalence of the inputs
- Config: `docs/gitleaks-equivalent.toml`. It has the 14 rules verbatim, no `[extend]` and no global allowlist.
- No `.gitleaksignore` or `.gitleaks.toml` files exist in the repo, and `GITLEAKS_CONFIG`/`GITLEAKS_CONFIG_TOML` are unset.
- `--max-decode-depth 0` turns off decoding, which SecretScan does not implement.
- `--max-target-megabytes` has no default. [DOC, gitleaks v8.30.1 `sources/files.go`] A file is skipped only if
  `MaxFileSize > 0`, so no file was skipped for size.
- `--max-archive-depth` defaults to 0, which means archives are skipped, not scanned (see scope differences below).

## 1. Correctness / equivalence (done first)
Commands (redacted reports only; full logs in `reports\*.log.txt`):
```powershell
$g='...\gitleaks.exe'
& $g dir corpus/synthetic --config docs/gitleaks-equivalent.toml --max-decode-depth 0 --redact --no-banner --report-format json --report-path results/09-gitleaks/reports/synth.redacted.json
& $g dir corpus/runtime/src/libraries ... --report-path results/09-gitleaks/reports/real.redacted.json
& $g dir corpus/empty ... --report-path results/09-gitleaks/reports/empty.redacted.json
& $g dir tests/fixtures ... --report-path results/09-gitleaks/reports/fixtures.redacted.json
.\bench\scripts\gitleaks-diff.ps1 -SecretScanOut <secretscan stdout> -GitleaksJson <report>
```
I checked every stored report: all `Secret` fields are "REDACTED", and the rest of each `Match` is at most one
delimiter character.

Tuple diff on (path with `/`, StartLine, RuleID), compared as multisets [MEASURED]:

| corpus | SecretScan | Gitleaks | only SecretScan | only Gitleaks |
|---|---|---|---|---|
| real (`corpus/runtime/src/libraries`) | 97 | 97 | 0 | 0 |
| synthetic | 176 | 176 | 0 | 0 |
| synthetic oracle (`corpus/synthetic-expected.txt`) vs Gitleaks | 176 | 176 | 0 | 0 |
| empty | 0 | 0 | 0 | 0 |
| tests/fixtures (extra check) | 19 | 20 | 0 | 1 |

Secret-level check (real and synthetic): I ran Gitleaks **unredacted** with `--report-path -` and `--log-level error`.
Its stdout went into a PowerShell in-memory variable. For each finding I computed the UTF-8 byte length and the first 8
hex chars of SHA-256 (the same `len`/`fp` that SecretScan prints), then dropped the variables. Nothing unredacted was
written to disk or console; stderr was 0 chars.
Result: **97/97 and 176/176 findings have identical len and fp** [MEASURED]. The secrets are byte-identical,
not just the locations.

The four SecretScan builds (B, C, D) produce byte-identical stdout (SHA `647994b5ee74` real, `ed2c7941b116` synthetic),
both in the benchmark below and in results/08b.

### Scope differences (none changed any finding on these corpora)
Classified per file for the real corpus, using `--log-level trace` (logs kept in memory, only paths extracted) [MEASURED].
25,306 files on disk:

| SecretScan | Gitleaks | files | bytes | explanation (docs/RULES.md "Global") |
|---|---|---|---|---|
| scanned | scanned | 25,106 | 327,629,894 | — |
| binary (NUL in first 8000 bytes) | scanned (MIME says text-ish) | 55 | 2,068,540 | "Binary detection" (.png, .res, .nlp, .upsmap, UTF-16 .xml/.xsd, …) |
| binary | skipped: `application/vnd.microsoft.portable-executable` | 25 | 126,464 | "Binary detection" |
| scanned | skipped: "skipping archive: exceeds max archive depth" | 117 | 612,164 | **not documented in RULES.md** (see below) |
| scanned | skipped: empty file | 3 | 0 | none (empty files cannot contain findings) |

Byte totals reconcile exactly:
- Gitleaks: 327,629,894 + 2,068,540 = **329,698,434**, which matches its "scanned ~329698434 bytes".
- SecretScan: 327,629,894 + 612,164 = **328,242,058**, which matches its summary.

**Archive mis-identification.** The 117 files are plain text, for example `Directory.Build.targets` (18), `settings.targets` (11),
`ZipFileExtensions.*.cs`, `System.Formats.Tar.csproj`, `*.Browser.cs` and `System.IO.Compression.Brotli.*`. The list is
in `real-gitleaks-archive-skipped-paths.txt`.
- [DOC, gitleaks v8.30.1 `sources/file.go` line 53] Gitleaks calls `archives.Identify(ctx, s.Path, nil)` with no stream,
  so identification is by file name only.
- [HYPOTHESIS] Names containing `.tar`, `.zip` or `.br` are taken as archives, and with `--max-archive-depth 0` they are
  skipped. Gitleaks therefore silently does not scan 117 source files here.
- This is a real scope difference that is not covered by RULES.md. It did not change any finding because none of
  those files contain a match.

**Fixtures:** Gitleaks reports one extra finding, `tests/fixtures/assets/blob.dat:1 aws-access-token`. SecretScan skips
`blob.dat` as binary (NUL in the first 8000 bytes), while Gitleaks' MIME check scans it. This is the documented
"Binary detection" difference, which is what the fixture is designed to show.
- Gitleaks also walks `tests/fixtures/.git/config`; SecretScan skips `.git` directories. There was no finding there.
- Gitleaks skips `empty.txt` (empty).

**Incident (disclosed).** The fixtures run at `--log-level trace` printed Gitleaks' "skipping finding" trace lines.
Those lines include the raw values of 5 allowlisted/low-entropy fixture strings: `--redact` does not apply to trace
logs. The values are the dummy fixture placeholders in `tests/fixtures` (e.g. AWS's documented example key ending in
`EXAMPLE`), not real credentials. They appeared once on the agent console, and I deleted the log file
(`reports\fixtures.trace-log.txt`) immediately; it was never committed. The real and synthetic trace runs had no such
lines (checked: 0 `finding=` occurrences), and none of the files kept in this folder contain `finding=`.
Lesson: never use `--log-level trace/debug` for Gitleaks on content with secrets.

**Verdict: EQUIVALENT on these corpora.** The finding sets are identical on real and synthetic, including secret len and
fingerprint, and both equal the synthetic oracle. The two scanners still differ semantically in general:
- binary/MIME detection (fixtures prove it);
- name-based archive skipping;
- `.git` directory handling;
- ~100 KB fragmenting and decoding (disabled here);
- RE2 vs .NET Unicode case-folding edge cases (long s U+017F);
- the octokit path allowlist;
- Gitleaks' report order is non-deterministic (see below).

## 2. Performance
Plan `bench\plans\09-gitleaks.json` (warmup 1, 9 runs, interleaved round-robin).
```powershell
.\artifacts\benchrunner\BenchRunner.exe bench\plans\09-gitleaks.json results\09-gitleaks\bench
.\bench\scripts\raw-stats.ps1 results\09-gitleaks\bench\raw.csv
```
Gitleaks args: `dir <path> --config docs/gitleaks-equivalent.toml --max-decode-depth 0 --redact --no-banner --report-format json --report-path -`.
The redacted JSON goes to stdout, so all variants write their report to stdout.

| variant | wall ms | CPU ms | user ms | kernel ms | peak WS MB |
|---|---|---|---|---|---|
| A-gitleaks-real | 7226.6 [6736.2–7601.1] | 20140.6 [18718.8–20890.6] | 9062.5 | 10953.1 | 67.8 [63.2–75.9] |
| B-baseline-real | 3700.0 [3289.3–4040.6] | 3187.5 [2843.8–3531.2] | 1203.1 | 1921.9 | 234.2 [233.6–235.7] |
| C-final-real | 1257.2 [1202.7–1400.4] | 5328.1 [5078.1–5687.5] | 1375.0 | 3890.6 | 175.6 [143.8–244.4] |
| D-aot-real | 972.2 [947.4–1034.7] | 5609.4 [5296.9–5890.6] | 1609.4 | 3859.4 | 190.2 [125.1–234.5] |
| A-gitleaks-synth | 1351.7 [1303.2–1484.4] | 5390.6 [4406.2–5828.1] | 3015.6 | 2125.0 | 65.3 [60.9–76.5] |
| B-baseline-synth | 960.7 [897.1–1110.6] | 734.4 [687.5–968.8] | 281.2 | 453.1 | 46.6 [46.3–48.1] |
| C-final-synth | 608.5 [559.5–695.8] | 1234.4 [1015.6–1421.9] | 531.2 | 687.5 | 49.2 [48.7–50.2] |
| D-aot-synth | 320.4 [297.8–339.9] | 1093.8 [937.5–1468.8] | 453.1 | 671.9 | 29.1 [28.3–29.6] |
| A-gitleaks-empty | 392.7 [361.4–414.0] | 234.4 | 171.9 | 78.1 | 45.3 |
| B-baseline-empty | 328.5 [299.0–371.2] | 78.1 | 46.9 | 31.2 | 27.0 |
| C-final-empty | 341.2 [300.3–422.6] | 78.1 | 31.2 | 31.2 | 27.4 |
| D-aot-empty | 77.1 [68.1–86.0] | 15.6 | 0.0 | 15.6 | 9.9 |

Bytes scanned and findings:
- Real: Gitleaks 329,698,434 B / 97 findings; SecretScan 328,242,058 B / 97 findings.
- Synthetic: both 102,783,182 B / 176 findings.

Executable size:

| build | size |
|---|---|
| gitleaks.exe | 22,575,104 B, self-contained |
| D (AOT exe) | 2,688,512 B |
| C (FD publish folder) | 142,451 B + shared runtime 11.0.1 (86,746,543 B) |
| B (FD publish folder) | 138,727 B + shared runtime |

Ratios, same session [MEASURED]:

| corpus | A vs D (wall) | A vs C (wall) | A vs B (wall) | CPU, A vs C/D |
|---|---|---|---|---|
| real | 7.4× | 5.7× | 2.0× | 3.8× / 3.6× more |
| synthetic | 4.2× | 2.2× | — | — |

Gitleaks uses the least memory on the real corpus (67.8 MB vs 175–234 MB): it reads files in 100 KB chunks, while
SecretScan reads whole files. Gitleaks' startup on the empty corpus is 392.7 ms with 234 ms CPU. [HYPOTHESIS] Part of
that CPU is setting up the wasm-based go-re2 engine; it was not profiled.

Gitleaks concurrency [DOC, gitleaks v8.30.1 source]:
- `sources/files.go` walks the tree with a single `filepath.WalkDir`.
- Each file is processed in a goroutine through a `semgroup` created in `detect/detect.go` as `semgroup.NewGroup(ctx, 40)`,
  so at most 40 files are in flight.
- Files are read in 100 KB chunks (`sources/file.go`, `defaultBufferSize = 100 * 1_000`).
- I did not determine GOMAXPROCS (presumably the default, 16 logical CPUs here) [HYPOTHESIS].

Notes and anomalies:
- **Non-deterministic report order.** Gitleaks' stdout SHA differs between runs on synthetic (9 distinct hashes in 9 runs;
  real had 1 distinct hash in 9 runs, and empty had 1) because
  concurrent workers report in a non-deterministic order. Correctness is established by the set comparison in section 1,
  not by the hash. SecretScan's output is deterministic.
- **Slow warmup.** The warmup run of A-gitleaks-real took 36,869 ms (CPU 28,000 ms) vs a 7.2 s median, and the whole
  warmup round took about 12 minutes. This is the same kind of cold first-run effect seen earlier in the night; the
  cause is not determined [HYPOTHESIS: cold file cache or security scanning of a newly-run binary]. Warmups are excluded.
- **Not profiled.** I did not profile where Gitleaks spends its 9 s of user CPU. Its `--diagnostics cpu` option exists
  but was not used.

Labelling: the findings are identical on these corpora, so the speed comparison is between equivalent result sets.
Gitleaks still does slightly different work: it scans 55 more binary-ish files and skips 117 text files, and its
design (chunking, generic decoding support, the RE2/wasm engine) targets a broader use-case. Treat the numbers as "this
workload, these 14 rules", not as a general claim.
