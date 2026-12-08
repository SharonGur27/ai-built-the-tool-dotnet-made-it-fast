using System.Security.Cryptography;
using System.Text;

namespace CorpusGen;

public sealed class CorpusOptions
{
    public string OutputDirectory { get; set; } = "";

    public int Files { get; set; } = 2000;

    public int Seed { get; set; } = 42;

    public double AverageKb { get; set; } = 25;

    public double SecretRate { get; set; } = 0.05;

    public double DecoyRate { get; set; } = 0.05;

    /// <summary>The root path exactly as it will be given to secretscan; defaults to <see cref="OutputDirectory"/>.</summary>
    public string? DisplayRoot { get; set; }

    public string? ExpectedPath { get; set; }
}

public sealed record CorpusSummary(int Files, long Bytes, int PlantedSecrets, int Decoys, string ExpectedPath, IReadOnlyList<string> ExpectedLines);

/// <summary>A planted credential and the secret secretscan must report for it.</summary>
public sealed record Plant(string RuleId, IReadOnlyList<string> Lines, string Secret);

/// <summary>
/// Generates a deterministic synthetic corpus. Expected findings are computed independently of the
/// scanner: filler text is built from a vocabulary and alphabets that cannot satisfy any rule, and every
/// planted credential is generated to satisfy its rule (prefix, charset, length, delimiter, entropy).
/// </summary>
public static class CorpusGenerator
{
    private const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Lower = "abcdefghijklmnopqrstuvwxyz";
    private const string Digits = "0123456789";
    private const string Alnum = Upper + Lower + Digits;

    // No 'A' (every AWS/GCP prefix starts with it) and no '.', '_' or '-' (needed by every other rule).
    private const string BlobAlphabet = "BCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    public static readonly string[] RuleIds =
    [
        "aws-access-token", "gcp-api-key", "github-fine-grained-pat", "github-oauth", "github-pat", "gitlab-pat", "jwt",
        "npm-access-token", "private-key", "sendgrid-api-token", "shopify-access-token", "slack-bot-token",
        "slack-webhook-url", "stripe-access-token",
    ];

    // Gitleaks entropy thresholds, duplicated here so the generator stays independent of the scanner.
    private static readonly Dictionary<string, double> EntropyThresholds = new()
    {
        ["aws-access-token"] = 3, ["gcp-api-key"] = 4, ["github-fine-grained-pat"] = 3, ["github-oauth"] = 3,
        ["github-pat"] = 3, ["gitlab-pat"] = 3, ["jwt"] = 3, ["npm-access-token"] = 2, ["private-key"] = 0,
        ["sendgrid-api-token"] = 2, ["shopify-access-token"] = 2, ["slack-bot-token"] = 3, ["slack-webhook-url"] = 0,
        ["stripe-access-token"] = 2,
    };

    // Words chosen so that no identifier, comment or prose built from them can satisfy a rule, while
    // still triggering keyword gates ("key", "they", "token", "secret", "private", "begin", ...).
    private static readonly string[] Words =
    [
        "token", "key", "secret", "keyboard", "monkey", "survey", "they", "obey", "journey", "money", "hockey", "value",
        "config", "service", "client", "request", "response", "handler", "manager", "buffer", "stream", "parse", "build",
        "render", "cache", "index", "query", "user", "account", "password", "auth", "session", "github", "slack",
        "stripe", "google", "cloud", "api", "hook", "private", "public", "begin", "end", "data", "item", "list", "map",
        "node", "tree", "graph", "path", "file", "line", "count", "total", "result", "error", "status", "option",
        "setting", "context", "provider", "factory", "builder", "helper", "util", "format", "encode", "decode", "hash",
        "digest", "signature", "payload", "header", "body", "channel", "message", "event", "queue", "worker", "task",
        "retry", "timeout", "limit", "offset", "page", "size", "width", "height", "color", "theme", "layout", "module",
        "package", "version", "release", "deploy", "region", "bucket", "table", "record", "schema", "field", "column",
        "filter", "sort", "order", "group", "merge", "split", "join", "trim", "pad", "slice", "webhook", "credential",
    ];

    private static readonly string[] Extensions = [".cs", ".js", ".py", ".json", ".yaml", ".md"];

