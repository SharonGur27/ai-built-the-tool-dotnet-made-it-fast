using System.Text;
using SecretScan.Rules;
using SecretScan.Scanning;

namespace SecretScan.Tests;

/// <summary>A scratch directory under the test output folder (never the system temp or user folders).</summary>
public sealed class ScratchDir : IDisposable
{
    public ScratchDir()
    {
        Path = System.IO.Path.Combine(AppContext.BaseDirectory, "scratch", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Write(string relativePath, string content) => WriteBytes(relativePath, Encoding.UTF8.GetBytes(content));

    public string WriteBytes(string relativePath, byte[] content)
    {
        var full = System.IO.Path.Combine(Path, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
        return full;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

public static class TestUtil
{
    public static List<Detection> Detect(string text) => Detector.Detect(text, RuleSet.All);

    public static List<Detection> Detect(string text, string ruleId) => Detector.Detect(text, [RuleSet.Find(ruleId)!]);

    public static (int ExitCode, string Stdout, string Stderr) RunCli(params string[] args)
    {
        var stdout = new StringWriter { NewLine = "\n" };
        var stderr = new StringWriter();
        var code = Program.Run(args, stdout, stderr);
        return (code, stdout.ToString(), stderr.ToString());
    }

    public static string FormatFindings(ScanResult result) =>
        string.Concat(result.Findings.Select(f => f + "\n"));

    public static ScanResult ScanRoots(params ScanRoot[] roots) =>
        new Scanner(RuleSet.All, _ => { }).Scan(roots);

    public static string RepoRoot { get; } = FindRepoRoot();

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(dir.FullName, "SecretScan.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("SecretScan.slnx not found above the test output directory.");
    }
}
