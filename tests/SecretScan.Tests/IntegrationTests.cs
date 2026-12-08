using CorpusGen;
using SecretScan.Rules;
using SecretScan.Scanning;
using static SecretScan.Tests.TestUtil;

namespace SecretScan.Tests;

public class DeterminismTests
{
    private static ScratchDir BuildTree(out List<string> secrets)
    {
        var dir = new ScratchDir();
        secrets = [];
        var seed = 1;
        foreach (var path in new[] { "b/z.txt", "a/b.txt", "a/C.txt", "Z/x.txt", "a/b/c.txt", "a-b/c.txt", "a_b/c.txt", "top.txt" })
        {
            var lines = new List<string>();
            foreach (var id in TestSecrets.RuleIds.Where((_, i) => (i + seed) % 3 == 0))
            {
                var sample = TestSecrets.For(id, seed);
                secrets.Add(sample.Secret);
                lines.Add($"v = \"{sample.Value}\"");
            }

            dir.Write(path, string.Join("\n", lines) + "\n");
            seed++;
        }

        return dir;
    }

    [Fact]
    public void RepeatedScansAndShuffledEnumerationProduceIdenticalOutput()
    {
        using var dir = BuildTree(out var secrets);
        var root = new ScanRoot("tree", dir.Path);
        var scanner = new Scanner(RuleSet.All, _ => { });

        var first = FormatFindings(scanner.Scan([root]));
        var second = FormatFindings(scanner.Scan([root]));
        var files = FileEnumerator.Enumerate(0, root, _ => { }).ToList();
        var reversed = FormatFindings(scanner.ScanFiles(Enumerable.Reverse(files)));
        var shuffled = FormatFindings(scanner.ScanFiles(files.OrderBy(_ => Random.Shared.Next())));

        Assert.NotEmpty(first);
        Assert.Equal(first, second);
        Assert.Equal(first, reversed);
        Assert.Equal(first, shuffled);
        Assert.All(secrets, s => Assert.DoesNotContain(s, first));
    }

    [Fact]
    public void OutputIsOrderedByOrdinalRelativePath()
    {
        using var dir = BuildTree(out _);

        var paths = ScanRoots(new ScanRoot("tree", dir.Path)).Findings.Select(f => f.File.RelativePath).Distinct().ToList();

        Assert.Equal(paths.Order(StringComparer.Ordinal), paths);
    }

    [Fact]
    public void CliOutputNeverContainsSecretFragments()
    {
        using var dir = BuildTree(out var secrets);

        var (_, stdout, stderr) = RunCli(dir.Path);

        Assert.All(secrets, s =>
        {
            // No 12-char window of any secret appears anywhere in the output.
            for (var i = 0; i + 12 <= s.Length; i++)
            {
                Assert.DoesNotContain(s.Substring(i, 12), stdout + stderr);
            }
        });
    }
}

public class FixtureTests
{
    [Fact]
    public void FixtureTreeMatchesSnapshot()
    {
        // Copy the fixtures so the .git directory (which git itself cannot commit) is guaranteed to exist.
        using var dir = new ScratchDir();
        var source = Path.Combine(RepoRoot, "tests", "fixtures");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            dir.WriteBytes(Path.GetRelativePath(source, file), File.ReadAllBytes(file));
        }

        dir.Write(".git/config", $"token = {TestSecrets.For("github-pat").Value}\n");

        var result = ScanRoots(new ScanRoot("tests/fixtures", dir.Path));
        var expected = File.ReadAllText(Path.Combine(RepoRoot, "tests", "SecretScan.Tests", "Snapshots", "fixtures.expected.txt"));

        Assert.Equal(expected.ReplaceLineEndings("\n"), FormatFindings(result));
        Assert.Equal(1, result.FilesSkippedBinary);
        Assert.Equal(RuleSet.All.Select(r => r.Id), result.Findings.Select(f => f.Detection.RuleId).Distinct().Order(StringComparer.Ordinal));
        Assert.DoesNotContain(result.Findings, f => f.File.RelativePath.StartsWith(".git", StringComparison.Ordinal));
    }
}

public class CorpusTests
{
    [Fact]
    public void GeneratedCorpusMatchesExpectedFindings()
    {
        using var dir = new ScratchDir();
        var corpus = Path.Combine(dir.Path, "corpus");
        var summary = CorpusGenerator.Generate(new CorpusOptions
        {
            OutputDirectory = corpus,
            Files = 50,
            Seed = 7,
            AverageKb = 4,
            SecretRate = 0.6,
            DecoyRate = 0.8,
            DisplayRoot = "corpus",
            ExpectedPath = Path.Combine(dir.Path, "expected-findings.txt"),
        });

        var result = ScanRoots(new ScanRoot("corpus", corpus));

        Assert.True(summary.PlantedSecrets >= RuleSet.All.Count, "every rule should be planted at least once");
        Assert.True(summary.Decoys > 0);
        Assert.Equal(summary.PlantedSecrets, summary.ExpectedLines.Count);
        Assert.Equal(File.ReadAllText(summary.ExpectedPath), FormatFindings(result));
        Assert.Equal(RuleSet.All.Select(r => r.Id), result.Findings.Select(f => f.Detection.RuleId).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void GenerationIsDeterministic()
    {
        using var dir = new ScratchDir();
        CorpusSummary Run(string name) => CorpusGenerator.Generate(new CorpusOptions
        {
            OutputDirectory = Path.Combine(dir.Path, name),
            Files = 20,
            Seed = 11,
            AverageKb = 2,
            SecretRate = 0.5,
            DisplayRoot = "corpus",
        });

        var a = Run("a");
        var b = Run("b");

        Assert.Equal(a.ExpectedLines, b.ExpectedLines);
        Assert.Equal(a.Bytes, b.Bytes);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(dir.Path, "a"), "*", SearchOption.AllDirectories))
        {
            var twin = Path.Combine(dir.Path, "b", Path.GetRelativePath(Path.Combine(dir.Path, "a"), file));
            Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(twin));
        }
    }

    [Fact]
    public void ExpectedFindingsFileInsideTheCorpusHasNoFindings()
    {
        using var dir = new ScratchDir();
        var corpus = Path.Combine(dir.Path, "c");
        var summary = CorpusGenerator.Generate(new CorpusOptions { OutputDirectory = corpus, Files = 30, Seed = 3, AverageKb = 1, SecretRate = 1 });

        var result = ScanRoots(new ScanRoot(corpus, corpus));

        Assert.Equal(File.ReadAllText(summary.ExpectedPath), FormatFindings(result));
    }
}
