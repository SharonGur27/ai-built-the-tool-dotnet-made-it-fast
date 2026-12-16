# SecretScan rules

SecretScan implements exactly 14 rules adapted from the Gitleaks default configuration
(`config/gitleaks.toml` at gitleaks commit `5f6ec56cfa6f8c67648d863582c7ae2f206d5c1c`, MIT License,
Copyright (c) 2019 Zachary Rice; see [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md)).
The verbatim TOML excerpt is in [gitleaks-rules-excerpt.toml](gitleaks-rules-excerpt.toml); the rule table lives in
[`src/SecretScan/Rules/RuleSet.cs`](../src/SecretScan/Rules/RuleSet.cs) and stores, for each rule, the original
RE2 regex verbatim (checked against the excerpt by a unit test) and the translated .NET regex that is actually executed.
All rule regexes are compiled with `RegexOptions.CultureInvariant | RegexOptions.Compiled`.

## Rule table

| Id | Original Gitleaks regex (RE2) | Translated .NET regex | Keywords | Entropy | Rule allowlist (regexTarget = secret) |
|---|---|---|---|---|---|
| `aws-access-token` | `\b((?:A3T[A-Z0-9]\|AKIA\|ASIA\|ABIA\|ACCA)[A-Z2-7]{16})\b` | `(?<![A-Za-z0-9_])((?:A3T[A-Z0-9]\|AKIA\|ASIA\|ABIA\|ACCA)[A-Z2-7]{16})(?![A-Za-z0-9_])` | `a3t`, `akia`, `asia`, `abia`, `acca` | 3 | `.+EXAMPLE$` → `.+EXAMPLE\z` |
| `gcp-api-key` | `\b(AIza[\w-]{35})(?:[\x60'"\s;]\|\\[nr]\|$)` | `(?<![A-Za-z0-9_])(AIza[A-Za-z0-9_-]{35})(?:[\x60'"\t\n\f\r ;]\|\\[nr]\|\z)` | `aiza` | 4 | 16 literal keys (verbatim, see excerpt) |
| `github-fine-grained-pat` | `github_pat_\w{82}` | `github_pat_[A-Za-z0-9_]{82}` | `github_pat_` | 3 | - |
| `github-oauth` | `gho_[0-9a-zA-Z]{36}` | *(identical)* | `gho_` | 3 | - |
| `github-pat` | `ghp_[0-9a-zA-Z]{36}` | *(identical)* | `ghp_` | 3 | path allowlist `(?:^\|/)@octokit/auth-token/README\.md$` (not reproduced) |
| `gitlab-pat` | `glpat-[\w-]{20}` | `glpat-[A-Za-z0-9_-]{20}` | `glpat-` | 3 | - |
| `jwt` | `\b(ey[a-zA-Z0-9]{17,}\.ey[a-zA-Z0-9\/\\_-]{17,}\.(?:[a-zA-Z0-9\/\\_-]{10,}={0,2})?)(?:[\x60'"\s;]\|\\[nr]\|$)` | `(?<![A-Za-z0-9_])(ey[a-zA-Z0-9]{17,}\.ey[a-zA-Z0-9\/\\_-]{17,}\.(?:[a-zA-Z0-9\/\\_-]{10,}={0,2})?)(?:[\x60'"\t\n\f\r ;]\|\\[nr]\|\z)` | `ey` | 3 | - |
| `npm-access-token` | `(?i)\b(npm_[a-z0-9]{36})(?:[\x60'"\s;]\|\\[nr]\|$)` | `(?<![A-Za-z0-9_])(?i)(npm_[a-z0-9]{36})(?:[\x60'"\t\n\f\r ;]\|\\[nr]\|\z)` | `npm_` | 2 | - |
| `private-key` | `(?i)-----BEGIN[ A-Z0-9_-]{0,100}PRIVATE KEY(?: BLOCK)?-----[\s\S-]{64,}?KEY(?: BLOCK)?-----` | *(identical)* | `-----begin` | - | - |
| `sendgrid-api-token` | `\b(SG\.(?i)[a-z0-9=_\-\.]{66})(?:[\x60'"\s;]\|\\[nr]\|$)` | `(?<![A-Za-z0-9_])(SG\.(?i)[a-z0-9=_\-\.]{66})(?:[\x60'"\t\n\f\r ;]\|\\[nr]\|\z)` | `sg.` | 2 | - |
| `shopify-access-token` | `shpat_[a-fA-F0-9]{32}` | *(identical)* | `shpat_` | 2 | - |
| `slack-bot-token` | `xoxb-[0-9]{10,13}-[0-9]{10,13}[a-zA-Z0-9-]*` | *(identical)* | `xoxb` | 3 | - |
| `slack-webhook-url` | `(?:https?://)?hooks.slack.com/(?:services\|workflows\|triggers)/[A-Za-z0-9+/]{43,56}` | *(identical)* | `hooks.slack.com` | - | - |
| `stripe-access-token` | `\b((?:sk\|rk)_(?:test\|live\|prod)_[a-zA-Z0-9]{10,99})(?:[\x60'"\s;]\|\\[nr]\|$)` | `(?<![A-Za-z0-9_])((?:sk\|rk)_(?:test\|live\|prod)_[a-zA-Z0-9]{10,99})(?:[\x60'"\t\n\f\r ;]\|\\[nr]\|\z)` | `sk_test`, `sk_live`, `sk_prod`, `rk_test`, `rk_live`, `rk_prod` | 2 | - |

