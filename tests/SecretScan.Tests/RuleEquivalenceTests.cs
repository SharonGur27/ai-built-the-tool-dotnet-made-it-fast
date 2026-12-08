using System.Globalization;
using System.Text.RegularExpressions;
using SecretScan.Rules;

namespace SecretScan.Tests;

/// <summary>Minimal reader for the verbatim Gitleaks TOML excerpt in docs/.</summary>
public sealed record TomlRule(
    string Id,
    string Description,
    string Regex,
    double Entropy,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> AllowlistRegexes,
    IReadOnlyList<string> AllowlistPaths);

public static class GitleaksToml
{
    public static IReadOnlyList<TomlRule> Load(string path)
    {
        var rules = new List<TomlRule>();
        var lines = File.ReadAllLines(path);
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() != "[[rules]]")
            {
                continue;
            }

            string id = "", description = "", regex = "";
            double entropy = 0;
            var keywords = new List<string>();
            var allowRegexes = new List<string>();
            var allowPaths = new List<string>();
            for (i++; i < lines.Length && lines[i].Trim() != "[[rules]]"; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("id = ", StringComparison.Ordinal))
                {
                    id = Unquote(line[5..]);
                }
                else if (line.StartsWith("description = ", StringComparison.Ordinal))
                {
                    description = Unquote(line[14..]);
                }
                else if (line.StartsWith("regex = ", StringComparison.Ordinal))
                {
                    regex = Unquote(line[8..]);
                }
                else if (line.StartsWith("entropy = ", StringComparison.Ordinal))
                {
                    entropy = double.Parse(line[10..], CultureInfo.InvariantCulture);
                }
                else if (line.StartsWith("keywords = ", StringComparison.Ordinal))
                {
                    i = ReadArray(lines, i, line[11..], keywords);
                }
                else if (line.StartsWith("regexes = ", StringComparison.Ordinal))
                {
                    i = ReadArray(lines, i, line[10..], allowRegexes);
                }
                else if (line.StartsWith("paths = ", StringComparison.Ordinal))
                {
                    i = ReadArray(lines, i, line[8..], allowPaths);
                }
            }

            i--;
            rules.Add(new TomlRule(id, description, regex, entropy, keywords, allowRegexes, allowPaths));
        }

        return rules;
    }

    private static int ReadArray(string[] lines, int i, string rest, List<string> into)
    {
        rest = rest.Trim();
        if (rest.EndsWith(']'))
        {
            into.AddRange(rest.TrimStart('[').TrimEnd(']').Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Unquote));
            return i;
        }

        for (i++; lines[i].Trim() != "]"; i++)
        {
            into.Add(Unquote(lines[i].Trim().TrimEnd(',')));
        }

        return i;
    }

    private static string Unquote(string value)
    {
        value = value.Trim();
        if (value.StartsWith("'''", StringComparison.Ordinal))
        {
            return value[3..^3];
        }

        if (value.StartsWith('"'))
        {
            return value[1..^1];
        }

        throw new FormatException($"unexpected TOML value: {value}");
    }
}

public class RuleTableTests
{
    private static readonly IReadOnlyList<TomlRule> Toml =
        GitleaksToml.Load(Path.Combine(TestUtil.RepoRoot, "docs", "gitleaks-rules-excerpt.toml"));

    [Fact]
    public void RuleTableMatchesTheVerbatimGitleaksExcerpt()
    {
        Assert.Equal(Toml.Select(t => t.Id), RuleSet.All.Select(r => r.Id));
        foreach (var (toml, rule) in Toml.Zip(RuleSet.All))
        {
            Assert.Equal(toml.Regex, rule.OriginalRegex);
            Assert.Equal(toml.Description, rule.Description);
            Assert.Equal(toml.Entropy, rule.Entropy);
            Assert.Equal(toml.Keywords, rule.Keywords);
            Assert.Equal(toml.AllowlistRegexes, rule.OriginalAllowlistRegexes);
        }
    }

    [Fact]
    public void OnlyGithubPatHasAPathAllowlistAndItIsNotReproduced()
    {
        var withPaths = Assert.Single(Toml, t => t.AllowlistPaths.Count > 0);
        Assert.Equal("github-pat", withPaths.Id);
    }

    [Fact]
    public void RuleIdsAreUniqueAndSortedAndKeywordsLowercase()
    {
        var ids = RuleSet.All.Select(r => r.Id).ToList();
        Assert.Equal(14, ids.Count);
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
        Assert.All(RuleSet.All.SelectMany(r => r.Keywords), k => Assert.Equal(k.ToLowerInvariant(), k));
    }

