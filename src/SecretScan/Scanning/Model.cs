using System.Security.Cryptography;
using System.Text;

namespace SecretScan.Scanning;

/// <summary>A root exactly as given on the command line plus its resolved full path.</summary>
public sealed record ScanRoot(string Display, string FullPath);

/// <summary>A file to scan. <see cref="RelativePath"/> uses '/' and is empty when the root is a file.</summary>
public sealed record FileEntry(int RootIndex, ScanRoot Root, string RelativePath, string FullPath)
{
    public string DisplayPath
    {
        get
        {
            var root = Root.Display.Replace('\\', '/');
            if (RelativePath.Length == 0)
            {
                return root;
            }

            return root.EndsWith('/') ? root + RelativePath : root + "/" + RelativePath;
        }
    }
}

public sealed record Finding(FileEntry File, Detection Detection)
{
    /// <summary>Formats the finding as <c>&lt;path&gt;:&lt;line&gt;: &lt;rule-id&gt; &lt;redacted&gt;</c>.</summary>
    public override string ToString() =>
        $"{File.DisplayPath}:{Detection.Line}: {Detection.RuleId} {Redaction.Redact(Detection.Secret)}";
}

public static class Redaction
{
    /// <summary>Returns <c>[REDACTED len=N fp=xxxxxxxx]</c>; N is the UTF-8 byte length of the secret.</summary>
    public static string Redact(string secret)
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        var hash = SHA256.HashData(bytes);
        return $"[REDACTED len={bytes.Length} fp={Convert.ToHexStringLower(hash, 0, 4)}]";
    }
}
