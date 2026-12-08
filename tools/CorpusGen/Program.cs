using System.Globalization;

namespace CorpusGen;

public static class Program
{
    private const string Usage = """
        Usage: corpusgen <outDir> [--files N] [--seed S] [--avg-kb K] [--secret-rate R] [--decoy-rate D]
                                  [--display-root P] [--expected <file>]

        Deterministically writes N synthetic source-like files under <outDir> with planted dummy
        credentials and near-miss decoys, plus the exact expected `secretscan <outDir>` output.

          --files N          number of files (default 2000)
          --seed S           random seed (default 42)
          --avg-kb K         average file size in KB (default 25; ~100 MB total with --files 4000)
          --secret-rate R    planted secrets per file, on average (default 0.05 = 1 per 20 files)
          --decoy-rate D     near-miss decoys per file, on average (default 0.05)
          --display-root P   root path as it will be passed to secretscan (default: <outDir> as given)
          --expected <file>  where to write the expected findings (default: <outDir>/expected-findings.txt)
        """;

    public static int Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
        {
            Console.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        var options = new CorpusOptions();
        string? outDir = null;
        try
        {
            for (var i = 0; i < args.Length; i++)
            {
                string Next() => i + 1 < args.Length ? args[++i] : throw new FormatException($"{args[i]} requires a value");
                switch (args[i])
                {
                    case "--files": options.Files = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--seed": options.Seed = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--avg-kb": options.AverageKb = double.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--secret-rate": options.SecretRate = double.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--decoy-rate": options.DecoyRate = double.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--display-root": options.DisplayRoot = Next(); break;
                    case "--expected": options.ExpectedPath = Next(); break;
                    default:
                        if (args[i].StartsWith('-') || outDir is not null)
                        {
                            throw new FormatException($"unexpected argument '{args[i]}'");
                        }

                        outDir = args[i];
                        break;
                }
            }
        }
        catch (FormatException ex)
        {
            Console.Error.WriteLine($"corpusgen: {ex.Message}");
            return 2;
        }

        if (outDir is null || options.Files < 0 || options.AverageKb <= 0)
        {
            Console.Error.WriteLine("corpusgen: an <outDir>, a non-negative --files and a positive --avg-kb are required.");
            return 2;
        }

        options.OutputDirectory = outDir;
        var summary = CorpusGenerator.Generate(options);
        Console.WriteLine(
            $"corpusgen: wrote {summary.Files} files ({summary.Bytes} bytes), {summary.PlantedSecrets} planted secrets, " +
            $"{summary.Decoys} decoys; expected findings in {summary.ExpectedPath}");
        return 0;
    }
}
