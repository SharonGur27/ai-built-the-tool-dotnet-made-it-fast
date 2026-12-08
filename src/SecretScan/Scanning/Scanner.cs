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
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                result.FilesUnreadable++;
                _warn($"cannot read '{file.DisplayPath}': {ex.Message}");
                continue;
            }

            if (status == ReadStatus.Binary)
            {
                result.FilesSkippedBinary++;
                continue;
            }

            result.FilesScanned++;
            result.BytesScanned += length;
            foreach (var detection in Detector.Detect(text, _rules))
            {
                result.Findings.Add(new Finding(file, detection));
            }
        }

        result.ElapsedMilliseconds = stopwatch.ElapsedMilliseconds;
        return result;
    }
}
