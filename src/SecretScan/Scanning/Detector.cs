using SecretScan.Rules;

namespace SecretScan.Scanning;

/// <summary>A finding inside one text fragment. <see cref="Secret"/> must never be printed.</summary>
public sealed record Detection(string RuleId, int Line, int Start, string Secret);

/// <summary>
/// Applies rules to a text fragment following the gitleaks <c>detect.go</c> algorithm
/// (keyword gating, FindAll, trim, gitleaks:allow, secret group, entropy, rule allowlist).
/// </summary>
public static class Detector
{
    public const string AllowMarker = "gitleaks:allow";

    public static List<Detection> Detect(string text, IReadOnlyList<Rule> rules)
    {
        var detections = new List<Detection>();
        if (text.Length == 0)
        {
            return detections;
        }

        var lowered = text.ToLowerInvariant();
        int[]? newlines = null;

        foreach (var rule in rules)
        {
            if (rule.Keywords.Count > 0 && !rule.Keywords.Any(k => lowered.Contains(k, StringComparison.Ordinal)))
            {
                continue;
            }

            for (var match = rule.Regex.Match(text); match.Success; match = match.NextMatch())
            {
                var start = match.Index;
                // Like gitleaks: strings.Trim(match, "\n"), the end offset becomes start + len(secret).
                var secret = match.Value.Trim('\n');
                var end = start + secret.Length;

                if (LineContainsAllowMarker(text, start, end))
                {
                    continue;
                }

                secret = ExtractSecretGroup(rule, secret);

                if (rule.Entropy != 0 && ShannonEntropy.Compute(secret) <= rule.Entropy)
                {
                    continue;
                }

                if (rule.Allowlist.Any(a => a.IsMatch(secret)))
                {
                    continue;
                }

                newlines ??= IndexNewlines(text);
                detections.Add(new Detection(rule.Id, LineOf(newlines, start), start, secret));
            }
        }

        detections.Sort(static (a, b) =>
        {
            var c = a.Line.CompareTo(b.Line);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.RuleId, b.RuleId);
            return c != 0 ? c : a.Start.CompareTo(b.Start);
        });
        return detections;
    }

    /// <summary>
    /// Gitleaks re-runs the rule regex on the trimmed match (FindStringSubmatch) and uses the
    /// first non-empty capture group as the secret when the regex has capture groups.
    /// </summary>
    private static string ExtractSecretGroup(Rule rule, string secret)
    {
        var groups = rule.Regex.Match(secret).Groups;
        for (var i = 1; i < groups.Count; i++)
        {
            if (groups[i].Success && groups[i].Length > 0)
            {
                return groups[i].Value;
            }
        }

        return secret;
    }

    /// <summary>Checks the full line(s) spanned by [start, end) for the gitleaks:allow marker.</summary>
    private static bool LineContainsAllowMarker(string text, int start, int end)
    {
        var lineStart = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        var lineEnd = end >= text.Length ? -1 : text.IndexOf('\n', end);
        if (lineEnd < 0)
        {
            lineEnd = text.Length;
        }

        return text.AsSpan(lineStart, lineEnd - lineStart).Contains(AllowMarker, StringComparison.Ordinal);
    }

    private static int[] IndexNewlines(string text)
    {
        var list = new List<int>();
        for (var i = text.IndexOf('\n'); i >= 0; i = text.IndexOf('\n', i + 1))
        {
            list.Add(i);
        }

        return [.. list];
    }

    private static int LineOf(int[] newlines, int offset)
    {
        // Number of '\n' strictly before offset, plus one.
        var index = Array.BinarySearch(newlines, offset);
        return (index >= 0 ? index : ~index) + 1;
    }
}
