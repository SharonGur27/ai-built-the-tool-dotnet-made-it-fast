using System.Text;
using SecretScan.Rules;
using SecretScan.Scanning;
using static SecretScan.Tests.TestUtil;

namespace SecretScan.Tests;

public class CliTests
{
    [Fact]
    public void NonexistentRootIsAUsageError()
    {
        using var dir = new ScratchDir();

        var (code, stdout, stderr) = RunCli(Path.Combine(dir.Path, "does-not-exist"));

        Assert.Equal(Program.ExitUsage, code);
        Assert.Empty(stdout);
        Assert.Contains("does-not-exist", stderr);
    }

    public static TheoryData<string[]> InvalidArguments => new(
        [],
        ["--no-redact", "."],
        ["--bogus", "."],
        ["--rule"],
        ["--rule", "not-a-rule", "."]);

    [Theory]
    [MemberData(nameof(InvalidArguments))]
    public void InvalidArgumentsAreUsageErrors(string[] args)
    {
        var (code, stdout, _) = RunCli(args);

        Assert.Equal(Program.ExitUsage, code);
        Assert.Empty(stdout);
    }

    [Fact]
    public void HelpAndListRulesExitZero()
    {
        var (helpCode, help, _) = RunCli("--help");
        var (listCode, list, _) = RunCli("--list-rules");

        Assert.Equal(0, helpCode);
        Assert.Contains("Usage: secretscan", help);
        Assert.DoesNotContain("--no-redact", help);
        Assert.Equal(0, listCode);
        Assert.Equal(RuleSet.All.Select(r => $"{r.Id}\t{r.Description}"), list.TrimEnd('\n').Split('\n'));
    }

    [Fact]
    public void ExitCodesReflectFindings()
    {
        using var dir = new ScratchDir();
        dir.Write("clean/a.txt", "nothing to see\n");
        dir.Write("dirty/a.txt", $"k = '{TestSecrets.For("github-pat").Value}'\n");

        Assert.Equal(Program.ExitClean, RunCli(Path.Combine(dir.Path, "clean")).ExitCode);
        Assert.Equal(Program.ExitFindings, RunCli(Path.Combine(dir.Path, "dirty")).ExitCode);
    }

    [Fact]
    public void OutputFormatAndSummaryChannels()
    {
        using var dir = new ScratchDir();
        var pat = TestSecrets.For("github-pat").Value;
        dir.Write("sub/dir/a.txt", $"first\nk = '{pat}'\n");

        var (_, stdout, stderr) = RunCli(dir.Path);

        var expectedPath = dir.Path.Replace('\\', '/') + "/sub/dir/a.txt";
        Assert.Equal($"{expectedPath}:2: github-pat {Redaction.Redact(pat)}\n", stdout);
        Assert.Matches(@"^\[REDACTED len=40 fp=[0-9a-f]{8}\]$", Redaction.Redact(pat));
        Assert.Contains("1 files scanned", stderr);
        Assert.Contains("1 findings", stderr);
        Assert.DoesNotContain(pat, stdout + stderr);
    }

    [Fact]
    public void RootGivenAsFileIsPrintedAsGiven()
    {
        using var dir = new ScratchDir();
        var file = dir.Write("single.txt", TestSecrets.For("aws-access-token").Value + "\n");

        var (_, stdout, _) = RunCli(file);

        Assert.StartsWith(file.Replace('\\', '/') + ":1: aws-access-token ", stdout);
    }

    [Fact]
    public void RuleOptionRestrictsRules()
    {
        using var dir = new ScratchDir();
        dir.Write("a.txt", $"{TestSecrets.For("github-pat").Value}\n{TestSecrets.For("aws-access-token").Value}\n");

        var (code, stdout, _) = RunCli("--rule", "aws-access-token", dir.Path);

        Assert.Equal(Program.ExitFindings, code);
        Assert.Contains(" aws-access-token ", Assert.Single(stdout.TrimEnd('\n').Split('\n')));
    }

    [Fact]
    public void MultipleRootsAreReportedInCommandLineOrder()
    {
        using var dir = new ScratchDir();
        dir.Write("b/x.txt", TestSecrets.For("github-pat").Value + "\n");
        dir.Write("a/x.txt", TestSecrets.For("github-oauth").Value + "\n");

        var (_, stdout, _) = RunCli(Path.Combine(dir.Path, "b"), Path.Combine(dir.Path, "a"));

        var lines = stdout.TrimEnd('\n').Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Contains("/b/x.txt:1: github-pat", lines[0]);
        Assert.Contains("/a/x.txt:1: github-oauth", lines[1]);
    }
}

public class MalformedInputTests
{
    private static ScanResult Scan(string path) => ScanRoots(new ScanRoot("root", path));