    public static CorpusSummary Generate(CorpusOptions options)
    {
        var random = new Random(options.Seed);
        var outDir = Path.GetFullPath(options.OutputDirectory);
        Directory.CreateDirectory(outDir);
        var displayRoot = (options.DisplayRoot ?? options.OutputDirectory).Replace('\\', '/');
        var expectedPath = options.ExpectedPath ?? Path.Combine(outDir, "expected-findings.txt");

        var expected = new List<(string Path, int Line, string RuleId, string Text)>();
        long bytes = 0;
        var planted = 0;
        var decoys = 0;
        var nextRule = random.Next(RuleIds.Length);

        for (var f = 0; f < options.Files; f++)
        {
            var relative = RelativePath(random, f);
            var ext = Path.GetExtension(relative);
            var targetBytes = (int)(options.AverageKb * 1024 * (0.5 + random.NextDouble()));
            var lines = Filler(random, ext, targetBytes);

            var plants = new List<Plant>();
            for (var n = Count(random, options.SecretRate); n > 0; n--)
            {
                plants.Add(MakePlant(RuleIds[nextRule++ % RuleIds.Length], random));
            }

            // The webhook lookalike only stays unreported while the file lacks the literal keyword, and an
            // unterminated private-key header would lazily extend to a later "KEY-----" in the same file.
            var allowWebhookLookalike = plants.All(p => p.RuleId != "slack-webhook-url");
            var allowShortKey = plants.All(p => p.RuleId != "private-key");
            var decoyLines = new List<IReadOnlyList<string>>();
            for (var n = Count(random, options.DecoyRate); n > 0; n--)
            {
                var decoy = MakeDecoy(random, allowWebhookLookalike, allowShortKey);
                allowShortKey &= !decoy[0].StartsWith("-----BEGIN", StringComparison.Ordinal);
                decoyLines.Add(decoy);
            }

            // Insert blocks at distinct positions, then compute the 1-based line of each planted block.
            var blocks = plants.Select(p => (Plant: (Plant?)p, Lines: p.Lines))
                .Concat(decoyLines.Select(d => (Plant: (Plant?)null, Lines: d)))
                .Select(b => (b.Plant, b.Lines, At: random.Next(lines.Count + 1)))
                .OrderBy(b => b.At)
                .ToList();

            var output = new List<string>(lines.Count + blocks.Sum(b => b.Lines.Count));
            var cursor = 0;
            foreach (var block in blocks)
            {
                while (cursor < block.At)
                {
                    output.Add(lines[cursor++]);
                }

                if (block.Plant is { } plant)
                {
                    var lineNumber = output.Count + 1;
                    expected.Add((relative, lineNumber, plant.RuleId,
                        $"{Display(displayRoot, relative)}:{lineNumber}: {plant.RuleId} {Redact(plant.Secret)}"));
                }

                output.AddRange(block.Lines);
            }

            while (cursor < lines.Count)
            {
                output.Add(lines[cursor++]);
            }

            planted += plants.Count;
            decoys += decoyLines.Count;

            var content = Encoding.UTF8.GetBytes(string.Join('\n', output) + "\n");
            var full = Path.Combine(outDir, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, content);
            bytes += content.Length;
        }

        var expectedLines = expected
            .OrderBy(e => e.Path, StringComparer.Ordinal)
            .ThenBy(e => e.Line)
            .ThenBy(e => e.RuleId, StringComparer.Ordinal)
            .Select(e => e.Text)
            .ToList();
        File.WriteAllText(expectedPath, string.Concat(expectedLines.Select(l => l + "\n")), new UTF8Encoding(false));

        return new CorpusSummary(options.Files, bytes, planted, decoys, expectedPath, expectedLines);
    }

    public static double ShannonEntropy(string data)
    {
        // Same definition as gitleaks: per-rune counts divided by the UTF-8 byte length.
        var counts = new Dictionary<Rune, int>();
        foreach (var rune in data.EnumerateRunes())
        {
            counts[rune] = counts.GetValueOrDefault(rune) + 1;
        }

        double length = Encoding.UTF8.GetByteCount(data);
        return -counts.Values.Sum(c => c / length * Math.Log2(c / length));
    }

