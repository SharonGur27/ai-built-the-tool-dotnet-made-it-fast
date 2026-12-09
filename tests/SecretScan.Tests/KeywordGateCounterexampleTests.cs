using SecretScan.Rules;

namespace SecretScan.Tests;

/// <summary>
/// Regression tests for a flaw found while validating E2: the slack-webhook-url regex uses unescaped
/// '.' in "hooks.slack.com", so a match need not contain the keyword "hooks.slack.com" at all, and the
/// keyword gate is then decided by text elsewhere in the file. There, the lower-case gate and an
/// OrdinalIgnoreCase gate disagree on non-ASCII case variants (U+212A KELVIN SIGN lower-cases to 'k';
/// U+017F LONG S upper-cases to 'S'), so a gate based only on OrdinalIgnoreCase changes findings.
/// </summary>
public class KeywordGateCounterexampleTests
{
    private const string Path43 = "T0000000000B000000000000000000000000000XYZW1";

    private static bool LowerCaseGate(Rule rule, string text)
    {
        var lowered = text.ToLowerInvariant();
        return rule.Keywords.Count == 0 || rule.Keywords.Any(k => lowered.Contains(k, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("hoo\u212As.slack.com")] // KELVIN SIGN: lower-case gate passes, OrdinalIgnoreCase does not
    [InlineData("hooks.\u017Flack.com")] // LONG S: OrdinalIgnoreCase passes, lower-case gate does not
    public void SlackWebhookFindingsFollowTheLowerCaseGate(string decoy)
    {
        var rule = RuleSet.Find("slack-webhook-url")!;
        // The match itself uses '-' where the keyword has '.', so it does not contain the keyword.
        var text = decoy + "\nurl = hooks-slack-com/services/" + Path43 + "\n";
        Assert.Matches(rule.Regex, text);

        var expected = LowerCaseGate(rule, text) ? 1 : 0;
        Assert.Equal(expected, TestUtil.Detect(text, "slack-webhook-url").Count);
    }

    [Fact]
    public void FoldingSetContainsKnownTrickyCharacters()
    {
        var set = Scanning.Detector.BuildNonAsciiCaseFoldingToAscii();
        Assert.Contains('\u212A', set); // KELVIN SIGN
        Assert.All(set, c => Assert.True(c >= 0x80));
    }

    /// <summary>
    /// Exhaustive check of the fast path: for every keyword, every position and every non-ASCII UTF-16
    /// code unit outside the folding set, the OrdinalIgnoreCase SearchValues gate and the lower-case
    /// gate agree. Texts that contain a folding-set character use the lower-case gate itself.
    /// </summary>
    [Fact]
    public void FastGateEqualsLowerCaseGateOutsideFoldingSet()
    {
        var folding = new HashSet<char>(Scanning.Detector.BuildNonAsciiCaseFoldingToAscii());
        foreach (var rule in RuleSet.All)
        {
            foreach (var keyword in rule.Keywords)
            {
                foreach (var variant in new[] { keyword, keyword.ToUpperInvariant() })
                {
                    var chars = variant.ToCharArray();
                    for (var i = 0; i < chars.Length; i++)
                    {
                        var original = chars[i];
                        for (int c = 0x80; c <= char.MaxValue; c++)
                        {
                            if (folding.Contains((char)c) || char.IsSurrogate((char)c))
                            {
                                continue;
                            }

                            chars[i] = (char)c;
                            var text = new string(chars);
                            var fast = text.AsSpan().ContainsAny(rule.KeywordSearch!);
                            if (fast != LowerCaseGate(rule, text))
                            {
                                Assert.Fail($"{rule.Id}: gates differ for keyword '{keyword}' with U+{c:X4} at {i}");
                            }
                        }

                        chars[i] = original;
                    }
                }
            }
        }
    }
}