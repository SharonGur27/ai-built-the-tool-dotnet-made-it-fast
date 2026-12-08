using SecretScan.Rules;
using SecretScan.Scanning;
using static SecretScan.Tests.TestUtil;

namespace SecretScan.Tests;

public class TruePositiveTests
{
    public static TheoryData<string> Rules => new(TestSecrets.RuleIds);

    [Theory]
    [MemberData(nameof(Rules))]
    public void EveryRuleFindsItsSyntheticCredential(string ruleId)
    {
        var sample = TestSecrets.For(ruleId);
        var text = $"// config\nvalue = \"{sample.Value}\"\nother = 1\n";

        var detection = Assert.Single(Detect(text));

        Assert.Equal(ruleId, detection.RuleId);
        Assert.Equal(2, detection.Line);
        Assert.Equal(sample.Secret, detection.Secret);
    }

    [Theory]
    [MemberData(nameof(Rules))]
    public void EveryRuleFindsSeveralDistinctSeeds(string ruleId)
    {
        for (var seed = 2; seed < 12; seed++)
        {
            var sample = TestSecrets.For(ruleId, seed);
            var detection = Assert.Single(Detect($"x = '{sample.Value}'\n"));
            Assert.Equal(sample.Secret, detection.Secret);
        }
    }

    [Fact]
    public void SecretGroupExcludesTheTrailingDelimiter()
    {
        var sample = TestSecrets.For("gcp-api-key");

        var detection = Assert.Single(Detect($"key: '{sample.Value}';"));

        Assert.Equal(sample.Value, detection.Secret);
    }
}

public class FalsePositiveTests
{
    [Theory]
    [InlineData("token = \"ghp_FAKE0123456789abcdefghijklmnopqrstu\"")] // 35 chars after prefix
    [InlineData("token = \"gho_FAKE0123456789abcdefghijklmnopqrs\"")] // 33 chars
    [InlineData("token = \"glpat-FAKE-0123456789abc\"")] // 18 chars
    [InlineData("shopify = shpat_0000000000000000000000000000FAKE")] // charset: not hex
    [InlineData("aws = AKIAFAKE1DUMMY1ABCDEF")] // '1' is not in [A-Z2-7]
    [InlineData("aws = AKIAFAKEDUMMY234567XY")] // 18 chars after prefix, no trailing boundary
    [InlineData("key = FAKE0123456789abcdefghijklmnopqrstuvwxyz")] // no prefix
    [InlineData("gh_FAKE0123456789abcdefghijklmnopqrstuv")] // wrong prefix
    [InlineData("the npm_ token lives in the vault")] // keyword present, regex not matching
    [InlineData("the sk_test_ key is configured elsewhere")] // keyword present, too short
    [InlineData("xoxb-123456789-1234567890FAKE")] // first number too short
    [InlineData("https://hooks.slack.com/services/TOO/SHORT")] // path too short
    [InlineData("-----BEGIN PRIVATE KEY-----\nshort\n-----END PRIVATE KEY-----")] // body < 64
    public void NearMissesAreNotReported(string text)
    {
        Assert.Empty(Detect(text));
    }

    [Fact]
    public void LowEntropyGithubPatIsRejected()
    {
        var text = "token = ghp_" + new string('a', 36);

        Assert.Single(Detector.Detect(text, [new Rule("probe", "", "", "ghp_[0-9a-zA-Z]{36}", [], 0)]));
        Assert.Empty(Detect(text));
    }

    [Fact]
    public void EntropyThresholdIsInclusive()
    {
        // 8 distinct symbols in an 8-char secret has entropy exactly 3; gitleaks skips when entropy <= threshold.
        Assert.Equal(3.0, ShannonEntropy.Compute("abcdefgh"), 12);
        var rule = new Rule("probe", "", "", "(abcdefgh)", [], 3);

        Assert.Empty(Detector.Detect("abcdefgh", [rule]));
    }

    [Fact]
    public void AwsExampleKeyIsAllowlisted()
    {
        const string example = "AKIAIOSFODNN7EXAMPLE";
        Assert.True(ShannonEntropy.Compute(example) > 3, "must pass entropy so the allowlist is what rejects it");

        Assert.Empty(Detect($"aws_access_key_id = {example}\n"));
        Assert.Single(Detect("aws_access_key_id = AKIAIOSFODNN7EXAMPLF\n"));
    }

    [Fact]
    public void GcpAllowlistedLiteralIsIgnoredButNeighbourValueIsNot()
    {
        Assert.Empty(Detect("key = \"AIzaSyabcdefghijklmnopqrstuvwxyz1234567\"\n"));
        Assert.Single(Detect("key = \"AIzaSyabcdefghijklmnopqrstuvwxyz1234568\"\n"));
    }

    [Fact]
    public void GitleaksAllowCommentSuppressesOnlyItsLine()
    {
        var a = TestSecrets.For("github-pat", 1).Value;
        var b = TestSecrets.For("github-pat", 2).Value;
        var text = $"x = \"{a}\" # gitleaks:allow\ny = \"{b}\"\n";

        var detection = Assert.Single(Detect(text));

        Assert.Equal(2, detection.Line);
        Assert.Equal(b, detection.Secret);
    }

