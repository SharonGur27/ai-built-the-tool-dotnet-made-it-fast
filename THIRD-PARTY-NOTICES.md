# Third-party notices

## Gitleaks

SecretScan adapts material from [Gitleaks](https://github.com/gitleaks/gitleaks)
(commit `5f6ec56cfa6f8c67648d863582c7ae2f206d5c1c`):

- **Rule definitions** – the ids, descriptions, regular expressions, keywords, entropy thresholds and rule allowlists
  of 14 rules from `config/gitleaks.toml` (aws-access-token, gcp-api-key, github-fine-grained-pat, github-oauth,
  github-pat, gitlab-pat, jwt, npm-access-token, private-key, sendgrid-api-token, shopify-access-token,
  slack-bot-token, slack-webhook-url, stripe-access-token). They are reproduced verbatim in
  `docs/gitleaks-rules-excerpt.toml` and `docs/gitleaks-equivalent.toml`, and in `src/SecretScan/Rules/RuleSet.cs`
  (verbatim originals plus .NET translations of the regular expressions).
- **Detection semantics** – the matching algorithm in `src/SecretScan/Scanning/Detector.cs` and the Shannon entropy
  function in `src/SecretScan/Scanning/ShannonEntropy.cs` re-implement in C# the behaviour of Gitleaks'
  `detect/detect.go` and `detect/utils.go` (keyword pre-filter, match trimming, `gitleaks:allow`, secret-group
  selection, entropy and rule allowlist checks).

```
MIT License

Copyright (c) 2019 Zachary Rice

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
