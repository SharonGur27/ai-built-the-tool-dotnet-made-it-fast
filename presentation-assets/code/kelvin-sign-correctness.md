# Correctness – the Kelvin sign regression in the E2 keyword gate

Talk: "AI Built the Tool. .NET Made It Fast." Message: the obvious optimization was **not** semantically equivalent, and a test proved it.
The code is verbatim. `// …` marks omitted lines.

| Piece | Source | Lines |
|---|---|---|
| Flawed first E2 version (v1) | **Never committed.** Copilot CLI rewind snapshot of `src/SecretScan/Scanning/Detector.cs`, taken just before the fix: `~\.copilot\session-state\47dfdf3d-…\rewind-file-snapshots\backups\24f75de2fc74dcf5502f2904b224becdc7149d4ab0954ecef8d1feeacaa4b8e1` | 28–36 |
| Rule involved | `a3a48cf:src/SecretScan/Rules/RuleSet.cs` (regex is verbatim from Gitleaks) | 143–149 |
| Test that caught it | `a3a48cf:tests/SecretScan.Tests/KeywordGateCounterexampleTests.cs` | 16–20, 22–34 |
| Fix | `a3a48cf:src/SecretScan/Scanning/Detector.cs` | 17–18, 44–59 (helper 105–116) |

`git diff a3a48cf HEAD -- src tests` is empty, so HEAD has the same lines.

## 1. The "obvious" optimization (v1, uncommitted)

```csharp
            // Keyword gate. Gitleaks checks the lower-cased fragment for a keyword; this searches the
            // original text case-insensitively instead (one multi-string pass, no lower-cased copy).
            // The two gates can only disagree on non-ASCII case variants (e.g. U+212A KELVIN SIGN),
            // and every match of every rule regex contains an ASCII case variant of a keyword, which
            // both gates accept; so the set of findings is identical (see KeywordGateTests).
            if (rule.KeywordSearch is { } keywords && !text.AsSpan().ContainsAny(keywords))
            {
                continue;
            }
```

The comment states an equivalence argument. Its second premise, "every match contains a keyword", is false for one rule.

## 2. Why it's not equivalent

The `RuleSet.cs` rule, with the regex copied from Gitleaks:

```csharp
            id: "slack-webhook-url",
            // …
            translatedRegex: """(?:https?://)?hooks.slack.com/(?:services|workflows|triggers)/[A-Za-z0-9+/]{43,56}""",
            keywords: ["hooks.slack.com"],
```

- The `.` characters are unescaped, so the regex also matches `hooks-slack-com/services/…`, which does **not** contain the keyword.
  For such a match, whether the rule runs at all depends on *other* text in the file.
- The baseline gate (Gitleaks semantics): `text.ToLowerInvariant()`, then an ordinal `Contains`. `ToLowerInvariant` maps U+212A KELVIN SIGN `K` → ASCII `k`.
- The v1 gate: `SearchValues<string>` with `OrdinalIgnoreCase`, which does **not** treat U+212A as equal to `k`.
- So a file with `hoo\u212As.slack.com` elsewhere passes the baseline gate and reports the webhook, while v1 skips the rule and loses the finding.

## 3. The test that caught it (`KeywordGateCounterexampleTests.cs` 16–20, 22–34)

```csharp
    private static bool LowerCaseGate(Rule rule, string text)
    {
        var lowered = text.ToLowerInvariant();
        return rule.Keywords.Count == 0 || rule.Keywords.Any(k => lowered.Contains(k, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("hoo\u212As.slack.com")] // KELVIN SIGN: lower-case gate passes, OrdinalIgnoreCase does not
    // … (line 24: a second InlineData case)
    public void SlackWebhookFindingsFollowTheLowerCaseGate(string decoy)
    {
        var rule = RuleSet.Find("slack-webhook-url")!;
        // The match itself uses '-' where the keyword has '.', so it does not contain the keyword.
        var text = decoy + "\nurl = hooks-slack-com/services/" + Path43 + "\n";
        Assert.Matches(rule.Regex, text);

        var expected = LowerCaseGate(rule, text) ? 1 : 0;
        Assert.Equal(expected, TestUtil.Detect(text, "slack-webhook-url").Count);
    }
```

`Path43` (line 14) is an obviously fake placeholder made of zeros. Recorded result against v1, from Copilot session `47dfdf3d` events.jsonl event #216,
2026-12-09 06:20:13Z (the console renders U+212A as `K`):

```text
Failed SecretScan.Tests.KeywordGateCounterexampleTests.SlackWebhookFindingsFollowTheLowerCaseGate(decoy: 
"hooKs.slack.com") [2 ms]
   Assert.Equal() Failure: Values differ
Expected: 1
Actual:   0
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, ...
```

