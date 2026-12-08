# Retrieving .NET Performance Knowledge

How to find, load, and verify the .NET capabilities relevant to an observed bottleneck while keeping context small. Research directly from authoritative sources ([knowledge-sources.md](knowledge-sources.md)); there is no prebuilt capability list to rely on.

## Workflow

1. **Start from the workload, not the version.** From existing evidence (profile, allocation data, GC/thread-pool counters), write down the symptom: hot API or subsystem, the cost dimension (CPU, allocations, GC pauses, latency, startup), platform, and the current vs candidate runtime/TFM. Also note facts that decide applicability, such as how a `Regex` is constructed, how a file handle is opened, or whether code is sync or async.
2. **Map the symptom to areas.** Decide which runtime/library areas could affect it (see *Symptom → area* below), including adjacent areas that could plausibly help (for example GC or thread pool for an allocation-heavy async path).
3. **Find candidates in authoritative sources, section by section.** For each area, and for every runtime version between the current and candidate runtimes:
   - read the matching section(s) of the annual *Performance Improvements in .NET N* post (see *Reading a long article* below);
   - check Microsoft Learn *What's new in .NET N* (runtime, libraries, SDK) and *Breaking changes*, which have stable anchors;
   - for very recent or unreleased changes, search `dotnet/runtime` PRs (for example `gh search prs --repo dotnet/runtime --label tenet-performance <keyword>`).
4. **Verify against primary sources when the decision depends on it.** In order of cost:
   - the PR (`gh pr view <n> --repo dotnet/runtime`, `gh api repos/dotnet/runtime/pulls/<n>`, or the PR web page): small and authoritative for *what changed*; check the title matches the claim, read the diff or tests when conditions matter, and derive the shipping version from the milestone, the article, or the release branch;
   - Microsoft Learn (API *Applies to*, *What's new* sections with stable anchors);
   - the relevant article section only.
5. **Check fit.** Compare each candidate's conditions with the environment baseline (SKILL §1): TFM vs runtime, OS/architecture, engine or option in use, sync vs async path, whether a rebuild is needed (source generators and compiler features run at build time), opt-in switches, and whether the runtime already does it.
6. **Propose the smallest measurable experiment** (SKILL §3), tagging every claim with an evidence level and a precise locator (SKILL §5).

## Symptom → area (where to look; not a list of capabilities)

| Observed symptom | Areas / article sections to read |
|---|---|
| `Regex`, string search, `IndexOf*`, parsing, encoding | regex; strings and spans; `SearchValues`; text/encoding |
| Async allocations, `Task`/state-machine boxes, continuation overhead | async (compiler/runtime async), threading, JIT |
| Thread-pool starvation, lock contention, `Monitor` | threading |
| GC pauses, gen0 rate, handle tables, write barriers | GC; JIT (barriers, escape analysis, stack allocation) |
| Tight loops, bounds checks, vectorization, inlining | JIT; vectorization/SIMD |
| File, stream, pipe, compression I/O | I/O; compression |
| Sockets, TLS (`SslStream`), `HttpClient`, `Uri` | networking; cryptography |
| Collections, LINQ, sorting | collections and LINQ |
| Startup, R2R, Native AOT, trimming | startup and deployment |
| JSON, numerics, globalization, diagnostics | the matching library section |

Section names vary by year, so confirm against the post's outline.

## Reading a long article without loading all of it

Toub's annual posts are several hundred thousand characters; one `web_fetch` page returns at most 20K characters, and the pages have no usable section anchors. Section headings are broad areas (for example, `ConditionalWeakTable` GC changes live under *JIT › Write Barriers and Garbage Collection*), not API names.

- **With a shell:** download the HTML once to a temporary file. Split it on `<h2>`/`<h3>` boundaries and print only the outline (headings plus section sizes). Then print only the section that contains the target heading or `dotnet/runtime/pull/<n>` link, with markup stripped and code blocks elided unless needed. Delete the temporary file when finished, and never save article text in the repository.
- **Without a shell:** page with `web_fetch` using `start_index`. Skim forward, and stop as soon as the target section ends.
- Quote at most a short phrase; paraphrase everything else and cite the heading path plus PR number as the locator.
- When citing an author's benchmark, record the input shape, runtimes compared, and platform, and tag it [AUTHOR-BENCH] (SKILL §5).