    public static Plant MakePlant(string ruleId, Random random)
    {
        var threshold = EntropyThresholds[ruleId];
        while (true)
        {
            var (value, extraLines) = PlantValue(ruleId, random);
            if (threshold > 0 && ShannonEntropy(value) <= threshold + 0.3)
            {
                continue;
            }

            if (ruleId == "aws-access-token" && value.EndsWith("EXAMPLE", StringComparison.Ordinal))
            {
                continue;
            }

            if (extraLines is not null)
            {
                return new Plant(ruleId, extraLines, value);
            }

            // Each delimiter after the value is one Gitleaks accepts (quote, backtick, ';' or whitespace).
            var line = random.Next(5) switch
            {
                0 => $"    var credential = \"{value}\";",
                1 => $"credential_value = '{value}'",
                2 => $"  \"credential\": \"{value}\",",
                3 => $"credential: {value}",
                _ => $"Use `{value}` for the dummy integration.",
            };
            return new Plant(ruleId, [line], value);
        }
    }

    private static (string Value, IReadOnlyList<string>? Lines) PlantValue(string ruleId, Random r)
    {
        switch (ruleId)
        {
            case "aws-access-token":
                return ("AKIA" + "FAKE" + Pick(r, "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567", 12), null);
            case "gcp-api-key":
                return ("AIza" + "FAKE-DUMMY_" + Pick(r, Alnum, 24), null);
            case "github-fine-grained-pat":
                return ("github_pat_" + "11FAKEDUMMY_" + Pick(r, Alnum, 70), null);
            case "github-oauth":
                return ("gho_" + "FAKE" + Pick(r, Alnum, 32), null);
            case "github-pat":
                return ("ghp_" + "FAKE" + Pick(r, Alnum, 32), null);
            case "gitlab-pat":
                return ("glpat-" + "FAKE-" + Pick(r, Alnum + "_-", 15), null);
            case "jwt":
                return ("eyJ" + Pick(r, Alnum, 30) + ".eyJ" + Pick(r, Alnum, 40) + "." + Pick(r, Alnum + "_-", 43), null);
            case "npm-access-token":
                return ("npm_" + "fake" + Pick(r, Lower + Digits, 32), null);
            case "private-key":
            {
                var lines = new List<string> { "-----BEGIN RSA PRIVATE KEY-----" };
                for (var i = 0; i < 4 + r.Next(6); i++)
                {
                    lines.Add("FAKEDUMMY" + Pick(r, Alnum + "+/", 55));
                }

                lines.Add("-----END RSA PRIVATE KEY-----");
                return (string.Join('\n', lines), lines);
            }

            case "sendgrid-api-token":
                return ("SG." + "FAKE-DUMMY_" + Pick(r, Alnum, 11) + "." + Pick(r, Alnum + "_-", 43), null);
            case "shopify-access-token":
                return ("shpat_" + "0000" + Pick(r, "0123456789abcdef", 28), null);
            case "slack-bot-token":
                return ("xoxb-" + Pick(r, Digits, 10 + r.Next(4)) + "-" + Pick(r, Digits, 10 + r.Next(4)) + "-FAKE" + Pick(r, Alnum, 20), null);
            case "slack-webhook-url":
                return ("https://hooks.slack.com/services/TFAKE" + Pick(r, Upper + Digits, 6) + "/BDUMMY" + Pick(r, Upper + Digits, 6) + "/" + Pick(r, Alnum, 24), null);
            case "stripe-access-token":
                return (Pick(r, ["sk", "rk"]) + "_" + Pick(r, ["test", "live", "prod"]) + "_FAKE" + Pick(r, Alnum, 10 + r.Next(30)), null);
            default:
                throw new ArgumentOutOfRangeException(nameof(ruleId), ruleId, null);
        }
    }

