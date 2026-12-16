# E2 – `SearchValues<string>` keyword gate (before / after)

Talk: "AI Built the Tool. .NET Made It Fast." Status: **kept**, part of the final build.
The code is verbatim from git. `// …` marks omitted lines.

| | Revision | File | Lines |
|---|---|---|---|
| Before | `66e30af` (baseline; unchanged through E1 `fa0697d`) | `src/SecretScan/Scanning/Detector.cs` | 24, 27–32 |
| Before | `66e30af` | `src/SecretScan/Rules/Rule.cs` | 50–51 (`Keywords` doc) |
| After | `a3a48cf` perf(e2) | `src/SecretScan/Rules/Rule.cs` | 37 |
| After | `a3a48cf` | `src/SecretScan/Scanning/Detector.cs` | 50–64 |

`git diff a3a48cf HEAD -- src tests` is empty, so HEAD has the same lines.

## Before – lower-cased copy + one `Contains` per keyword (`66e30af`, Detector.cs 24–32)

```csharp
        var lowered = text.ToLowerInvariant();
        int[]? newlines = null;

        foreach (var rule in rules)
        {
            if (rule.Keywords.Count > 0 && !rule.Keywords.Any(k => lowered.Contains(k, StringComparison.Ordinal)))
            {
                continue;
            }
            // … rule.Regex.Match(text) loop
```

## After – one precomputed multi-string searcher per rule (`a3a48cf`)

`Rule.cs` line 37, built once per rule at startup:

```csharp
        KeywordSearch = keywords.Count > 0 ? SearchValues.Create(keywords.ToArray(), StringComparison.OrdinalIgnoreCase) : null;
```

`Detector.cs` lines 50–64, per file:

```csharp
        var useLoweredGate = text.AsSpan().ContainsAny(NonAsciiCaseFoldingToAscii);
        string? lowered = null;

        foreach (var rule in rules)
        {
            if (rule.KeywordSearch is { } keywords)
            {
                var pass = useLoweredGate
                    ? LoweredContainsKeyword(rule, lowered ??= text.ToLowerInvariant())
                    : text.AsSpan().ContainsAny(keywords);
                if (!pass)
                {
                    continue;
                }
            }
```

For the slide, the core change is line 59: `text.AsSpan().ContainsAny(keywords)`. The `useLoweredGate` fallback (lines 50, 57–58) is
the correctness fix explained in `kelvin-sign-correctness.md`. Show it there, or grey it out here.

## The .NET API and the algorithmic change

- **API [DOC]:** `SearchValues<T>` (`System.Buffers`) shipped in .NET 8 for `byte`/`char`. The string overload,
  `SearchValues.Create(ReadOnlySpan<string>, StringComparison)`, and `MemoryExtensions.ContainsAny(ReadOnlySpan<char>, SearchValues<string>)`
  shipped in **.NET 9** (Microsoft Learn monikers net-9.0+). **Not new in .NET 11.**
- **Before:** for every file, one full lower-cased copy (`ToLowerInvariant`, a new string the size of the file), then up to *k* separate
  `Contains` scans per rule.
- **After:** no copy. Each rule's keywords are analysed once at startup, and `ContainsAny` does a single vectorized, case-insensitive pass over the original text.
  The profile shows which strategies the runtime picked [MEASURED, `results\06-profile-current\cur-real.speedscope.json`]:
  `SingleStringSearchValuesPackedThreeChars` (single-keyword rules) and `AsciiStringSearchValuesTeddyBase` (multi-keyword rules).
  Together these frames are about 3 % of CPU-sampled time (exclusive, `speedscope-top.ps1 -CpuOnly`).

## Measured effect [MEASURED] – `results\05b-e2-keywords\raw.csv`, one session, 9 runs, .NET 11.0.1, E1 → E2

| Real corpus | E1 `fa0697d` | E2 `a3a48cf` | Δ |
|---|---|---|---|
| Wall ms median [min–max] | 1147.1 [1108.2–1254.5] | 1116.0 [1081.1–1168.6] | −2.7 % (ranges overlap: noise) |
| User CPU ms | 1687.5 | 1343.8 | **−20.4 %** |
| Kernel CPU ms | 3140.6 | 3125.0 | ≈ 0 |

- Output is identical (SHA `647994b5ee74` / `ed2c7941b116` in every run); 191/191 tests pass (`results\05b-e2-keywords\tests.txt`).
- **Do not quote:**
  - The synthetic-corpus "CPU −26.5 %": user CPU there rose 437.5 → 453.1 ms, so the drop is kernel-time noise.
  - The peak working-set drop: noisy across sessions.

## Speaker notes

1. Gitleaks skips a rule's regex unless the file contains one of its keywords. The AI baseline did this literally: lower-case the whole file,
   then call `Contains` once per keyword. That's correct, but it allocates a full copy of every file and rescans the text many times.
2. `SearchValues<string>` (since .NET 9) is the BCL's answer to "find any of these strings": you build it once, and the runtime picks a
   vectorized algorithm for that keyword set (the profile shows the packed and Teddy implementations). The scan becomes
   one case-insensitive pass with no allocation.
3. The result: user CPU on the real corpus fell 20 %, but wall time didn't move beyond noise. After E1, the scan waits on the kernel
   (kernel time ≈ two-thirds of process CPU: 3125.0 of 4656.2 ms, dominated by CreateFile/ReadFile/CloseHandle). Saving user-mode CPU on 16 parallel workers doesn't shorten the critical path.
4. Takeaway: a real CPU win is not automatically a latency win. Profile to find what bounds the wall clock before you celebrate.
5. Runtime note, kept separate from this slide: the same E2 binary spends far less sampled time in `ContainsAny` on .NET 11 than on .NET 10
   (1,000.8 vs 212.6 ms, single trace each, `results\07-net10-vs-net11`). The cause is an undocumented [HYPOTHESIS]; don't present it as a
   .NET 11 SearchValues feature.