The 16 `gcp-api-key` allowlist entries are plain literals (no metacharacters), used verbatim and matched unanchored
against the secret, exactly like Gitleaks.

## Detection algorithm (reproduced from gitleaks `detect/detect.go`)

Each file is decoded as one fragment, then for every rule:

1. **Keyword gate** – a rule with keywords only runs if the lower-cased text contains one of them. Gitleaks
   lower-cases the fragment. For ASCII keywords that is equivalent to an `OrdinalIgnoreCase` search of the original
   text, unless the text contains a non-ASCII character whose invariant lower- or upper-case is ASCII (e.g. U+212A
   Kelvin sign). SecretScan therefore uses one `SearchValues<string>` (`OrdinalIgnoreCase`) `ContainsAny` per rule.
   Only texts containing such a character fall back to `ToLowerInvariant` + ordinal `Contains` (`Detector.Detect`).
   This is semantic: `slack-webhook-url` uses an unescaped `.` in `hooks.slack.com`, but its keyword is the literal
   host.
2. **FindAll** – all non-overlapping, leftmost-first matches over the whole text. RE2's leftmost-first semantics
   are the same preference order as .NET's backtracking engine for these regexes (no backreferences).
3. **Trim** – `secret = strings.Trim(match, "\n")`; the end offset becomes `start + len(secret)`.
4. **Line** – 1-based line of the match start.
5. **`gitleaks:allow`** – if the full line(s) from the start of the line containing the match start to the end of
   the line containing the (trimmed) match end contain `gitleaks:allow`, the match is skipped.
6. **Secret group** – the rule regex is re-run on the trimmed secret (`FindStringSubmatch`); if it has capture
   groups, the first non-empty one (1..n) becomes the secret. Group numbering is identical in the translations.
7. **Entropy** – Shannon entropy counting runes but dividing by the UTF-8 byte length (as gitleaks does);
   if the threshold is non-zero and `entropy <= threshold`, skip.
