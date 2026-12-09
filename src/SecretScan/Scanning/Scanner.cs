using System.Diagnostics;
using SecretScan.Rules;

namespace SecretScan.Scanning;

public sealed class ScanResult
{
    public List<Finding> Findings { get; } = [];

    public int FilesScanned { get; set; }

    public int FilesSkippedBinary { get; set; }

    public int FilesUnreadable { get; set; }

    public long BytesScanned { get; set; }

    public long ElapsedMilliseconds { get; set; }
}

public sealed class Scanner
{
    private readonly IReadOnlyList<Rule> _rules;
    private readonly Action<string> _warn;

    public Scanner(IReadOnlyList<Rule> rules, Action<string> warn)
    {
        _rules = rules;
        _warn = warn;
    }

    public ScanResult Scan(IReadOnlyList<ScanRoot> roots)
    {
        var files = roots.SelectMany((root, index) => FileEnumerator.Enumerate(index, root, _warn));
        return ScanFiles(files);
    }

    /// <summary>
    /// Scans the given files in deterministic order (root index, then ordinal relative path),
    /// regardless of the order in which they are supplied.
    /// </summary>
    public ScanResult ScanFiles(IEnumerable<FileEntry> files)
    {
        var stopwatch = Stopwatch.StartNew();
        var ordered = files
            .OrderBy(f => f.RootIndex)
            .ThenBy(f => f.RelativePath, StringComparer.Ordinal)
            .ToList();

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
            if (outcome.Error is not null)
            {
                result.FilesUnreadable++;
                _warn($"cannot read '{file.DisplayPath}': {outcome.Error}");
                continue;
            }

            if (outcome.Status == ReadStatus.Binary)
            {
                result.FilesSkippedBinary++;
                continue;
            }

            result.FilesScanned++;
            result.BytesScanned += outcome.Length;
            foreach (var detection in outcome.Detections!)
            {
                result.Findings.Add(new Finding(file, detection));
            }
        }

        result.ElapsedMilliseconds = stopwatch.ElapsedMilliseconds;
        return result;
    }

    private FileOutcome ScanOne(FileEntry file)
    {
        ReadStatus status;
        char[]? chars;
        int charCount;
        long length;
        try
        {
            // Pooled buffers: no per-file byte[] or string (results/06: ~1 GB allocated per real-corpus run).
            status = FileContentReader.ReadPooled(file.FullPath, out chars, out charCount, out length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new FileOutcome(default, 0, null, ex.Message);
        }

        if (status == ReadStatus.Binary)
        {
            return new FileOutcome(status, length, null, null);
        }

        try
        {
            return new FileOutcome(status, length, Detector.Detect(chars.AsSpan(0, charCount), _rules), null);
        }
        finally
        {
            System.Buffers.ArrayPool<char>.Shared.Return(chars!);
        }
    }

    private readonly record struct FileOutcome(ReadStatus Status, long Length, List<Detection>? Detections, string? Error);
}
