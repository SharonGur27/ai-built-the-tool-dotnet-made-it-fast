# 08 – Native AOT feasibility (net11.0, win-x64) — BLOCKED

Purpose: try a Native AOT publish of the final revision using only the local NuGet cache (no downloads),
without changing committed project files.

## Attempt 1 (as specified)
```powershell
$src="$env:USERPROFILE\.nuget\packages"
dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 -p:PublishAot=true -o artifacts\aot-net11 --source $src -p:RestoreSources=$src
```
Result: restore failure (full output: attempt1-multitarget.txt). The project multi-targets net11.0;net10.0 and
restore with a RID + PublishAot resolves packs for BOTH TFMs; the net10 packs are not cached:
```
error NU1102: Unable to find package Microsoft.NETCore.App.Runtime.NativeAOT.win-x64 with version (= 10.0.16)
error NU1102: Unable to find package runtime.win-x64.Microsoft.DotNet.ILCompiler with version (= 10.0.16)
error NU1102: Unable to find package Microsoft.NETCore.App.Runtime.win-x64 with version (= 10.0.16)
error NU1102: Unable to find package Microsoft.AspNetCore.App.Runtime.win-x64 with version (= 10.0.16)
error NU1102: Unable to find package Microsoft.WindowsDesktop.App.Runtime.win-x64 with version (= 10.0.16)
```

## Attempt 2 (net11.0 only via a command-line global property; no project-file change)
```powershell
dotnet publish src\SecretScan -c Release -f net11.0 -r win-x64 -p:PublishAot=true -p:TargetFrameworks=net11.0 -o artifacts\aot-net11 --source $src -p:RestoreSources=$src
```
Restore SUCCEEDED from the local cache (microsoft.dotnet.ilcompiler / runtime.win-x64.microsoft.dotnet.ilcompiler
11.0.1 are present in the cache — see anomaly below). IL build succeeded. The native step failed:
```
...\microsoft.dotnet.ilcompiler\11.0.1\build\Microsoft.NETCore.Native.Windows.targets(152,5): error : vswhere.exe failed to
locate Visual Studio with Microsoft.VisualStudio.Component.VC.Tools.x86.x64. Ensure you have all the required prerequisites
documented at https://aka.ms/nativeaot-prerequisites, in particular the Desktop Development for C++ workload in Visual Studio.
```
(full output: attempt2-net11only.txt). vswhere finds "Visual Studio Community 2026" but without the C++ (VC.Tools x86.x64)
workload; no link.exe/cl.exe on PATH. Installing it is outside the authorization → **BLOCKER for user decision**.
No native object was produced, so no AOT/trim warnings (IL2xxx/IL3xxx: 0 lines in the log) and no measurements.
`artifacts\aot-net11` was created by the publish command but is empty.

## Anomaly
The handoff said the cache only had ILCompiler 11.0.0; the cache actually contains 11.0.1 for
microsoft.dotnet.ilcompiler and runtime.win-x64.microsoft.dotnet.ilcompiler, created 2026-12-09 00:42:03
(before this resumed session, around the time of the pre-restart E2 publish at 00:41:58). Origin unknown. This
session's restores were restricted to the local cache and did not download anything.

## Not measured, expectations only
[DOC, not re-verified tonight] Under Native AOT RegexOptions.Compiled is ignored and the regex interpreter is used.
[HYPOTHESIS] Since regex is < 1% of sampled time (results/06, 07) this would barely matter for throughput, while
AOT could remove most of the ~240 ms of host/runtime startup wait measured in results/06 startup-floor. Unverified.

## Gitleaks
`Get-Command gitleaks` → not found. Comparison NOT performed (installing is not authorized).