    [Fact]
    public void EquivalentGitleaksConfigContainsTheSameRules()
    {
        var config = GitleaksToml.Load(Path.Combine(TestUtil.RepoRoot, "docs", "gitleaks-equivalent.toml"));

        Assert.Equal(Toml, config, new TomlRuleComparer());
        var lines = File.ReadAllLines(Path.Combine(TestUtil.RepoRoot, "docs", "gitleaks-equivalent.toml"))
            .Select(l => l.Trim())
            .Where(l => !l.StartsWith('#'))
            .ToList();
        Assert.DoesNotContain(lines, l => l.StartsWith("[extend]", StringComparison.Ordinal) || l.StartsWith("useDefault", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("[allowlist]", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("title = ", StringComparison.Ordinal));
    }

    private sealed class TomlRuleComparer : IEqualityComparer<TomlRule>
    {
        public bool Equals(TomlRule? x, TomlRule? y) =>
            x is not null && y is not null && x.Id == y.Id && x.Description == y.Description && x.Regex == y.Regex &&
            x.Entropy == y.Entropy && x.Keywords.SequenceEqual(y.Keywords) &&
            x.AllowlistRegexes.SequenceEqual(y.AllowlistRegexes) && x.AllowlistPaths.SequenceEqual(y.AllowlistPaths);

        public int GetHashCode(TomlRule obj) => obj.Id.GetHashCode();
    }
}

/// <summary>
/// Compares each translated regex with the original Gitleaks regex compiled as-is by .NET.
/// They must agree on ASCII input and differ exactly where .NET's Unicode-aware \w, \s and \b
/// differ from RE2's ASCII definitions (documented in docs/RULES.md).
/// </summary>
public class RuleEquivalenceTests
{
    private static readonly string[] Prefixes = ["", " ", "x", "_", "9", "=", "\"", "'", "-", "/", ".", "\n", "\\"];
    private static readonly string[] Suffixes = ["", "\n", "\r\n", " ", "\t", "\"", "'", "`", ";", ",", "x", "_", "-", ".", "=", "\\n", "\\r", "\\t", "\f"];
    private static readonly HashSet<string> TranslatedIdentically =
        ["github-oauth", "github-pat", "private-key", "shopify-access-token", "slack-bot-token", "slack-webhook-url"];

    public static TheoryData<string> Rules => new(TestSecrets.RuleIds);

    private static Regex Original(Rule rule) => new(rule.OriginalRegex, RegexOptions.CultureInvariant);

    private static string Describe(Regex regex, string input) =>
        string.Join(" | ", regex.Matches(input).Select(m =>
            $"{m.Index}+{m.Length}:" + string.Join(",", m.Groups.Cast<Group>().Skip(1).Select(g => g.Success ? g.Value : "<none>"))));

    private static IEnumerable<string> AsciiInputs(string ruleId)
    {
        var samples = Enumerable.Range(1, 3).Select(seed => TestSecrets.For(ruleId, seed).Value).ToList();
        var variants = new List<string>();
        foreach (var s in samples)
        {
            variants.Add(s);
            variants.Add(s[..^1]);
            variants.Add(s[..^2] + "!" + s[^1]);
            variants.Add(s.ToUpperInvariant());
            variants.Add(s.ToLowerInvariant());
            variants.Add(s + s);
            variants.Add(s + " " + s);
        }

        foreach (var v in variants)
        {
            foreach (var p in Prefixes)
            {
                foreach (var x in Suffixes)
                {
                    yield return p + v + x;
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Rules))]
    public void TranslatedAndOriginalAgreeOnAsciiInput(string ruleId)
    {
        var rule = RuleSet.Find(ruleId)!;
        var original = Original(rule);
        var matched = 0;

        foreach (var input in AsciiInputs(ruleId))
        {
            var expected = Describe(original, input);
            Assert.True(expected == Describe(rule.Regex, input), $"{ruleId} disagrees on {input}");
            matched += expected.Length > 0 ? 1 : 0;
        }

        Assert.True(matched > 0);
    }

    [Theory]
    [MemberData(nameof(Rules))]
    public void RulesWithoutRe2SpecificConstructsAreCopiedVerbatim(string ruleId)
    {
        var rule = RuleSet.Find(ruleId)!;
        var usesRe2Specifics = rule.OriginalRegex.Contains(@"\w") || rule.OriginalRegex.Contains(@"\b") ||
                               rule.OriginalRegex.Contains(@"\s;") || rule.OriginalRegex.Contains("$");

        Assert.Equal(!usesRe2Specifics, TranslatedIdentically.Contains(ruleId));
        if (!usesRe2Specifics)
        {
            Assert.Equal(rule.OriginalRegex, rule.TranslatedRegex);
        }
    }

    public static TheoryData<string, string> DocumentedDifferences()
    {
        var data = new TheoryData<string, string>();
        string V(string id) => TestSecrets.For(id).Value;

        // Unicode letter before a leading \b: RE2 sees a boundary, .NET does not.
        foreach (var id in new[] { "aws-access-token", "gcp-api-key", "jwt", "npm-access-token", "sendgrid-api-token", "stripe-access-token" })
        {
            data.Add(id, "\u00e9" + V(id) + "\"");
        }

        // Unicode letter after the trailing \b of the AWS rule.
        data.Add("aws-access-token", V("aws-access-token") + "\u00e9");

        // Unicode letter inside \w runs: allowed by .NET \w, not by RE2 \w.
        data.Add("gcp-api-key", V("gcp-api-key")[..^1] + "\u00e9\"");
        data.Add("github-fine-grained-pat", V("github-fine-grained-pat")[..^1] + "\u00e9");
        data.Add("gitlab-pat", V("gitlab-pat")[..^1] + "\u00e9");

        // \v and NBSP terminate in .NET \s but not in RE2 \s.
        foreach (var id in new[] { "gcp-api-key", "jwt", "npm-access-token", "sendgrid-api-token", "stripe-access-token" })
        {
            data.Add(id, V(id) + "\v");
            data.Add(id, V(id) + "\u00a0");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(DocumentedDifferences))]
    public void TranslatedAndOriginalDifferOnDocumentedUnicodeEdgeCases(string ruleId, string input)
    {
        var rule = RuleSet.Find(ruleId)!;

        Assert.NotEqual(Describe(Original(rule), input), Describe(rule.Regex, input));
    }

    [Fact]
    public void DollarDiffersOnlyBeforeAFinalNewline()
    {
        // RE2 '$' (no multiline) is end of text; .NET '$' also matches before a final '\n'.
        Assert.Matches(new Regex("abc$"), "abc\n");
        Assert.DoesNotMatch(new Regex(@"abc\z"), "abc\n");

        var aws = RuleSet.Find("aws-access-token")!;
        Assert.Matches(new Regex(aws.OriginalAllowlistRegexes[0]), "xEXAMPLE\n");
        Assert.DoesNotMatch(aws.Allowlist[0], "xEXAMPLE\n");
    }

    [Theory]
    [InlineData("gcp-api-key")]
    [InlineData("jwt")]
    [InlineData("npm-access-token")]
    [InlineData("sendgrid-api-token")]
    [InlineData("stripe-access-token")]
    public void DollarTranslationIsUnobservableInRulesBecauseNewlineIsInTheWhitespaceClass(string ruleId)
    {
        var rule = RuleSet.Find(ruleId)!;
        var input = TestSecrets.For(ruleId).Value + "\n";

        Assert.Equal(Describe(Original(rule), input), Describe(rule.Regex, input));
    }

    [Fact]
    public void DotNetCaseFoldingKelvinAndLongS()
    {
        // Documented in docs/RULES.md. RE2 folds k/K/U+212A and s/S/U+017F.
        // .NET (CultureInvariant) folds the Kelvin sign but not the long s.
        Assert.Matches(new Regex("(?i)k", RegexOptions.CultureInvariant), "\u212A");
        Assert.DoesNotMatch(new Regex("(?i)s", RegexOptions.CultureInvariant), "\u017F");
        Assert.DoesNotMatch(new Regex("(?i)[a-z]", RegexOptions.CultureInvariant), "\u017F");

        var key = TestSecrets.For("private-key").Value;
        var privateKey = RuleSet.Find("private-key")!.Regex;
        Assert.Matches(privateKey, key.Replace("PRIVATE KEY", "PRIVATE \u212AEY"));
        Assert.DoesNotMatch(privateKey, key.Replace("BEGIN PRIVATE", "BEGIN \u017F PRIVATE")); // RE2 would match
    }

    [Fact]
    public void AsciiBoundaryIsKeptOutsideCaseInsensitiveScope()
    {
        // Under (?i) .NET widens [A-Za-z] to include the Kelvin sign; RE2's \b is never affected by (?i).
        var npm = TestSecrets.For("npm-access-token").Value;

        Assert.Single(TestUtil.Detect("\u212A" + npm + "\n"));
    }
}
