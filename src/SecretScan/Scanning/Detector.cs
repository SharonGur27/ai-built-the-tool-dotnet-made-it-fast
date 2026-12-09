using System.Buffers;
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

    /// <summary>Non-ASCII UTF-16 code units whose invariant lower- or upper-case mapping is ASCII.</summary>
    public static readonly SearchValues<char> NonAsciiCaseFoldingToAscii = SearchValues.Create(BuildNonAsciiCaseFoldingToAscii());

    public static char[] BuildNonAsciiCaseFoldingToAscii()
    {
        var chars = new List<char>();
        for (int c = 0x80; c <= char.MaxValue; c++)
        {
            if (char.ToLowerInvariant((char)c) < 0x80 || char.ToUpperInvariant((char)c) < 0x80)
            {
                chars.Add((char)c);
            }
        }

        return [.. chars];
    }

    public static List<Detection> Detect(string text, IReadOnlyList<Rule> rules) => Detect(text.AsSpan(), rules);

    /// <summary>Span overload so callers can scan pooled buffers; no reference to <paramref name="text"/> is retained.</summary>
    public static List<Detection> Detect(ReadOnlySpan<char> text, IReadOnlyList<Rule> rules)
    {
        var detections = new List<Detection>();
        if (text.Length == 0)
        {
            return detections;
        }

        int[]? newlines = null;

        // Keyword gate. Gitleaks checks the lower-cased fragment for a keyword. For ASCII keywords that
        // is exactly "the original text contains the keyword under OrdinalIgnoreCase" unless the text
        // contains a non-ASCII character whose invariant lower/upper case is ASCII (e.g. U+212A KELVIN
        // SIGN -> 'k'). Such texts are rare, so they use the original lower-cased gate; all other texts
        // use one case-insensitive multi-string search per rule with no lower-cased copy.
        // (A per-regex argument is not enough: slack-webhook-url's '.' lets a match omit the keyword.)
        var useLoweredGate = text.ContainsAny(NonAsciiCaseFoldingToAscii);
        string? lowered = null;

        foreach (var rule in rules)
        {
            if (rule.KeywordSearch is { } keywords)
            {
                var pass = useLoweredGate
                    ? LoweredContainsKeyword(rule, lowered ??= new string(text).ToLowerInvariant())
                    : text.ContainsAny(keywords);
                if (!pass)
                {
                    continue;
                }
            }

            foreach (var match in rule.Regex.EnumerateMatches(text))
            {
                var start = match.Index;
                // Like gitleaks: strings.Trim(match, "\n"), the end offset becomes start + len(secret).
                var secret = text.Slice(match.Index, match.Length).Trim('\n').ToString();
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

    private static bool LoweredContainsKeyword(Rule rule, string lowered)
    {
        foreach (var keyword in rule.Keywords)
        {
            if (lowered.Contains(keyword, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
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
    private static bool LineContainsAllowMarker(ReadOnlySpan<char> text, int start, int end)
    {
        var lineStart = start == 0 ? 0 : text[..start].LastIndexOf('\n') + 1;
        var lineEnd = -1;
        if (end < text.Length)
        {
            var rel = text[end..].IndexOf('\n');
            lineEnd = rel < 0 ? -1 : end + rel;
        }

        if (lineEnd < 0)
        {
            lineEnd = text.Length;
        }

        return text.Slice(lineStart, lineEnd - lineStart).Contains(AllowMarker, StringComparison.Ordinal);
    }

    private static int[] IndexNewlines(ReadOnlySpan<char> text)
    {
        var list = new List<int>();
        var offset = 0;
        for (var rel = text.IndexOf('\n'); rel >= 0; rel = text[offset..].IndexOf('\n'))
        {
            list.Add(offset + rel);
            offset += rel + 1;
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