    [Fact]
    public void GitleaksAllowAnywhereInAMultiLineMatchSuppressesIt()
    {
        var key = TestSecrets.For("private-key").Value;
        var text = "# gitleaks:allow\n" + key + "\n";
        var suppressed = key.Replace("-----END", "gitleaks:allow -----END");

        Assert.Single(Detect(text)); // marker on a different line
        Assert.Empty(Detect(suppressed + "\n"));
    }
}

public class FalseNegativeGuardTests
{
    [Fact]
    public void SecretAtEndOfFileWithoutNewline()
    {
        var stripe = TestSecrets.For("stripe-access-token").Value;

        var detection = Assert.Single(Detect("a\nb\nkey=" + stripe));

        Assert.Equal(3, detection.Line);
        Assert.Equal(stripe, detection.Secret);
    }

    [Fact]
    public void SecretFollowedByLiteralBackslashN()
    {
        var gcp = TestSecrets.For("gcp-api-key").Value;
        var npm = TestSecrets.For("npm-access-token").Value;

        var detections = Detect($"{{\"a\":\"{gcp}\\nnext\",\"b\":\"{npm}\\rmore\"}}");

        Assert.Equal([gcp, npm], detections.Select(d => d.Secret));
    }

    [Fact]
    public void SecretAtStartOfFile()
    {
        var aws = TestSecrets.For("aws-access-token").Value;

        var detection = Assert.Single(Detect(aws + " is the key"));

        Assert.Equal(1, detection.Line);
        Assert.Equal(0, detection.Start);
    }

    [Fact]
    public void CrlfLineEndings()
    {
        var jwt = TestSecrets.For("jwt").Value;
        var pat = TestSecrets.For("github-pat").Value;

        var detections = Detect($"line1\r\nline2\r\ntoken={jwt}\r\npat={pat}\r\n");

        Assert.Equal([(3, jwt), (4, pat)], detections.Select(d => (d.Line, d.Secret)));
    }

    [Fact]
    public void MultiLinePrivateKeyReportsTheStartLine()
    {
        var key = TestSecrets.For("private-key").Value;
        var text = "header\n\n" + key + "\ntrailer\n";

        var detection = Assert.Single(Detect(text));

        Assert.Equal("private-key", detection.RuleId);
        Assert.Equal(3, detection.Line);
        Assert.Equal(key, detection.Secret);
    }

    [Fact]
    public void PrivateKeyWithCrlfIncludesCarriageReturnsInTheSecret()
    {
        var key = TestSecrets.For("private-key").Value.Replace("\n", "\r\n");

        var detection = Assert.Single(Detect("x\r\n" + key + "\r\n"));

        Assert.Equal(2, detection.Line);
        Assert.Equal(key, detection.Secret);
    }

    [Fact]
    public void TrailingNewlineIsTrimmedFromTheMatch()
    {
        var jwt = TestSecrets.For("jwt").Value;

        var detection = Assert.Single(Detect(jwt + "\n"));

        Assert.Equal(jwt, detection.Secret);
    }
}

public class CaseSensitivityTests
{
    [Fact]
    public void UppercaseGithubPrefixDoesNotMatch()
    {
        var pat = TestSecrets.For("github-pat").Value;

        Assert.Empty(Detect("GHP_" + pat[4..]));
        Assert.Single(Detect(pat));
    }

    [Fact]
    public void NpmRuleIsCaseInsensitive()
    {
        var npm = TestSecrets.For("npm-access-token").Value;
        var upper = npm.ToUpperInvariant();

        var detection = Assert.Single(Detect($"token: {upper}\n"));

        Assert.Equal("npm-access-token", detection.RuleId);
        Assert.Equal(upper, detection.Secret);
    }

    [Fact]
    public void KeywordGatingIsCaseInsensitive()
    {
        var key = TestSecrets.For("private-key").Value.ToLowerInvariant();

        var detection = Assert.Single(Detect(key));

        Assert.Equal("private-key", detection.RuleId);
    }

    [Fact]
    public void SendgridPrefixIsCaseSensitiveButBodyIsNot()
    {
        var sg = TestSecrets.For("sendgrid-api-token").Value;

        Assert.Single(Detect($"k = '{sg.ToUpperInvariant()}'"));
        Assert.Empty(Detect($"k = 'sg.{sg[3..]}'"));
    }

    [Fact]
    public void KeywordGatingIsSemanticForSlackWebhookDot()
    {
        // The regex's unescaped '.' matches any char, but the keyword requires the literal host.
        var path = "/services/TFAKE0000/BDUMMY0000/abcdefghijklmnopqrstuvwx";
        var lookalike = "https://hooksXslack.com" + path;
        var real = "https://hooks.slack.com" + path;

        Assert.Empty(Detect(lookalike));
        Assert.Equal([lookalike, real], Detect(lookalike + "\n" + real).Select(d => d.Secret));
    }

