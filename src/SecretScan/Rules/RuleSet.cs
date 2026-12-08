namespace SecretScan.Rules;

/// <summary>
/// The 14 rules adapted from the Gitleaks default config
/// (gitleaks commit 5f6ec56cfa6f8c67648d863582c7ae2f206d5c1c, MIT License, Copyright (c) 2019 Zachary Rice).
/// See docs/RULES.md for the per-rule translation notes.
/// </summary>
public static class RuleSet
{
    // RE2 \b is an ASCII word boundary. Every \b in these rules sits next to a character that is
    // always an ASCII word character, so the boundary reduces to "the character on the other side
    // is not an ASCII word character" (start/end of text counts as non-word, as in RE2).
    private const string LeadingBoundary = "(?<![A-Za-z0-9_])";
    private const string TrailingBoundary = "(?![A-Za-z0-9_])";

    // Gitleaks' shared suffix (?:[\x60'"\s;]|\\[nr]|$) with RE2 \s = [\t\n\f\r ] and RE2 $ = \z.
    private const string Re2SecretSuffix = """(?:[\x60'"\t\n\f\r ;]|\\[nr]|\z)""";

    public static IReadOnlyList<Rule> All { get; } =
    [
        new Rule(
            id: "aws-access-token",
            description: "Identified a pattern that may indicate AWS credentials, risking unauthorized cloud resource access and data breaches on AWS platforms.",
            originalRegex: """\b((?:A3T[A-Z0-9]|AKIA|ASIA|ABIA|ACCA)[A-Z2-7]{16})\b""",
            translatedRegex: LeadingBoundary + """((?:A3T[A-Z0-9]|AKIA|ASIA|ABIA|ACCA)[A-Z2-7]{16})""" + TrailingBoundary,
            keywords: ["a3t", "akia", "asia", "abia", "acca"],
            entropy: 3,
            originalAllowlistRegexes: [""".+EXAMPLE$"""],
            translatedAllowlistRegexes: [""".+EXAMPLE\z"""]),

        new Rule(
            id: "gcp-api-key",
            description: "Uncovered a GCP API key, which could lead to unauthorized access to Google Cloud services and data breaches.",
            originalRegex: """\b(AIza[\w-]{35})(?:[\x60'"\s;]|\\[nr]|$)""",
            translatedRegex: LeadingBoundary + """(AIza[A-Za-z0-9_-]{35})""" + Re2SecretSuffix,
            keywords: ["aiza"],
            entropy: 4,
            originalAllowlistRegexes:
            [
                "AIzaSyabcdefghijklmnopqrstuvwxyz1234567",
                "AIzaSyAnLA7NfeLquW1tJFpx_eQCxoX-oo6YyIs",
                "AIzaSyCkEhVjf3pduRDt6d1yKOMitrUEke8agEM",
                "AIzaSyDMAScliyLx7F0NPDEJi1QmyCgHIAODrlU",
                "AIzaSyD3asb-2pEZVqMkmL6M9N6nHZRR_znhrh0",
                "AIzayDNSXIbFmlXbIE6mCzDLQAqITYefhixbX4A",
                "AIzaSyAdOS2zB6NCsk1pCdZ4-P6GBdi_UUPwX7c",
                "AIzaSyASWm6HmTMdYWpgMnjRBjxcQ9CKctWmLd4",
                "AIzaSyANUvH9H9BsUccjsu2pCmEkOPjjaXeDQgY",
                "AIzaSyA5_iVawFQ8ABuTZNUdcwERLJv_a_p4wtM",
                "AIzaSyA4UrcGxgwQFTfaI3no3t7Lt1sjmdnP5sQ",
                "AIzaSyDSb51JiIcB6OJpwwMicseKRhhrOq1cS7g",
                "AIzaSyBF2RrAIm4a0mO64EShQfqfd2AFnzAvvuU",
                "AIzaSyBcE-OOIbhjyR83gm4r2MFCu4MJmprNXsw",
                "AIzaSyB8qGxt4ec15vitgn44duC5ucxaOi4FmqE",
                "AIzaSyA8vmApnrHNFE0bApF4hoZ11srVL_n0nvY",
            ]),

        new Rule(
            id: "github-fine-grained-pat",
            description: "Found a GitHub Fine-Grained Personal Access Token, risking unauthorized repository access and code manipulation.",
            originalRegex: """github_pat_\w{82}""",
            translatedRegex: """github_pat_[A-Za-z0-9_]{82}""",
            keywords: ["github_pat_"],
            entropy: 3),

        new Rule(
            id: "github-oauth",
            description: "Discovered a GitHub OAuth Access Token, posing a risk of compromised GitHub account integrations and data leaks.",
            originalRegex: """gho_[0-9a-zA-Z]{36}""",
            translatedRegex: """gho_[0-9a-zA-Z]{36}""",
            keywords: ["gho_"],
            entropy: 3),

        // Gitleaks also has a path allowlist for this rule ((?:^|/)@octokit/auth-token/README\.md$); not reproduced.
        new Rule(
            id: "github-pat",
            description: "Uncovered a GitHub Personal Access Token, potentially leading to unauthorized repository access and sensitive content exposure.",
            originalRegex: """ghp_[0-9a-zA-Z]{36}""",
            translatedRegex: """ghp_[0-9a-zA-Z]{36}""",
            keywords: ["ghp_"],
            entropy: 3),

        new Rule(
            id: "gitlab-pat",
            description: "Identified a GitLab Personal Access Token, risking unauthorized access to GitLab repositories and codebase exposure.",
            originalRegex: """glpat-[\w-]{20}""",
            translatedRegex: """glpat-[A-Za-z0-9_-]{20}""",
            keywords: ["glpat-"],
            entropy: 3),

        new Rule(
            id: "jwt",
            description: "Uncovered a JSON Web Token, which may lead to unauthorized access to web applications and sensitive user data.",
            originalRegex: """\b(ey[a-zA-Z0-9]{17,}\.ey[a-zA-Z0-9\/\\_-]{17,}\.(?:[a-zA-Z0-9\/\\_-]{10,}={0,2})?)(?:[\x60'"\s;]|\\[nr]|$)""",
            translatedRegex: LeadingBoundary + """(ey[a-zA-Z0-9]{17,}\.ey[a-zA-Z0-9\/\\_-]{17,}\.(?:[a-zA-Z0-9\/\\_-]{10,}={0,2})?)""" + Re2SecretSuffix,
            keywords: ["ey"],
            entropy: 3),

        // The ASCII boundary is placed before (?i) so that .NET case-insensitivity cannot widen it.
        new Rule(
            id: "npm-access-token",
            description: "Uncovered an npm access token, potentially compromising package management and code repository access.",
            originalRegex: """(?i)\b(npm_[a-z0-9]{36})(?:[\x60'"\s;]|\\[nr]|$)""",
            translatedRegex: LeadingBoundary + """(?i)(npm_[a-z0-9]{36})""" + Re2SecretSuffix,
            keywords: ["npm_"],
            entropy: 2),

        // [\s\S-] is "any character" in both engines, so the pattern needs no translation.
        new Rule(
            id: "private-key",
            description: "Identified a Private Key, which may compromise cryptographic security and sensitive data encryption.",
            originalRegex: """(?i)-----BEGIN[ A-Z0-9_-]{0,100}PRIVATE KEY(?: BLOCK)?-----[\s\S-]{64,}?KEY(?: BLOCK)?-----""",
            translatedRegex: """(?i)-----BEGIN[ A-Z0-9_-]{0,100}PRIVATE KEY(?: BLOCK)?-----[\s\S-]{64,}?KEY(?: BLOCK)?-----""",
            keywords: ["-----begin"],
            entropy: 0),

        // (?i) is scoped to capture group 1 in both RE2 and .NET.
        new Rule(
            id: "sendgrid-api-token",
            description: "Detected a SendGrid API token, posing a risk of unauthorized email service operations and data exposure.",
            originalRegex: """\b(SG\.(?i)[a-z0-9=_\-\.]{66})(?:[\x60'"\s;]|\\[nr]|$)""",
            translatedRegex: LeadingBoundary + """(SG\.(?i)[a-z0-9=_\-\.]{66})""" + Re2SecretSuffix,
            keywords: ["sg."],
            entropy: 2),

        new Rule(
            id: "shopify-access-token",
            description: "Uncovered a Shopify access token, which could lead to unauthorized e-commerce platform access and data breaches.",
            originalRegex: """shpat_[a-fA-F0-9]{32}""",
            translatedRegex: """shpat_[a-fA-F0-9]{32}""",
            keywords: ["shpat_"],
            entropy: 2),

        new Rule(
            id: "slack-bot-token",
            description: "Identified a Slack Bot token, which may compromise bot integrations and communication channel security.",
            originalRegex: """xoxb-[0-9]{10,13}-[0-9]{10,13}[a-zA-Z0-9-]*""",
            translatedRegex: """xoxb-[0-9]{10,13}-[0-9]{10,13}[a-zA-Z0-9-]*""",
            keywords: ["xoxb"],
            entropy: 3),

        // '.' matches any character except '\n' in both engines; the keyword gate requires the literal host.
        new Rule(
            id: "slack-webhook-url",
            description: "Discovered a Slack Webhook, which could lead to unauthorized message posting and data leakage in Slack channels.",
            originalRegex: """(?:https?://)?hooks.slack.com/(?:services|workflows|triggers)/[A-Za-z0-9+/]{43,56}""",
            translatedRegex: """(?:https?://)?hooks.slack.com/(?:services|workflows|triggers)/[A-Za-z0-9+/]{43,56}""",
            keywords: ["hooks.slack.com"],
            entropy: 0),

        new Rule(
            id: "stripe-access-token",
            description: "Found a Stripe Access Token, posing a risk to payment processing services and sensitive financial data.",
            originalRegex: """\b((?:sk|rk)_(?:test|live|prod)_[a-zA-Z0-9]{10,99})(?:[\x60'"\s;]|\\[nr]|$)""",
            translatedRegex: LeadingBoundary + """((?:sk|rk)_(?:test|live|prod)_[a-zA-Z0-9]{10,99})""" + Re2SecretSuffix,
            keywords: ["sk_test", "sk_live", "sk_prod", "rk_test", "rk_live", "rk_prod"],
            entropy: 2),
    ];

    public static Rule? Find(string id) => All.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal));
}