    [Fact]
    public void InvalidUtf8BytesDoNotHideSecrets()
    {
        using var dir = new ScratchDir();
        var pat = TestSecrets.For("github-pat").Value;
        dir.WriteBytes("bad.txt", [0xFF, 0xFE, 0xC3, (byte)'\n', 0x80, (byte)'=', .. Encoding.ASCII.GetBytes(pat), 0xE9, (byte)'\n']);

        var finding = Assert.Single(Scan(dir.Path).Findings);

        Assert.Equal(2, finding.Detection.Line);
        Assert.Equal(pat, finding.Detection.Secret);
    }

    [Fact]
    public void NulByteMakesTheFileBinary()
    {
        using var dir = new ScratchDir();
        dir.WriteBytes("blob.bin", [(byte)'x', 0, .. Encoding.ASCII.GetBytes(TestSecrets.For("github-pat").Value)]);

        var result = Scan(dir.Path);

        Assert.Empty(result.Findings);
        Assert.Equal(1, result.FilesSkippedBinary);
        Assert.Equal(0, result.FilesScanned);
    }

    [Fact]
    public void NulByteAfterTheSniffWindowIsText()
    {
        using var dir = new ScratchDir();
        var text = new string('x', FileContentReader.BinarySniffLength) + "\n" + TestSecrets.For("github-pat").Value + "\n";
        dir.WriteBytes("late-nul.txt", [.. Encoding.ASCII.GetBytes(text), 0]);

        var result = Scan(dir.Path);

        Assert.Equal(2, Assert.Single(result.Findings).Detection.Line);
        Assert.Equal(0, result.FilesSkippedBinary);
    }

    [Fact]
    public void EmptyFileIsScannedWithoutFindings()
    {
        using var dir = new ScratchDir();
        dir.WriteBytes("empty.txt", []);

        var result = Scan(dir.Path);

        Assert.Empty(result.Findings);
        Assert.Equal(1, result.FilesScanned);
        Assert.Equal(0, result.BytesScanned);
    }

    [Fact]
    public void Utf8BomIsStripped()
    {
        Assert.Equal("abc", FileContentReader.Decode([0xEF, 0xBB, 0xBF, (byte)'a', (byte)'b', (byte)'c']));
        Assert.Equal("\uFFFDa", FileContentReader.Decode([0xFF, (byte)'a']));
    }

    [Fact]
    public void VeryLongLineIsScanned()
    {
        using var dir = new ScratchDir();
        var a = TestSecrets.For("github-pat", 1).Value;
        var b = TestSecrets.For("stripe-access-token", 1).Value;
        var filler = new string('q', 700_000);
        dir.Write("long.txt", $"first\n{filler} {a} {filler} {b}");

        var findings = Scan(dir.Path).Findings;

        Assert.Equal(["github-pat", "stripe-access-token"], findings.Select(f => f.Detection.RuleId));
        Assert.All(findings, f => Assert.Equal(2, f.Detection.Line));
    }

    [Fact]
    public void LockedFileIsAWarningNotACrash()
    {
        if (!OperatingSystem.IsWindows())
        {
            return; // exclusive locks are only enforced on Windows
        }

        using var dir = new ScratchDir();
        var locked = dir.Write("locked.txt", TestSecrets.For("github-pat", 1).Value + "\n");
        dir.Write("open.txt", "nothing\n");

        using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var (code, stdout, stderr) = RunCli(dir.Path);

            Assert.Equal(Program.ExitClean, code);
            Assert.Empty(stdout);
            Assert.Contains("warning: cannot read", stderr);
            Assert.Contains("locked.txt", stderr);
            Assert.Contains("1 unreadable", stderr);
        }
    }

    [Fact]
    public void DotGitDirectoriesAreSkipped()
    {
        using var dir = new ScratchDir();
        dir.Write(".git/config", TestSecrets.For("github-pat", 1).Value + "\n");
        dir.Write("nested/.git/HEAD", TestSecrets.For("github-pat", 2).Value + "\n");
        dir.Write("nested/.github/x.yml", TestSecrets.For("github-pat", 3).Value + "\n");

        var finding = Assert.Single(Scan(dir.Path).Findings);

        Assert.Equal("nested/.github/x.yml", finding.File.RelativePath);
    }

    [Fact]
    public void SymlinkedDirectoriesAreNotFollowed()
    {
        using var dir = new ScratchDir();
        var target = Path.Combine(dir.Path, "target");
        dir.Write("target/a.txt", TestSecrets.For("github-pat").Value + "\n");
        var root = Path.Combine(dir.Path, "root");
        Directory.CreateDirectory(root);
        var link = Path.Combine(root, "link");
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!OperatingSystem.IsWindows())
            {
                return; // symbolic links not permitted in this environment
            }

            // Symlinks need privileges on Windows; a junction does not.
            using var mklink = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true })!;
            mklink.WaitForExit();
        }

        Assert.True((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0);
        Assert.Single(Scan(target).Findings);
        Assert.Empty(Scan(root).Findings);
    }
}
