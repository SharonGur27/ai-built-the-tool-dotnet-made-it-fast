using System.Buffers;
using System.Text.RegularExpressions;

namespace SecretScan.Rules;

/// <summary>
/// A detection rule adapted from the Gitleaks default configuration.
/// </summary>
public sealed class Rule
{
    public const RegexOptions RuleRegexOptions = RegexOptions.CultureInvariant | RegexOptions.Compiled;

    public Rule(
        string id,
        string description,
        string originalRegex,
        string translatedRegex,
        IReadOnlyList<string> keywords,
        double entropy,
        IReadOnlyList<string>? originalAllowlistRegexes = null,
        IReadOnlyList<string>? translatedAllowlistRegexes = null)
    {
        Id = id;
        Description = description;
        OriginalRegex = originalRegex;
        TranslatedRegex = translatedRegex;
        Keywords = keywords;
        Entropy = entropy;
        OriginalAllowlistRegexes = originalAllowlistRegexes ?? [];
        TranslatedAllowlistRegexes = translatedAllowlistRegexes ?? OriginalAllowlistRegexes;

        if (OriginalAllowlistRegexes.Count != TranslatedAllowlistRegexes.Count)
        {
            throw new ArgumentException("Allowlist translations must correspond one-to-one with the originals.");
        }

        KeywordSearch = keywords.Count > 0 ? SearchValues.Create(keywords.ToArray(), StringComparison.OrdinalIgnoreCase) : null;
        Regex = new Regex(translatedRegex, RuleRegexOptions);
        Allowlist = TranslatedAllowlistRegexes.Select(p => new Regex(p, RuleRegexOptions)).ToArray();
    }

    public string Id { get; }

    public string Description { get; }

    /// <summary>The Gitleaks (Go RE2) regex, verbatim. Used for documentation and tests only.</summary>
    public string OriginalRegex { get; }

    /// <summary>The .NET regex that reproduces the RE2 semantics of <see cref="OriginalRegex"/>.</summary>
    public string TranslatedRegex { get; }

    /// <summary>Lower-case keywords; the rule only runs when the lower-cased text contains one of them.</summary>
    public IReadOnlyList<string> Keywords { get; }

    /// <summary>
    /// Case-insensitive multi-string search for <see cref="Keywords"/> over the original text, or
    /// <see langword="null"/> when the rule has no keywords. Equivalent to "the lower-cased text
    /// contains a keyword" for every text in which the rule regex can match (see Detector).
    /// </summary>
    public SearchValues<string>? KeywordSearch { get; }

    /// <summary>Shannon entropy threshold; 0 means no entropy check.</summary>
    public double Entropy { get; }

    public IReadOnlyList<string> OriginalAllowlistRegexes { get; }

    public IReadOnlyList<string> TranslatedAllowlistRegexes { get; }

    public Regex Regex { get; }

    public IReadOnlyList<Regex> Allowlist { get; }

    public override string ToString() => Id;
}
