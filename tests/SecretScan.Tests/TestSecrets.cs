using SecretScan.Rules;
using SecretScan.Scanning;

namespace SecretScan.Tests;

/// <summary>A synthetic credential: <see cref="Value"/> is what gets embedded, <see cref="Secret"/> what gets reported.</summary>
public sealed record Sample(string RuleId, string Value, string Secret);

/// <summary>
/// Deterministically generates obviously synthetic dummy credentials (seeded, with FAKE/DUMMY markers
/// where the rule charset allows) that satisfy each rule including its entropy threshold.
/// </summary>
public static class TestSecrets
{
    private const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Lower = "abcdefghijklmnopqrstuvwxyz";
    private const string Digits = "0123456789";
    private const string Alnum = Upper + Lower + Digits;

    public static IEnumerable<string> RuleIds => RuleSet.All.Select(r => r.Id);

    public static Sample For(string ruleId, int seed = 1)
    {
        var rule = RuleSet.Find(ruleId) ?? throw new ArgumentException(ruleId);
        var random = new Random(seed * 7919 + ruleId.Length);
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var sample = Generate(ruleId, random);
            if (rule.Entropy == 0 || ShannonEntropy.Compute(sample.Secret) > rule.Entropy + 0.25)
            {
                return sample;
            }
        }

        throw new InvalidOperationException($"could not generate a high-entropy sample for {ruleId}");
    }

    public static string Random(Random random, string alphabet, int length) =>
        string.Create(length, (random, alphabet), static (span, state) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = state.alphabet[state.random.Next(state.alphabet.Length)];
            }
        });

    private static Sample Generate(string ruleId, Random r)
    {
        string v;
        switch (ruleId)
        {
            case "aws-access-token":
                v = "AKIA" + "FAKE" + Random(r, "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567", 12);
                return new(ruleId, v, v);
            case "gcp-api-key":
                v = "AIza" + "FAKE_DUMMY-" + Random(r, Alnum, 24);
                return new(ruleId, v, v);
            case "github-fine-grained-pat":
                v = "github_pat_" + "FAKE_DUMMY_" + Random(r, Alnum, 71);
                return new(ruleId, v, v);
            case "github-oauth":
                v = "gho_" + "FAKE" + Random(r, Alnum, 32);
                return new(ruleId, v, v);
            case "github-pat":
                v = "ghp_" + "FAKE" + Random(r, Alnum, 32);
                return new(ruleId, v, v);
            case "gitlab-pat":
                v = "glpat-" + "FAKE-" + Random(r, Alnum, 15);
                return new(ruleId, v, v);
            case "jwt":
                v = "eyJ" + "FAKE" + Random(r, Alnum, 20) + ".eyJ" + "DUMMY" + Random(r, Alnum, 24) + "." + Random(r, Alnum + "_-", 30);
                return new(ruleId, v, v);
            case "npm-access-token":
                v = "npm_" + "fake" + Random(r, Lower + Digits, 32);
                return new(ruleId, v, v);
            case "private-key":
                var body = string.Join("\n", Enumerable.Range(0, 4).Select(i => "FAKEDUMMY" + Random(r, Alnum + "+/", 55)));
                v = "-----BEGIN PRIVATE KEY-----\n" + body + "\n-----END PRIVATE KEY-----";
                return new(ruleId, v, v);
            case "sendgrid-api-token":
                v = "SG." + "FAKE_DUMMY." + Random(r, Alnum + "_-", 55);
                return new(ruleId, v, v);
            case "shopify-access-token":
                v = "shpat_" + "00000000" + Random(r, "0123456789abcdef", 24);
                return new(ruleId, v, v);
            case "slack-bot-token":
                v = "xoxb-" + Random(r, Digits, 11) + "-" + Random(r, Digits, 12) + "-FAKEDUMMY" + Random(r, Alnum, 16);
                return new(ruleId, v, v);
            case "slack-webhook-url":
                v = "https://hooks.slack.com/services/TFAKE0000/BDUMMY0000/" + Random(r, Alnum, 24);
                return new(ruleId, v, v);
            case "stripe-access-token":
                v = "sk_test_" + "FAKE" + Random(r, Alnum, 24);
                return new(ruleId, v, v);
            default:
                throw new ArgumentException(ruleId);
        }
    }
}
