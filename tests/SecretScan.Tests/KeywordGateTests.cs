using System.Text;
using System.Text.RegularExpressions;
using SecretScan.Rules;

namespace SecretScan.Tests;

/// <summary>
/// The detector gates each rule with a case-insensitive (OrdinalIgnoreCase) keyword search over the
/// original text instead of gitleaks' "lower-cased text contains keyword". These tests show that the
/// two gates agree on samples and random keyword soup. NOTE: the original claim "the gates can only
/// disagree on texts where the rule regex cannot match" is false for slack-webhook-url (its unescaped
/// '.' lets a match omit the keyword); the detector therefore falls back to the lower-case gate for
/// texts containing a non-ASCII case-folding character (see KeywordGateCounterexampleTests).
/// </summary>
public class KeywordGateTests
{
    // Non-ASCII characters whose invariant case mapping touches an ASCII letter.
    private static readonly (char Ascii, char Variant)[] TrickyVariants =
    [
        ('k', '\u212A'), // KELVIN SIGN lower-cases to 'k'
        ('s', '\u017F'), // LATIN SMALL LETTER LONG S upper-cases to 'S'
        ('i', '\u0130'), // LATIN CAPITAL LETTER I WITH DOT ABOVE
        ('i', '\u0131'), // LATIN SMALL LETTER DOTLESS I
        ('a', '\u00C5'), // A WITH RING (sanity: unrelated letter)
    ];

    private static bool LowerCaseGate(Rule rule, string text)
    {
        var lowered = text.ToLowerInvariant();
        return rule.Keywords.Count == 0 || rule.Keywords.Any(k => lowered.Contains(k, StringComparison.Ordinal));
    }

    private static bool SearchValuesGate(Rule rule, string text) =>
        rule.KeywordSearch is null || text.AsSpan().ContainsAny(rule.KeywordSearch);

    private static void AssertGatesAgreeWhereRegexMatches(Rule rule, string text)
    {
        if (LowerCaseGate(rule, text) != SearchValuesGate(rule, text))
        {
            Assert.False(rule.Regex.IsMatch(text), $"{rule.Id}: gates disagree on a text the regex matches");
        }
    }

    [Fact]
    public void EveryRuleHasAKeywordSearchMatchingItsKeywords()
    {
        foreach (var rule in RuleSet.All)
        {
            Assert.NotNull(rule.KeywordSearch);
            foreach (var keyword in rule.Keywords)
            {
                Assert.True(keyword.AsSpan().ContainsAny(rule.KeywordSearch!), rule.Id);
                Assert.True(keyword.ToUpperInvariant().AsSpan().ContainsAny(rule.KeywordSearch!), rule.Id);
            }
        }
    }

    /// <summary>
    /// Keywords whose letters sit inside a <c>(?i)</c> scope of the rule regex. Every other keyword is a
    /// case-sensitive ASCII literal of its regex, so a match always contains it verbatim.
    /// Exhaustively checks all UTF-16 code units: the regex must only accept ASCII case variants,
    /// which OrdinalIgnoreCase also accepts.
    /// </summary>
    [Theory]
    [InlineData("npm-access-token", "npm_")]
    [InlineData("private-key", "-----begin")]
    public void CaseInsensitiveKeywordLettersOnlyMatchAsciiCaseVariants(string ruleId, string keyword)
    {
        Assert.Contains(keyword, RuleSet.Find(ruleId)!.Keywords);
        foreach (var letter in keyword.Distinct())
        {
            var regex = new Regex("^(?i:" + Regex.Escape(letter.ToString()) + ")$", Rule.RuleRegexOptions);
            for (var c = 0; c <= char.MaxValue; c++)
            {
                var candidate = ((char)c).ToString();
                if (regex.IsMatch(candidate))
                {
                    Assert.True(
                        c < 128 && string.Equals(candidate, letter.ToString(), StringComparison.OrdinalIgnoreCase),
                        $"(?i){letter} matches U+{c:X4}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(RuleIdData))]
    public void GatesAgreeOnSamplesAndTheirNonAsciiCaseVariants(string ruleId)
    {
        var rule = RuleSet.Find(ruleId)!;
        for (var seed = 1; seed <= 5; seed++)
        {
            var sample = TestSecrets.For(ruleId, seed);
            var texts = new List<string>
            {
                $"x = \"{sample.Value}\"\n",
                $"x = \"{sample.Value}\"\n".ToUpperInvariant(),
                $"x = \"{sample.Value}\"\n".ToLowerInvariant(),
            };

            foreach (var (ascii, variant) in TrickyVariants)
            {
                foreach (var baseText in texts.ToArray())
                {
                    texts.Add(baseText.Replace(ascii, variant).Replace(char.ToUpperInvariant(ascii), variant));
                    // Keep the real token intact, but add a decoy keyword with the variant elsewhere.
                    foreach (var keyword in rule.Keywords)
                    {
                        texts.Add(keyword.Replace(ascii, variant) + "\n" + baseText);
                    }
                }
            }

            Assert.True(rule.Regex.IsMatch(texts[0]), $"{ruleId}: sample must match");
            Assert.True(SearchValuesGate(rule, texts[0]) && LowerCaseGate(rule, texts[0]));
            foreach (var text in texts)
            {
                AssertGatesAgreeWhereRegexMatches(rule, text);
            }
        }
    }

    [Fact]
    public void KelvinSignKeywordDoesNotChangeFindings()
    {
        // "A\u212AIA..." lower-cases to "akia..." (old gate passes) but the aws regex needs ASCII "AKIA".
        var text = "key = A\u212AIAZ7FAKEDUMMY2ABCD\n";
        var rule = RuleSet.Find("aws-access-token")!;
        Assert.True(LowerCaseGate(rule, text));
        Assert.False(SearchValuesGate(rule, text));
        Assert.DoesNotMatch(rule.Regex, text);
        Assert.Empty(TestUtil.Detect(text, "aws-access-token"));
    }

    [Fact]
    public void GatesAgreeOnRandomKeywordSoup()
    {
        var alphabet = new StringBuilder("aAkKsSiIeEyYbBgGnNpPmM_-.0123456789/: \n\"'");
        foreach (var (_, variant) in TrickyVariants)
        {
            alphabet.Append(variant);
        }

        var pieces = RuleSet.All.SelectMany(r => r.Keywords).Concat(RuleSet.All.Select(r => TestSecrets.For(r.Id).Value)).ToArray();
        var random = new Random(12345);
        for (var i = 0; i < 20_000; i++)
        {
            var builder = new StringBuilder();
            var parts = random.Next(1, 6);
            for (var p = 0; p < parts; p++)
            {
                builder.Append(random.Next(3) == 0
                    ? pieces[random.Next(pieces.Length)]
                    : TestSecrets.Random(random, alphabet.ToString(), random.Next(0, 12)));
            }

            var text = builder.ToString();
            foreach (var rule in RuleSet.All)
            {
                AssertGatesAgreeWhereRegexMatches(rule, text);
            }
        }
    }

    [Fact]
    public void GatesAgreeOnFixtureFiles()
    {
        var fixtures = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "fixtures"));
        Assert.True(Directory.Exists(fixtures), fixtures);
        foreach (var file in Directory.EnumerateFiles(fixtures, "*", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (var rule in RuleSet.All)
            {
                AssertGatesAgreeWhereRegexMatches(rule, text);
            }
        }
    }

    public static IEnumerable<object[]> RuleIdData() => TestSecrets.RuleIds.Select(id => new object[] { id });
}