Only the Kelvin case failed. The other InlineData case passed, so make no claim about it on stage.

A Kelvin test already existed in v1's `KeywordGateTests` (rewind snapshot `95b78cb0…`, lines 120–130), and it **passed**. It used the
aws-access-token rule, whose regex requires a literal ASCII prefix, so every match contained the keyword. **The right character in the wrong rule proved nothing.**
Do not put that test on a slide: it contains a fake key-shaped literal.

## 4. The fix (`a3a48cf`, Detector.cs 17–18 and 44–59)

```csharp
    /// <summary>Non-ASCII UTF-16 code units whose invariant lower- or upper-case mapping is ASCII.</summary>
    public static readonly SearchValues<char> NonAsciiCaseFoldingToAscii = SearchValues.Create(BuildNonAsciiCaseFoldingToAscii());
    // …
        // Keyword gate. Gitleaks checks the lower-cased fragment for a keyword. For ASCII keywords that
        // is exactly "the original text contains the keyword under OrdinalIgnoreCase" unless the text
        // contains a non-ASCII character whose invariant lower/upper case is ASCII (e.g. U+212A KELVIN
        // SIGN -> 'k'). Such texts are rare, so they use the original lower-cased gate; all other texts
        // use one case-insensitive multi-string search per rule with no lower-cased copy.
        // (A per-regex argument is not enough: slack-webhook-url's '.' lets a match omit the keyword.)
        var useLoweredGate = text.AsSpan().ContainsAny(NonAsciiCaseFoldingToAscii);
        string? lowered = null;

        foreach (var rule in rules)
        {
            if (rule.KeywordSearch is { } keywords)
            {
                var pass = useLoweredGate
                    ? LoweredContainsKeyword(rule, lowered ??= text.ToLowerInvariant())
                    : text.AsSpan().ContainsAny(keywords);
```

- **Fast path:** one `SearchValues<char>` scan decides whether the file contains any "dangerous" character. If it doesn't, the SearchValues gate is used.
- **Exact fallback:** otherwise the code falls back to the original lower-case semantics, so findings match the baseline gate.
- **Guarding the fix:** an exhaustive test was added, `FastGateEqualsLowerCaseGateOutsideFoldingSet` (same file, from line 49). It checks every keyword, every position and
  every non-ASCII UTF-16 code unit outside the folding set.
- **Result:** the full suite passed 191/191 (`results\05b-e2-keywords\tests.txt`), and benchmark stdout hashes are unchanged.
- The equivalence check is against the **baseline/Gitleaks lower-case gate semantics**. It is not a claim about byte-identical output to the Gitleaks binary.

## Attribution (verified in the session log, not assumed)

- **v1 author:** written in the overnight Copilot CLI session `9540c883` (Detector.cs edit around 2026-12-08 22:40Z). Which agent role wrote it is **not determined**.
- **Discovery:** `events.jsonl` of session `47dfdf3d` (events #157–#260) shows the main agent launched the custom **performance-engineer** subagent (task
  "perf-engineer-resume", 06:18:53Z). All discovery events share that subagent's agentId `3b7c72e4-…`:
  - 06:19:44Z: reasons that `OrdinalIgnoreCase` and `ToLowerInvariant` gates are not equivalent.
  - 06:20:03Z: writes the counterexample test.
  - 06:20:13Z: the test fails on v1.
  - 06:20:44Z: applies the fix.
  - 06:21Z: adds the exhaustive test and runs the full suite.
- The commit message of `a3a48cf` says "fixes slack-webhook-url counterexample found in review". Fair wording: **found by the Performance Engineer
  agent during E2 validation, by questioning the equivalence argument and confirming it with a failing test.**

## Speaker notes

1. "Replace `ToLowerInvariant().Contains` with a case-insensitive `SearchValues` search" looks like a pure refactor. It even shipped with a
   comment arguing that it was equivalent, and a Kelvin-sign test that passed.
2. Unicode casing isn't symmetric. `ToLowerInvariant` folds U+212A KELVIN SIGN to ASCII `k`, while `OrdinalIgnoreCase` does not treat them as equal.
   Usually that doesn't matter, because a regex match contains the keyword anyway.
3. One rule, copied verbatim from Gitleaks, has unescaped dots, so a match can omit the keyword. The gate is then decided by unrelated text in
   the file. That's the gap: a test written against that exact rule failed, with Expected 1, Actual 0.
4. The fix keeps the speed and restores exact semantics. A cheap `SearchValues<char>` pre-scan detects the rare characters that fold to ASCII
   and uses the original gate only for those files. An exhaustive test now guards the boundary.
5. Takeaway: AI makes plausible equivalence claims. Make it prove them with adversarial tests that target the weakest premise; one well-aimed
   test beat a "Kelvin test" aimed at the wrong rule.