    [Fact]
    public void KeywordFromAnotherRuleDoesNotEnableARule()
    {
        // "ey" is present (jwt keyword) but nothing else matches.
        Assert.Empty(Detect("they say hey to the key\n"));
    }
}

public class BoundaryTests
{
    private static readonly string Aws = TestSecrets.For("aws-access-token").Value;

    [Theory]
    [InlineData("x")]
    [InlineData("_")]
    [InlineData("9")]
    public void AwsNotMatchedAfterAsciiWordChar(string prefix)
    {
        Assert.Empty(Detect(prefix + Aws));
    }

    [Theory]
    [InlineData("-")]
    [InlineData("=")]
    [InlineData("\"")]
    [InlineData(" ")]
    public void AwsMatchedAfterNonWordChar(string prefix)
    {
        Assert.Single(Detect(prefix + Aws));
    }

    [Theory]
    [InlineData("\u00e9")] // é
    [InlineData("\u0416")] // Cyrillic Zhe
    [InlineData("\u0663")] // Arabic-Indic digit three
    public void NonAsciiLetterIsABoundaryLikeRe2(string adjacent)
    {
        Assert.Single(Detect(adjacent + Aws));
        Assert.Single(Detect(Aws + adjacent));
    }

    [Fact]
    public void NonAsciiLetterIsNotPartOfRe2WordClass()
    {
        // gcp body is [\w-]{35}; RE2 \w is ASCII, so 'é' cannot be one of the 35 characters.
        var gcp = TestSecrets.For("gcp-api-key").Value;
        var withAccent = gcp[..^1] + "\u00e9";

        Assert.Empty(Detect($"'{withAccent}'"));
    }

    [Fact]
    public void JwtAndStripeRequireATrailingDelimiter()
    {
        var jwt = TestSecrets.For("jwt").Value;
        var stripe = TestSecrets.For("stripe-access-token").Value;

        Assert.Empty(Detect(jwt + ","));
        Assert.Empty(Detect(stripe + ","));
        Assert.Empty(Detect(stripe + "\v")); // \v is not in RE2 \s
        Assert.Single(Detect(jwt + ";"));
        Assert.Single(Detect(stripe + "`"));
        Assert.Single(Detect(stripe + "\t"));
    }

    [Fact]
    public void StripeNotMatchedAfterWordChar()
    {
        var stripe = TestSecrets.For("stripe-access-token").Value;

        Assert.Empty(Detect("x" + stripe + "\n"));
        Assert.Single(Detect("/" + stripe + "\n"));
    }

    [Fact]
    public void GithubPatHasNoTrailingBoundary()
    {
        // Gitleaks' regex has no trailing boundary, so a longer run still yields the first 36 chars.
        var pat = TestSecrets.For("github-pat").Value;

        var detection = Assert.Single(Detect(pat + "XYZ"));

        Assert.Equal(pat, detection.Secret);
    }
}

public class MultipleFindingTests
{
    [Fact]
    public void SeveralMatchesOnOneLineAreOrderedByOffset()
    {
        var a = TestSecrets.For("github-pat", 1).Value;
        var b = TestSecrets.For("github-pat", 2).Value;

        var detections = Detect($"{a} {b}");

        Assert.Equal([a, b], detections.Select(d => d.Secret));
        Assert.All(detections, d => Assert.Equal(1, d.Line));
    }

    [Fact]
    public void SameLineFindingsAreOrderedByRuleIdThenOffset()
    {
        var stripe = TestSecrets.For("stripe-access-token").Value;
        var aws = TestSecrets.For("aws-access-token").Value;
        var pat = TestSecrets.For("github-pat").Value;

        var detections = Detect($"{stripe} {pat} {aws}\n");

        Assert.Equal(["aws-access-token", "github-pat", "stripe-access-token"], detections.Select(d => d.RuleId));
    }

    [Fact]
    public void AllRulesInOneFile()
    {
        var samples = TestSecrets.RuleIds.Select(id => TestSecrets.For(id)).ToList();
        var text = string.Join("\n\n", samples.Select(s => $"value = \"{s.Value}\"")) + "\n";

        var detections = Detect(text);

        Assert.Equal(samples.Select(s => s.RuleId), detections.Select(d => d.RuleId));
        Assert.Equal(samples.Select(s => s.Secret), detections.Select(d => d.Secret));
        Assert.Equal(detections.OrderBy(d => d.Line).Select(d => d.Line), detections.Select(d => d.Line));
    }

    [Fact]
    public void MatchesDoNotOverlapWithinARule()
    {
        // FindAll semantics: the next search starts where the previous match ended, so the second
        // token, swallowed by the greedy [a-zA-Z0-9-]* tail of the first, is never reported separately.
        var text = "xoxb-1234567890-9876543210FAKE-xoxb-5550001112-2223334445DUMMY";

        var detection = Assert.Single(Detect(text));

        Assert.Equal(0, detection.Start);
        Assert.Equal(text, detection.Secret);
    }
}