8. **Rule allowlist** – skip if any allowlist regex matches the secret (Gitleaks' default `regexTarget`).
9. **Report** – the fingerprint `fp` is the first 8 hex chars of SHA-256 over the UTF-8 bytes of the final secret,
   and `len` is its UTF-8 byte length. The secret itself is never printed.

## Regex translation (RE2 → .NET)

| RE2 construct | RE2 meaning | .NET translation | Why |
|---|---|---|---|
| `\w` (also inside classes) | `[0-9A-Za-z_]` | `[A-Za-z0-9_]` | .NET `\w` is Unicode (letters, digits, marks, connector punctuation). |
| `\s` (also inside classes) | `[\t\n\f\r ]` | `[\t\n\f\r ]` | .NET `\s` also matches `\v`, U+0085, U+00A0 and other Unicode spaces. |
| `\b` | ASCII word boundary | `(?<![A-Za-z0-9_])` before a word char, `(?![A-Za-z0-9_])` after one | .NET `\b` uses Unicode `\w`. See below. |
| `$` (no `m` flag) | end of text | `\z` | .NET `$` also matches before a final `\n`. |
| `[\s\S-]` | any character | unchanged | "any char" in both engines. |
| `(?i)` mid-pattern | applies to the end of the enclosing group | unchanged | Same scoping in .NET (`sendgrid-api-token` scopes it to group 1). |
| `\x60`, `\/`, `\-`, `\.` in classes | literal | unchanged | Same meaning in .NET. |

**Why the simplified `\b` is exact.** Every `\b` in these rules is adjacent to a character the regex itself forces to be
an ASCII word character: the leading `\b` is always followed by a literal `A`, `e`, `n`/`N`, `S`, `s` or `r`, and the
trailing `\b` of `aws-access-token` is preceded by `[A-Z2-7]`. A boundary next to a known word character holds iff the
character on the other side is not a word character (or is the start/end of the text, which `(?<!...)`/`(?!...)` treat
as "no character", like RE2). So `\b` → `(?<![A-Za-z0-9_])` (leading) and `(?![A-Za-z0-9_])` (trailing).

**Case-insensitive scope.** In `npm-access-token` the boundary lookbehind is placed *before* `(?i)`:
`(?<![A-Za-z0-9_])(?i)(npm_...)`. Under `(?i)`, .NET widens `[A-Za-z]` to include the Kelvin sign U+212A, whereas
RE2's `\b` is never affected by case folding. Because the lookbehind contains no other letters, moving `(?i)` past it
changes nothing else.

**`$` → `\z` is unobservable in these rules but kept for fidelity.** Every `$` is the last alternative of
`(?:[\x60'"\s;]|\\[nr]|$)` and `\n` is in `\s`, which is tried first, so a trailing `\n` is consumed by `\s` in both
engines (and then trimmed in step 3). Only the `aws-access-token` allowlist `.+EXAMPLE$` could differ (on a secret
ending in `EXAMPLE\n`, which the AWS regex cannot produce). Tests demonstrate both facts.

## Differences from Gitleaks

### Per rule

All differences below involve non-ASCII input or are inherent to the engines; on ASCII input the translated regex and
the original regex compiled in .NET agree (tested), and the translations reproduce RE2 semantics.

- **aws-access-token, gcp-api-key, jwt, npm-access-token, sendgrid-api-token, stripe-access-token** – the original regex
  run by .NET would treat a non-ASCII letter/digit (e.g. `é`, `Ж`, `٣`) next to the token as a word character and
  suppress the match; the translation follows RE2, where such characters are non-word and therefore form a boundary.
- **gcp-api-key, github-fine-grained-pat, gitlab-pat** – `[\w-]` / `\w` accept only ASCII word chars, as in RE2.
- **gcp-api-key, jwt, npm-access-token, sendgrid-api-token, stripe-access-token** – the trailing delimiter class
  accepts only RE2 whitespace; `\v` and U+00A0 do **not** terminate a token (they would in .NET's `\s`).
- **private-key, npm-access-token, sendgrid-api-token (case folding)** – RE2 folds `k`/`K`/U+212A (Kelvin) and
  `s`/`S`/U+017F (long s). .NET (`CultureInvariant`) folds the Kelvin sign but **not** the long s, so e.g.
  `-----BEGIN ſ PRIVATE KEY-----...` or `npm_` followed by `ſ` matches in Gitleaks but not in SecretScan
  (documented by a test). No other non-ASCII folds apply to the letters used in these rules.
- **github-pat** – Gitleaks' rule-level path allowlist `(?:^|/)@octokit/auth-token/README\.md$` is not implemented,
  so such files are reported by SecretScan.
- **private-key** – `[\s\S-]{64,}?` counts UTF-16 code units in .NET but runes in Go, so a body containing characters
  outside the BMP (surrogate pairs) reaches the 64-character minimum sooner in .NET.

### Global

- **Decoding**: Gitleaks' base64/hex/percent decoding passes are not reproduced. The closest Gitleaks run needs
  `--max-decode-depth 0`.
- **Fragments**: Gitleaks splits large files into ~100 KB chunks (peeking ahead to a safe boundary); SecretScan scans
  each file as one fragment. Matches crossing Gitleaks chunk boundaries, keyword gating, and `$` end-of-fragment
  semantics may therefore differ on large files.
- **Binary detection**: SecretScan treats a file as binary if its first 8000 bytes contain NUL; Gitleaks uses
  MIME-type detection.
- **Text decoding**: SecretScan decodes UTF-8 with replacement characters and strips a UTF-8 BOM; Gitleaks matches the
  raw bytes (invalid bytes behave like U+FFFD, one per byte). Offsets can differ, line numbers do not; a BOM is a
  non-word character in both, so boundaries are unaffected.
- **Keyword lowercasing**: Gitleaks uses Go's `strings.ToLower` (Unicode simple mapping); SecretScan uses
  `ToLowerInvariant`. They differ for a few characters (e.g. U+0130 `İ` → `i` in Go but unchanged in .NET); this can only
  matter for `slack-webhook-url`, the one rule whose regex can match without its literal keyword, and its keyword
  contains no such letter.
- **`gitleaks:allow` on the last line**: when the match is on a final line without `\n`, Gitleaks ends the "line" at
  the first `\r` or `\n`; SecretScan ends it at `\n` (or end of text).
- **Entropy summation order**: Gitleaks sums over a Go map (random order); SecretScan sums in first-occurrence order.
  Results can differ in the last ulp, which only matters for values exactly at a threshold.
- **Not implemented**: archive scanning, the global allowlist (the equivalent config has none and no
  `[extend] useDefault`), path allowlists, stopwords, `--max-target-megabytes`, git history scanning, the generic-rule
  dedupe filter, `secretGroup` overrides (none of the 14 rules sets one), composite/required rules.
- **Archives by file name**: with the default `--max-archive-depth 0`, Gitleaks skips files it identifies as
  archives, and it identifies them by file name only. In `corpus/runtime/src/libraries` it skipped 117 plain-text
  files this way (e.g. `Directory.Build.targets`, `ZipFileExtensions.*.cs`, `System.IO.Compression.Brotli.*`; list in
  `results/09-gitleaks/real-gitleaks-archive-skipped-paths.txt`). SecretScan scans them.
- **Empty files**: Gitleaks skips them; SecretScan reads them (they cannot produce findings).
- **Symlinks and `.git`**: SecretScan does not follow symlinks or junctions below a root, and it skips directories
  named `.git`. Gitleaks' `dir` scan walks into `.git` directories (observed on `tests/fixtures/.git/config`).

## Equivalent Gitleaks configuration

[gitleaks-equivalent.toml](gitleaks-equivalent.toml) contains only these 14 rules (verbatim) with a `title` and no
`[extend]`. The closest equivalent invocation is:

```
gitleaks dir <path> --config docs/gitleaks-equivalent.toml --max-decode-depth 0 --redact --no-banner --report-format json --report-path <file>
```

This equivalence was verified against Gitleaks 8.30.1 (see
[results/09-gitleaks/notes.md](../results/09-gitleaks/notes.md)):
- `corpus/runtime/src/libraries`: 97/97 identical findings by (path, line, rule id).
- Synthetic corpus: 176/176 identical findings, which also match the CorpusGen oracle.
- `tests/fixtures`: 19 vs 20. The only extra Gitleaks finding is `assets/blob.dat`, which shows the "Binary
  detection" difference above.

This verification holds only for these corpora with decoding disabled. The differences listed above still apply in
general.