    /// <summary>Near-miss strings that must not be reported.</summary>
    private static IReadOnlyList<string> MakeDecoy(Random r, bool allowWebhookLookalike, bool allowShortKey)
    {
        int kind;
        do
        {
            kind = r.Next(10);
        }
        while ((kind == 7 && !allowShortKey) || (kind == 9 && !allowWebhookLookalike));

        return kind switch
        {
            0 => [$"aws_key = \"AKIA{Pick(r, "BCDFGHJLMNQRSTUVWYZ234567", 9)}EXAMPLE\""], // allowlisted
            1 => ["token = \"ghp_" + new string('a', 36) + "\""], // low entropy
            2 => ["token = \"ghp_" + Pick(r, Alnum, 35) + "\""], // too short
            3 => ["token = \"GHP_" + Pick(r, Alnum, 36) + "\""], // wrong case
            4 => ["maps_key = \"AIzaSyabcdefghijklmnopqrstuvwxyz1234567\""], // allowlisted literal
            5 => ["stripe = sk_test_FAKE" + Pick(r, Alnum, 20) + ","], // no delimiter
            6 => ["allowed = \"ghp_FAKE" + Pick(r, Alnum, 32) + "\" # gitleaks:allow"], // suppressed
            7 => ["-----BEGIN PRIVATE KEY-----", "FAKEDUMMYshort", "-----END PRIVATE KEY-----"], // body too short
            8 => ["glued = x" + "AKIAFAKE" + Pick(r, "BCDFGHJLMNQRSTUVWYZ234567", 12)], // no leading boundary
            _ => ["hook = \"https://hooksXslack.com/services/TFAKE0000/BDUMMY0000/" + Pick(r, Alnum, 24) + "\""], // keyword gate
        };
    }

    private static int Count(Random random, double rate)
    {
        var whole = (int)rate;
        return whole + (random.NextDouble() < rate - whole ? 1 : 0);
    }

    private static string RelativePath(Random r, int index)
    {
        var depth = 1 + r.Next(3);
        var parts = new List<string>();
        for (var d = 0; d < depth; d++)
        {
            parts.Add(Pick(r, Words) + (d == 0 ? "" : r.Next(10).ToString()));
        }

        parts.Add($"{Pick(r, Words)}_{index:D5}{Pick(r, Extensions)}");
        return string.Join('/', parts);
    }

    private static List<string> Filler(Random r, string ext, int targetBytes)
    {
        var lines = new List<string>();
        var size = 0;
        var indent = 0;
        lines.Add(ext switch
        {
            ".cs" => $"namespace {Pascal(r)}.{Pascal(r)};",
            ".js" => "'use strict';",
            ".py" => "import os",
            ".json" => "{",
            ".yaml" => "---",
            _ => $"# {Sentence(r, 3, 6)}",
        });

        while (size < targetBytes)
        {
            var line = ext switch
            {
                ".cs" => CsLine(r, ref indent),
                ".js" => JsLine(r),
                ".py" => PyLine(r),
                ".json" => JsonLine(r),
                ".yaml" => YamlLine(r),
                _ => MdLine(r),
            };
            lines.Add(line);
            size += line.Length + 1;
        }

        if (ext == ".json")
        {
            lines.Add("  \"end\": true");
            lines.Add("}");
        }

        return lines;
    }

    private static string CsLine(Random r, ref int indent)
    {
        var pad = new string(' ', 4 * (1 + r.Next(3)));
        return r.Next(10) switch
        {
            0 => $"{pad}// {Sentence(r, 4, 12)}",
            1 => $"{pad}private readonly string _{Camel(r)} = \"{Blob(r)}\";",
            2 => $"{pad}public {Pascal(r)} {Pascal(r)} {{ get; set; }}",
            3 => $"{pad}var {Camel(r)} = {Camel(r)}.{Pascal(r)}({Camel(r)}, {r.Next(1000)});",
            4 => $"{pad}if ({Camel(r)} is null) throw new ArgumentNullException(nameof({Camel(r)}));",
            5 => $"{pad}public async Task<{Pascal(r)}> {Pascal(r)}Async({Pascal(r)} {Camel(r)}, CancellationToken ct)",
            6 => $"{pad}return {Camel(r)}.{Pascal(r)}(\"{Sentence(r, 1, 4)}\");",
            7 => "",
            8 => $"{pad}{{",
            _ => $"{pad}}}",
        };
    }

