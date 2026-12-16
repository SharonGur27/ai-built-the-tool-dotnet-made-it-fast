# E1 – Parallel file scanning (before / after)

Talk: "AI Built the Tool. .NET Made It Fast." Status: **kept**, part of the final build.
The code is verbatim from git. `// …` marks omitted lines; nothing else was changed.

| | Revision | File | Lines |
|---|---|---|---|
| Before | `66e30af` (AI-generated functional baseline) | `src/SecretScan/Scanning/Scanner.cs` | 50–79 (`ScanFiles` loop) |
| After | `fa0697d` perf(e1) | `src/SecretScan/Scanning/Scanner.cs` | 50–84 (`ScanFiles`), 90–112 (`ScanOne`, `FileOutcome`) |

`git diff fa0697d HEAD -- src/SecretScan/Scanning/Scanner.cs` is empty, so HEAD has the same lines.
The file ordering above both excerpts (lines 45–48, `OrderBy(RootIndex).ThenBy(RelativePath, Ordinal)`) is unchanged.

## Before – sequential (`66e30af`, Scanner.cs 50–79)

```csharp
        var result = new ScanResult();
        foreach (var file in ordered)
        {
            ReadStatus status;
            string text;
            long length;
            try
            {
                status = FileContentReader.Read(file.FullPath, out text, out length);
            }
            // … (lines 60–71: catch → FilesUnreadable++/_warn; Binary → FilesSkippedBinary++)

            result.FilesScanned++;
            result.BytesScanned += length;
            foreach (var detection in Detector.Detect(text, _rules))
            {
                result.Findings.Add(new Finding(file, detection));
            }
        }
```

## After – parallel work, ordered merge (`fa0697d`, Scanner.cs 50–84)

```csharp
        // Files are read and scanned concurrently (each file is independent; Regex instances are
        // thread-safe), but every per-file outcome is stored at the file's index and merged in
        // order afterwards, so findings, counters and warnings are identical to a sequential scan.
        var outcomes = new FileOutcome[ordered.Count];
        Parallel.For(
            0,
            ordered.Count,
            new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            i => outcomes[i] = ScanOne(ordered[i]));

        var result = new ScanResult();
        for (var i = 0; i < ordered.Count; i++)
        {
            var file = ordered[i];
            var outcome = outcomes[i];
            // … (lines 65–79: Error → FilesUnreadable++/_warn; Binary → skip; counters)
            foreach (var detection in outcome.Detections!)
            {
                result.Findings.Add(new Finding(file, detection));
            }
        }
```

Worker body (`fa0697d`, Scanner.cs 90–112, condensed):

```csharp
    private FileOutcome ScanOne(FileEntry file)
    {
        // … (lines 92–107: same read / catch / binary check as before, returning a FileOutcome)
        return new FileOutcome(status, length, Detector.Detect(text, _rules), null);
    }

    private readonly record struct FileOutcome(ReadStatus Status, long Length, List<Detection>? Detections, string? Error);
```

## What to highlight on the slide

- **Worker scheduling:** `Parallel.For` over file indexes, capped at `Environment.ProcessorCount` (16 on the demo machine).
  The profile of the final build shows the work running in `TaskReplicator+Replica.Execute` (97.2 % of CPU-sampled time, inclusive;
  `bench\scripts\speedscope-top.ps1 results\06-profile-current\cur-real.speedscope.json -CpuOnly`).
- **Thread safety without locks:**
  - Each worker writes only its own slot, `outcomes[i]`.
  - The workers share only read-only state: the `_rules` list and the compiled `Regex` instances (safe for concurrent matching) [DOC].
  - `Detector.Detect` is static and allocates its own `List<Detection>`.
  - The shared `ScanResult` and the `_warn` callback are touched only in the single-threaded merge loop.
- **Deterministic output:** files are sorted before scanning, and the outcomes are merged in index order. Stdout is therefore byte-identical to the sequential
  version: SHA `647994b5ee74` (real) and `ed2c7941b116` (synthetic, equal to `corpus\synthetic-expected.txt`) in every run
  (`results\04-e1-parallel\raw.csv`, `results\05b-e2-keywords\raw.csv`).

## Measured effect [MEASURED] – `results\05b-e2-keywords\raw.csv`, one session, 9 runs, real corpus, .NET 11.0.1

| | Wall ms median [min–max] | Process CPU ms | User ms | Kernel ms |
|---|---|---|---|---|
| Baseline `66e30af` | 3098.6 [3012.3–4304.8] | 2515.6 | 953.1 | 1531.2 |
| E1 `fa0697d` | 1147.1 [1108.2–1254.5] | 4765.6 | 1687.5 | 3140.6 |

Wall time −63.0 %; total CPU +89 %, mostly kernel time (+1609 ms). The earlier, separate session in `results\04-e1-parallel` (7 runs) gives
the same picture: 3436.0 → 1276.0 ms wall, CPU 2843.8 → 5187.5 ms.

## Speaker notes

1. The AI-written baseline was correct but read and scanned 25,226 files one after another. Each file is independent, so the
   fix is a textbook data-parallel loop. The only design constraint was keeping the output byte-identical.
2. The trick is "parallel work, sequential merge". Workers never touch shared mutable state; they fill `outcomes[i]`, and a plain
   `for` loop merges results in the same sorted order. No locks, no `ConcurrentBag`, deterministic output.
3. Why wall time fell while CPU rose: the baseline was already ~81 % CPU-busy (2.5 s CPU in 3.1 s wall), about 61 % of it kernel
   time opening, reading and closing files. Spreading that work over 16 hardware threads cuts wall time by 63 %, but the
   machine does *more* total work: kernel CPU doubled.
   - Likely causes [HYPOTHESIS, not isolated]: contention in the file-system/filter-driver path when many threads open files at
     once, plus thread-pool and partitioning overhead.
4. Takeaway: parallelism buys latency with extra CPU. It's the right trade for an interactive CLI on a 16-thread laptop, but measure
   CPU too, not just the stopwatch.
5. This is a general .NET technique (`Parallel.For` has existed since .NET Framework 4); nothing here is .NET 11-specific.
