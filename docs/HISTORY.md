# Experiment history and public-release notes

## Engineering story (commit by commit)

The project was built and optimized in one overnight run by AI agents. The baseline was written by a
general-purpose agent without performance guidance. The `performance-engineer` agent
(`.github/agents/performance-engineer.agent.md`) then profiled it and ran the experiments. Every commit below is the
original commit, with its original author, timestamps and message. The source code at each commit is unchanged
(see "What changed in the public history" below).

| Public | Original | Step | Outcome |
|---|---|---|---|
| `b243e41` (tag `baseline`) | `66e30af` | Functional MVP: 14 Gitleaks rules, `detect.go` semantics, 167 tests, CorpusGen, BenchRunner | correct but sequential |
| `91179f0` | `03e7e86` | Baseline measurements, CPU profiles, GC counters, startup attribution | kernel-I/O bound; regex < 1 % |
| `bc46072` | `fa0697d` | **E1** parallel per-file scan with deterministic ordered merge | **kept**: real −63 % wall |
| `fd14159` | `a3a48cf` | **E2** `SearchValues<string>` keyword gate + exact fallback (Kelvin-sign fix) | **kept**: user CPU −20 %, wall within noise |
| `bb8dfb4` | `ec387c8` | Profile of the E2 revision (hotspots, allocations, startup floor) | evidence only |
| `62309db` (branch `experiments/e3-pooled-buffers-rejected`) | `4575983` | **E3** `ArrayPool` buffers + span-based matching | **rejected**: −75 % allocations, no wall-time win |
| `7198f05` | `6e3a6bd` | E3 measurements recorded on `master` | evidence only |
| `79a7326` | `e415427` | Same code on .NET 10 vs .NET 11, with profiles | CPU −17 to −24 %, wall −4 to −7 % |
| `8b58943` | `76874c9` | First Native AOT attempt (blocked: no MSVC tools) | blocked |
| `3a58833` | `26984eb` | First final report | – |
| `15c40e4` | `a18d980` | **Native AOT** build: equivalence and AOT vs framework-dependent benchmark | startup −79 %, 2.7 MB exe |
| `dc20f2a` | `50a5786` | Gitleaks 8.30.1 equivalence and benchmark | identical findings on both corpora |
| `f69eba8` | `281b580` | Final `OVERNIGHT-RESULTS.md` | – |

Later commits on `master` add documentation corrections, the presentation assets and this public-release
preparation. They do not change the scanner source code or any recorded measurement.

`OVERNIGHT-RESULTS.md`, `presentation-assets/MANIFEST.md`, `results/**/notes.md`, commit messages and the
`artifacts\<name>-<sha>` folder names cite the **original** commit ids. Use the table above to translate them.
`git diff b243e41 fd14159 -- src` shows the complete optimization (E1 + E2).
`git diff fd14159 62309db -- src` shows the rejected E3 change.

## What changed in the public history

The original repository was private and was created on a work machine. Before publication, a copy of its history
was filtered (`git filter-branch`). The original repository was not modified. The filter made only these changes:

1. **Redacted local identifiers** in text files. These changes were byte-for-byte replacements only:
   - the machine name → `<host>` (BenchRunner `summary.md` header lines);
   - the Windows user profile path → `C:\Users\<user>` (`results/08-aot/attempt*.txt`, `results/09-gitleaks/notes.md`,
     Gitleaks path in the `09-gitleaks` plan);
   - the absolute repository path → `<repo>` (bench plans, recorded `plan.json` files, test logs, publish log).
2. **Removed binary EventPipe traces** (`*.nettrace`, `*.etlx`, about 14 MB). They embed absolute local paths and
   machine-specific module lists. The CPU profiles remain available as `*.speedscope.json` exports from the same
   traces. The GC numbers derived from the removed `*-gcverbose.nettrace` traces are recorded in the corresponding
   `notes.md` files. The removed files, with the first 16 hex characters of their SHA-256, were:

   | SHA-256 (16) | Bytes | Path |
   |---|---|---|
   | `c97d7d41ee877f13` | 1,087,514 | `results/02-profile/base-real.nettrace` |
   | `bce131ae923699a3` | 2,190,931 | `results/02-profile/base-real.nettrace.etlx` |
   | `74098e3a98f1df8a` | 823,634 | `results/02-profile/base-synth.nettrace` |
   | `20a8765128c7f8ef` | 919,690 | `results/02-profile/base10-synth.nettrace` |
   | `33ce20fe0cbbff90` | 1,382,326 | `results/06-profile-current/cur-real-gcverbose.nettrace` |
   | `e6becc52f6dd391a` | 911,366 | `results/06-profile-current/cur-real.nettrace` |
   | `c5552189f6c2d568` | 816,302 | `results/06-profile-current/cur-synth.nettrace` |
   | `3925c5b9fe8d5525` | 741,494 | `results/06b-e3-pooled-buffers/e3-real-gcverbose.nettrace` |
   | `ef71bcf7a92b3aae` | 1,425,878 | `results/07-net10-vs-net11/profile/net10-real-gcverbose.nettrace` |
   | `ace6f6a9c7f2e202` | 941,166 | `results/07-net10-vs-net11/profile/net10-real.nettrace` |
   | `4f0f7a3f315ccb0a` | 1,387,878 | `results/07-net10-vs-net11/profile/net11-real-gcverbose.nettrace` |
   | `859578b739d99f8d` | 926,890 | `results/07-net10-vs-net11/profile/net11-real.nettrace` |

3. **Removed `Copilot-Session:` trailers** from commit messages. These are internal tool session ids. The
   `Co-authored-by: Copilot` trailers were kept.

No measurement value, summary statistic, source file or test was changed. Authors and timestamps were preserved.
Because the content changed, every commit id changed (see the table above).

The `bench/plans/*.json` files were later made portable: they now use repo-relative executable paths,
`"workdir": "."`, and `gitleaks.exe` from `PATH`. The exact plans that were executed are kept, with the
placeholders above, as `results/**/plan.json`.

## Not published

| Item | Reason | How to recreate |
|---|---|---|
| `corpus/runtime` (dotnet/runtime clone, ≈330 MB) | third-party source and too large | `git clone https://github.com/dotnet/runtime corpus/runtime` and `git -C corpus/runtime checkout de165c0788fcf53afe76ebed23f1d10d075140d6` |
| `corpus/synthetic` (≈100 MB) and `corpus/synthetic-expected.txt` | generated | `dotnet run --project tools/CorpusGen -c Release -- corpus/synthetic --files 4000 --seed 1 --expected corpus/synthetic-expected.txt` |
| `artifacts/` (published binaries, including a 15 MB Native AOT folder) | build output | see "Reproduce" in `README.md` |
| `*.nettrace` / `*.etlx` traces | see above | `dotnet-trace collect` (commands in each `results/*/notes.md`) |
