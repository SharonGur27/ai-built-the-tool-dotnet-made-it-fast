# .NET Performance Knowledge Sources

Curated entry points for researching .NET performance capabilities. Do not copy articles; read the relevant section, then verify against current docs and dotnet/runtime source/PRs. Link status was checked when this file was written; re-verify if a link fails, and disclose when a source cannot be retrieved. For the step-by-step retrieval workflow (including how to read only one section of a very long article), see [retrieval.md](retrieval.md).

## How to research a capability

1. Identify the version range: the annual *Performance Improvements in .NET N* posts cover the runtime versions between the app's current runtime and the candidate one. These posts are very large (the .NET 11 post is roughly 380K characters of text in about 25 sections), so never read one end to end: get its section outline, then load only the relevant section (see [retrieval.md](retrieval.md)). Section headings are broad areas, not API names, so map the API or symptom to an area first.
2. Follow the `dotnet/runtime#NNNNN` PR references in those posts to the actual change (what it does, conditions, the version it shipped in via milestone/tag). PRs are small and precise but often have no milestone; then derive the version from the article or the release branch containing the merge commit. An article may cite a related PR rather than the implementing one, so check the PR title matches the claim.
3. Confirm API availability and semantics on Microsoft Learn (API reference *Applies to* table) and check *What's new* and *Breaking changes* for the version. Learn pages have stable heading anchors (for example `.../whats-new/dotnet-11/runtime#runtime-async`), which make them cheaper to cite and re-read than blog posts.
4. For GC/runtime settings, confirm the setting name, default, and supported versions in the runtime-config docs.
5. Treat blog benchmark numbers as illustrative only; re-measure on the target workload.
6. Use `site:` searches (for example `site:devblogs.microsoft.com/dotnet SearchValues` or `site:github.com/dotnet/runtime/pull <term>`) when no entry point below fits.

## Annual performance deep dives (Stephen Toub) — by version

| Version | Article |
|---|---|
| .NET 11 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-11/ |
| .NET 10 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10/ |
| .NET 9 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-9/ |
| .NET 8 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-8/ |
| .NET 7 | https://devblogs.microsoft.com/dotnet/performance_improvements_in_net_7/ |
| .NET 6 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-6/ |
| .NET 5 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-5/ |
| .NET Core 3.0 | https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-core-3-0/ |

All posts by the author: https://devblogs.microsoft.com/dotnet/author/toub/

## Other in-depth .NET engineering articles

| Topic | Source |
|---|---|
| async/await internals | https://devblogs.microsoft.com/dotnet/how-async-await-really-works/ |
| ValueTask usage and costs | https://devblogs.microsoft.com/dotnet/understanding-the-whys-whats-and-whens-of-valuetask/ |
| ConfigureAwait | https://devblogs.microsoft.com/dotnet/configureawait-faq/ |
| Channels (producer/consumer) | https://devblogs.microsoft.com/dotnet/an-introduction-to-system-threading-channels/ |
| Regex engine/source generator (.NET 7) | https://devblogs.microsoft.com/dotnet/regular-expression-improvements-in-dotnet-7/ |
| System.IO.Pipelines | https://devblogs.microsoft.com/dotnet/system-io-pipelines-high-performance-io-in-net/ |
| .NET Blog performance category | https://devblogs.microsoft.com/dotnet/category/performance/ |

## GC and memory management

| Topic | Source |
|---|---|
| Maoni Stephens' .NET Blog posts | https://devblogs.microsoft.com/dotnet/author/maoni/ |
| Maoni Stephens' blog (DATAS, regions, GC tuning) | https://maoni0.medium.com/ |
| Memory performance analysis guide (Maoni) | https://github.com/Maoni0/mem-doc/blob/master/doc/.NETMemoryPerformanceAnalysis.md |
| GC fundamentals | https://learn.microsoft.com/dotnet/standard/garbage-collection/fundamentals |
| Workstation vs server GC | https://learn.microsoft.com/dotnet/standard/garbage-collection/workstation-server-gc |
| DATAS (dynamic adaptation to app sizes) | https://learn.microsoft.com/dotnet/standard/garbage-collection/datas |
| GC runtime configuration settings | https://learn.microsoft.com/dotnet/core/runtime-config/garbage-collector |
| Large object heap | https://learn.microsoft.com/dotnet/standard/garbage-collection/large-object-heap |
| GC design (Book of the Runtime) | https://github.com/dotnet/runtime/blob/main/docs/design/coreclr/botr/garbage-collection.md |

## JIT, compilation, and runtime configuration

| Topic | Source |
|---|---|
| Compilation settings (tiered compilation, PGO, ReadyToRun use) | https://learn.microsoft.com/dotnet/core/runtime-config/compilation |
| Threading / thread pool settings | https://learn.microsoft.com/dotnet/core/runtime-config/threading |
| Globalization settings (invariant mode) | https://learn.microsoft.com/dotnet/core/runtime-config/globalization |
| JIT design docs | https://github.com/dotnet/runtime/tree/main/docs/design/coreclr/jit |
| Book of the Runtime | https://github.com/dotnet/runtime/blob/main/docs/design/coreclr/botr/README.md |

