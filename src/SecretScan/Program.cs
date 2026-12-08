using System.Text;
using SecretScan.Rules;
using SecretScan.Scanning;

namespace SecretScan;

public static class Program
{
    public const int ExitClean = 0;
    public const int ExitFindings = 1;
    public const int ExitUsage = 2;

    private const string Usage = """
        Usage: secretscan [options] <root> [<root> ...]

        Recursively scans files under each root (a directory or a single file) for secrets
        using 14 rules adapted from the Gitleaks default configuration.

        Options:
          --rule <id>     Only run this rule (repeatable).
          --list-rules    Print the available rules and exit.
          --help, -h      Show this help and exit.
          --              Treat all following arguments as roots.

        Output (stdout): <path>:<line>: <rule-id> [REDACTED len=<N> fp=<sha256 prefix>]
        Summary and warnings are written to stderr.
        Exit codes: 0 = no findings, 1 = findings, 2 = usage error or root not found.
        """;

    public static int Main(string[] args)
    {
        using var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false), 64 * 1024) { NewLine = "\n" };
        var stderr = Console.Error;
        var exitCode = Run(args, stdout, stderr);
        stdout.Flush();
        return exitCode;
    }

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        var roots = new List<string>();
        var ruleIds = new List<string>();
        var listRules = false;
        var optionsEnded = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (optionsEnded || !arg.StartsWith('-') || arg == "-")
            {
                roots.Add(arg);
                continue;
            }

            switch (arg)
            {
                case "--":
                    optionsEnded = true;
                    break;
                case "--help":
                case "-h":
                    stdout.Write(Usage.ReplaceLineEndings("\n"));
                    stdout.Write('\n');
                    return ExitClean;
                case "--list-rules":
                    listRules = true;
                    break;
                case "--rule":
                    if (i + 1 >= args.Length)
                    {
                        return UsageError(stderr, "--rule requires a rule id.");
                    }

                    ruleIds.Add(args[++i]);
                    break;
                default:
                    return UsageError(stderr, $"unknown option '{arg}'.");
            }
        }

        if (listRules)
        {
            foreach (var rule in RuleSet.All)
            {
                stdout.Write($"{rule.Id}\t{rule.Description}\n");
            }

            return ExitClean;
        }

        var rules = RuleSet.All;
        if (ruleIds.Count > 0)
        {
            var unknown = ruleIds.Where(id => RuleSet.Find(id) is null).ToList();
            if (unknown.Count > 0)
            {
                return UsageError(stderr, $"unknown rule id(s): {string.Join(", ", unknown)}. Use --list-rules.");
            }

            rules = RuleSet.All.Where(r => ruleIds.Contains(r.Id, StringComparer.Ordinal)).ToList();
        }

        if (roots.Count == 0)
        {
            return UsageError(stderr, "no root given.");
        }

        var scanRoots = new List<ScanRoot>();
        foreach (var root in roots)
        {
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(root);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return RootError(stderr, root, ex.Message);
            }

            if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
            {
                return RootError(stderr, root, "no such file or directory.");
            }

            scanRoots.Add(new ScanRoot(root, fullPath));
        }

        var scanner = new Scanner(rules, message => stderr.WriteLine($"warning: {message}"));
        var result = scanner.Scan(scanRoots);

        foreach (var finding in result.Findings)
        {
            stdout.Write(finding.ToString());
            stdout.Write('\n');
        }

        stdout.Flush();
        stderr.WriteLine(
            $"secretscan: {result.FilesScanned} files scanned, {result.FilesSkippedBinary} skipped (binary), " +
            $"{result.FilesUnreadable} unreadable, {result.BytesScanned} bytes scanned, " +
            $"{result.Findings.Count} findings, {result.ElapsedMilliseconds} ms");

        return result.Findings.Count > 0 ? ExitFindings : ExitClean;
    }

    private static int UsageError(TextWriter stderr, string message)
    {
        stderr.WriteLine($"secretscan: {message}");
        stderr.WriteLine("Run 'secretscan --help' for usage.");
        return ExitUsage;
    }

    private static int RootError(TextWriter stderr, string root, string message)
    {
        stderr.WriteLine($"secretscan: root '{root}': {message}");
        return ExitUsage;
    }
}