    private static string JsLine(Random r) => r.Next(8) switch
    {
        0 => $"// {Sentence(r, 4, 12)}",
        1 => $"const {Camel(r)} = require('./{Camel(r)}');",
        2 => $"  const {Camel(r)} = \"{Blob(r)}\";",
        3 => $"function {Camel(r)}({Camel(r)}, {Camel(r)}) {{",
        4 => $"  return {Camel(r)}.{Camel(r)}({Camel(r)}) + {r.Next(100)};",
        5 => "}",
        6 => $"  {Camel(r)}.{Camel(r)} = {{ {Camel(r)}: {r.Next(10000)}, {Camel(r)}: '{Sentence(r, 1, 3)}' }};",
        _ => "",
    };

    private static string PyLine(Random r) => r.Next(8) switch
    {
        0 => $"# {Sentence(r, 4, 12)}",
        1 => $"def {Snake(r)}({Snake(r)}, {Snake(r)}=None):",
        2 => $"    {Snake(r)} = \"{Blob(r)}\"",
        3 => $"    return {Snake(r)}.{Snake(r)}({Snake(r)})",
        4 => $"    \"\"\"{Sentence(r, 5, 14)}.\"\"\"",
        5 => $"from {Snake(r)} import {Pascal(r)}",
        6 => $"    if {Snake(r)} > {r.Next(500)}:",
        _ => "",
    };

    private static string JsonLine(Random r) => r.Next(5) switch
    {
        0 => $"  \"{Camel(r)}\": \"{Blob(r)}\",",
        1 => $"  \"{Camel(r)}\": {r.Next(100000)},",
        2 => $"  \"{Camel(r)}\": \"{Sentence(r, 2, 8)}\",",
        3 => $"  \"{Camel(r)}\": [{r.Next(10)}, {r.Next(10)}, {r.Next(10)}],",
        _ => $"  \"{Camel(r)}\": {(r.Next(2) == 0 ? "true" : "false")},",
    };

    private static string YamlLine(Random r) => r.Next(6) switch
    {
        0 => $"# {Sentence(r, 4, 12)}",
        1 => $"{Snake(r)}:",
        2 => $"  {Snake(r)}: \"{Blob(r)}\"",
        3 => $"  {Snake(r)}: {r.Next(65536)}",
        4 => $"  - {Sentence(r, 2, 6)}",
        _ => $"  {Snake(r)}: {Snake(r)}",
    };

    private static string MdLine(Random r) => r.Next(6) switch
    {
        0 => $"## {Sentence(r, 2, 6)}",
        1 => $"- {Sentence(r, 4, 14)}",
        2 => "",
        3 => $"Set `{Snake(r)}` to the {Pick(r, Words)} {Pick(r, Words)} before calling `{Camel(r)}()`.",
        _ => Sentence(r, 10, 20) + ".",
    };

    private static string Blob(Random r)
    {
        var blob = Pick(r, BlobAlphabet, 16 + r.Next(72));
        return r.Next(3) == 0 ? blob + "==" : blob;
    }

    private static string Sentence(Random r, int min, int max)
    {
        var words = Enumerable.Range(0, min + r.Next(max - min + 1)).Select(_ => Pick(r, Words)).ToArray();
        words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..];
        return string.Join(' ', words);
    }

    private static string Camel(Random r)
    {
        var p = Pascal(r);
        return char.ToLowerInvariant(p[0]) + p[1..];
    }

    private static string Pascal(Random r) =>
        string.Concat(Enumerable.Range(0, 1 + r.Next(3)).Select(_ => Pick(r, Words)).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    private static string Snake(Random r) => string.Join('_', Enumerable.Range(0, 1 + r.Next(3)).Select(_ => Pick(r, Words)));

    private static T Pick<T>(Random r, IReadOnlyList<T> items) => items[r.Next(items.Count)];

    private static string Pick(Random r, string alphabet, int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = alphabet[r.Next(alphabet.Length)];
        }

        return new string(chars);
    }

    private static string Display(string root, string relative) =>
        root.EndsWith('/') ? root + relative : root + "/" + relative;

    private static string Redact(string secret)
    {
        var data = Encoding.UTF8.GetBytes(secret);
        var hash = SHA256.HashData(data);
        return $"[REDACTED len={data.Length} fp={Convert.ToHexStringLower(hash.AsSpan(0, 4))}]";
    }
}