## Version, SDK, and runtime selection

| Topic | Source |
|---|---|
| How SDK and runtime versions are selected | https://learn.microsoft.com/dotnet/core/versions/selection |
| global.json | https://learn.microsoft.com/dotnet/core/tools/global-json |
| Target frameworks | https://learn.microsoft.com/dotnet/standard/frameworks |
| What's new in .NET 11 | https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/overview |
| What's new in .NET 11 runtime (runtime async, JIT, GC) | https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/runtime |
| What's new in .NET 10 | https://learn.microsoft.com/dotnet/core/whats-new/dotnet-10/overview |
| What's new in .NET 9 | https://learn.microsoft.com/dotnet/core/whats-new/dotnet-9/overview |
| What's new in .NET 8 | https://learn.microsoft.com/dotnet/core/whats-new/dotnet-8/overview |
| Breaking changes by version | https://learn.microsoft.com/dotnet/core/compatibility/breaking-changes |
| Support policy | https://dotnet.microsoft.com/platform/support/policy/dotnet-core |

## Deployment

| Topic | Source |
|---|---|
| Native AOT | https://learn.microsoft.com/dotnet/core/deploying/native-aot/ |
| ReadyToRun | https://learn.microsoft.com/dotnet/core/deploying/ready-to-run |
| Trimming | https://learn.microsoft.com/dotnet/core/deploying/trimming/trim-self-contained |

## BCL / library guidance

| Topic | Source |
|---|---|
| Memory&lt;T&gt; and Span&lt;T&gt; guidelines | https://learn.microsoft.com/dotnet/standard/memory-and-spans/memory-t-usage-guidelines |
| Regex best practices | https://learn.microsoft.com/dotnet/standard/base-types/best-practices-regex |
| Regex source generators | https://learn.microsoft.com/dotnet/standard/base-types/regular-expression-source-generators |
| System.Text.Json source generation | https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/source-generation |
| Collections selection | https://learn.microsoft.com/dotnet/standard/collections/selecting-a-collection-class |
| Frozen collections API | https://learn.microsoft.com/dotnet/api/system.collections.frozen |
| SearchValues&lt;T&gt; API | https://learn.microsoft.com/dotnet/api/system.buffers.searchvalues-1 |
| Performance analyzers (CA18xx) | https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/performance-warnings |
| ASP.NET Core performance best practices | https://learn.microsoft.com/aspnet/core/fundamentals/best-practices |

## Diagnostics tools

| Topic | Source |
|---|---|
| Diagnostics overview | https://learn.microsoft.com/dotnet/core/diagnostics/ |
| dotnet-trace | https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace |
| dotnet-counters | https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters |
| dotnet-gcdump | https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-gcdump |
| Built-in runtime metrics | https://learn.microsoft.com/dotnet/core/diagnostics/built-in-metrics-runtime |
| Well-known event counters | https://learn.microsoft.com/dotnet/core/diagnostics/available-counters |
| Debug high CPU (tutorial) | https://learn.microsoft.com/dotnet/core/diagnostics/debug-highcpu |
| Debug memory leak (tutorial) | https://learn.microsoft.com/dotnet/core/diagnostics/debug-memory-leak |
| PerfView | https://github.com/microsoft/perfview |
| dotnet/diagnostics repo | https://github.com/dotnet/diagnostics |

## Benchmarking

| Topic | Source |
|---|---|
| BenchmarkDotNet overview | https://benchmarkdotnet.org/articles/overview.html |
| BenchmarkDotNet good practices | https://benchmarkdotnet.org/articles/guides/good-practices.html |
| Diagnosers (memory, disassembly, threading) | https://benchmarkdotnet.org/articles/configs/diagnosers.html |
| Jobs (multiple runtimes, run strategies) | https://benchmarkdotnet.org/articles/configs/jobs.html |
| Toolchains | https://benchmarkdotnet.org/articles/configs/toolchains.html |
| BenchmarkDotNet repo | https://github.com/dotnet/BenchmarkDotNet |
| Microbenchmark design guidelines (dotnet/performance) | https://github.com/dotnet/performance/blob/main/docs/microbenchmark-design-guidelines.md |
| dotnet/performance repo | https://github.com/dotnet/performance |

## dotnet/runtime implementation research

| Purpose | Entry point |
|---|---|
| Repository | https://github.com/dotnet/runtime |
| Performance-tagged issues/PRs | https://github.com/dotnet/runtime/labels/tenet-performance |
| Search merged PRs | `https://github.com/dotnet/runtime/pulls?q=is:pr+is:merged+<term>` |
| Shipped version of a PR | Check the PR's milestone or the release branch/tag containing the merge commit |
