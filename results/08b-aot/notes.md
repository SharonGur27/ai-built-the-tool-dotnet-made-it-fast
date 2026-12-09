# 08b – Native AOT (net11.0, win-x64) vs framework-dependent final build

Purpose: Phase 4 retry after the MSVC C++ tools were installed. Source = master 26984eb (src identical to a3a48cf,
i.e. E1 + E2; E3 rejected). No project-file changes; net11-only selected on the command line.

## Build
```powershell
$src="$env:USERPROFILE\.nuget\packages"
dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 -p:PublishAot=true -p:TargetFrameworks=net11.0 `
  -o artifacts\aot-net11-26984eb --source $src -p:RestoreSources=$src
```
Restore came only from the local cache ("All projects are up-to-date for restore"), and publish exited with 0. Full log: `publish.log`.
**Trim/AOT warnings: none** — the log has 0 IL2xxx/IL3xxx lines and 0 warnings of any kind. [MEASURED]

Sizes [MEASURED]:
- AOT `secretscan.exe`: 2,688,512 bytes, self-contained. The `.pdb` (13,725,696 bytes) is not needed at run time.
- Framework-dependent publish folder (`artifacts\final-net11-ec387c8`): 142,451 bytes total, but it also needs the
  shared runtime. `Microsoft.NETCore.App\11.0.1` is 86,746,543 bytes on disk.

## Correctness (stdout SHA-256, hashed in memory; output is redacted by design) [MEASURED]
| input | AOT | FD final | same | exit |
|---|---|---|---|---|
| corpus/runtime/src/libraries | 647994B5EE74 | 647994B5EE74 | yes | 1/1 |
| corpus/synthetic | ED2C7941B116 | ED2C7941B116 | yes (= corpus/synthetic-expected.txt) | 1/1 |
| tests/fixtures | 8648EC2861E3 | 8648EC2861E3 | yes (19 findings, 11 files, 1 binary skipped) | 1/1 |
| --list-rules | 3FB091DCF842 | 3FB091DCF842 | yes | 0/0 |
| --help | D3810FB121B5 | D3810FB121B5 | yes | 0/0 |
| corpus/empty | E3B0C44298FC | E3B0C44298FC | yes | 0/0 |

## Regex engine under AOT
- [DOC] Microsoft Learn, "Regular expression source generators": `RegexOptions.Compiled` uses Reflection.Emit `DynamicMethod`s,
  and "on such systems [that don't permit dynamically generated code], Compiled becomes a no-op".
- [MEASURED] The AOT exe contains `RegexInterpreter` but no `RegexCompiler`, `CompiledRegexRunner`, `DynamicMethod` or
  `ILGenerator` strings (in either the exe or the pdb). The compiler was trimmed away, so all 14 rules run on the interpreter.
- No profile of the AOT build: dotnet-trace cannot attach to it ("the target app failed to connect to the diagnostics port").
  EventPipe/diagnostic-port support is not part of this AOT build, and I did not make a separate diagnostic build
  (that would be a different binary). See `dotnet-trace-aot-failure.txt`.
- Effect, assessed from the benchmark: user CPU is no higher under AOT (real 1437.5 vs 1625.0 ms; synthetic 484.4 vs 562.5 ms).
  [MEASURED] The interpreter's per-match cost is therefore not visible at this granularity. This is consistent with regex
  being < 1% of sampled time in the JIT builds (results/06, 07). [HYPOTHESIS] The interpreter would matter if many
  files passed the keyword gate and regex became a hotspot.

## Benchmark (BenchRunner, plan `bench\plans\08b-aot.json`, warmup 1, 9 runs, interleaved; results in `bench\`)
```powershell
.\artifacts\benchrunner\BenchRunner.exe bench\plans\08b-aot.json results\08b-aot\bench
.\bench\scripts\raw-stats.ps1 results\08b-aot\bench\raw.csv
```
| variant | wall ms | CPU ms | user ms | kernel ms | peak WS MB |
|---|---|---|---|---|---|
| fd-real | 1330.2 [1288.2–1594.8] | 5531.2 [5078.1–7546.9] | 1625.0 | 4015.6 | 203.2 [142.0–260.4] |
| aot-real | 1049.3 [983.4–1167.7] | 5343.8 [4390.6–5625.0] | 1437.5 | 3703.1 | 184.0 [137.7–229.0] |
| fd-synth | 685.2 [610.6–811.1] | 1312.5 [875.0–1671.9] | 562.5 | 781.2 | 49.7 [49.3–50.3] |
| aot-synth | 353.9 [330.1–389.1] | 1046.9 [625.0–1296.9] | 484.4 | 562.5 | 28.9 [28.3–29.4] |
| fd-empty | 405.2 [359.9–442.4] | 78.1 | 46.9 | 31.2 | 27.6 |
| aot-empty | 84.9 [76.5–100.4] | 15.6 | 15.6 | 0.0 | 10.2 |
| fd-help | 373.6 [308.3–431.2] | 62.5 | 31.2 | 46.9 | 24.0 |
| aot-help | 89.0 [83.4–97.1] | 15.6 | 15.6 | 0.0 | 8.9 |

Change for AOT vs FD (same session):

| input | wall | WS | ranges |
|---|---|---|---|
| empty | −79% (−320 ms) | −63% | — |
| --help | −76% (−285 ms) | — | — |
| real | −21% (−281 ms) | −9% | do not overlap |
| synthetic | −48% (−331 ms) | −42% | do not overlap |

Interpretation: the absolute wall saving on full scans (≈280–330 ms) matches the startup saving (≈285–320 ms). [MEASURED]
The AOT win therefore comes from removing host/runtime startup (and the ~240 ms startup wait identified in
results/06), not from faster scanning. Kernel I/O still dominates the scan itself.

Caveat: the FD real-corpus kernel CPU in this session (4015.6 ms) is higher than in results/07 (3265.6 ms), which
shows session drift. Only the within-session comparison above is valid.
