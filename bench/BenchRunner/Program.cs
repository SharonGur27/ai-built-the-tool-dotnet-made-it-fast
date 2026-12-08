// Minimal benchmark runner for out-of-process CLI measurements.
//
// Usage: BenchRunner <plan.json> <outDir>
//
// plan.json:
// { "runs": 10, "warmup": 2,
//   "variants": [ { "name": "baseline", "exe": "path.exe", "args": ["a","b"], "workdir": "." } ] }
//
// Isolation: acquires the named mutex Local\NetConf2026Benchmarks (20 min timeout) before the
// first measured child process starts and holds it until every child has exited. Variants are run
// round-robin (interleaved) so slow drift affects all variants equally.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static partial class Program
{
    private const string MutexName = @"Local\NetConf2026Benchmarks";
    private static readonly TimeSpan MutexTimeout = TimeSpan.FromMinutes(20);

    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("usage: BenchRunner <plan.json> <outDir>");
            return 2;
        }

        var plan = JsonSerializer.Deserialize<Plan>(File.ReadAllText(args[0]),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        string outDir = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(outDir);
        File.Copy(args[0], Path.Combine(outDir, "plan.json"), overwrite: true);

        if (!OnAcPower(out string power))
        {
            File.WriteAllText(Path.Combine(outDir, "PENDING.txt"), $"Not on AC power ({power}); measurements pending.\n");
            Console.Error.WriteLine($"PENDING: not on AC power ({power})");
            return 3;
        }

        using var mutex = new Mutex(initiallyOwned: false, MutexName);
        bool acquired = false;
        try
        {
            try
            {
                acquired = mutex.WaitOne(MutexTimeout);
            }
            catch (AbandonedMutexException)
            {
                acquired = true; // previous owner died; we now own it
            }

            if (!acquired)
            {
                File.WriteAllText(Path.Combine(outDir, "PENDING.txt"),
                    $"Could not acquire {MutexName} within {MutexTimeout}; measurements pending.\n");
                Console.Error.WriteLine("PENDING: mutex timeout");
                return 3;
            }

            Console.Error.WriteLine($"Acquired {MutexName} at {DateTime.Now:O}; power={power}");
            return Run(plan, outDir, power);
        }
        finally
        {
            if (acquired)
            {
                mutex.ReleaseMutex();
                Console.Error.WriteLine($"Released {MutexName} at {DateTime.Now:O}");
            }
        }
    }

    private static int Run(Plan plan, string outDir, string power)
    {
        var rows = new List<Row>();
        var csv = new StringBuilder("variant,iteration,warmup,wall_ms,cpu_ms,user_ms,kernel_ms,peak_ws_mb,exit_code,stdout_lines,stdout_sha256\n");

        int total = plan.Warmup + plan.Runs;
        for (int i = 0; i < total; i++)
        {
            bool warm = i < plan.Warmup;
            foreach (var v in plan.Variants)
            {
                Row r = RunOnce(v, i, warm, outDir);
                rows.Add(r);
                csv.Append(CultureInfo.InvariantCulture,
                    $"{r.Variant},{r.Iteration},{r.Warmup},{r.WallMs:F2},{r.CpuMs:F2},{r.UserMs:F2},{r.KernelMs:F2},{r.PeakWsMb:F2},{r.ExitCode},{r.StdoutLines},{r.StdoutSha}\n");
                Console.Error.WriteLine($"  {v.Name,-28} #{i}{(warm ? " (warmup)" : "")}: wall={r.WallMs:F1} ms cpu={r.CpuMs:F1} ms ws={r.PeakWsMb:F1} MB exit={r.ExitCode} lines={r.StdoutLines}");
            }
        }

        File.WriteAllText(Path.Combine(outDir, "raw.csv"), csv.ToString());

        var summary = new StringBuilder();
        summary.AppendLine($"# Benchmark summary ({DateTime.Now:O})");
        summary.AppendLine($"machine={Environment.MachineName} cpus={Environment.ProcessorCount} os={RuntimeInformation.OSDescription} power={power}");
        summary.AppendLine($"runs={plan.Runs} warmup={plan.Warmup} (interleaved round-robin), mutex={MutexName}");
        summary.AppendLine();
        summary.AppendLine("| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |");
        summary.AppendLine("|---|---:|---:|---:|---:|---:|---|---|");
        foreach (var v in plan.Variants)
        {
            var m = rows.Where(r => r.Variant == v.Name && !r.Warmup).ToList();
            var shas = rows.Where(r => r.Variant == v.Name).Select(r => r.StdoutSha).Distinct().ToList();
            var exits = string.Join("/", m.Select(r => r.ExitCode).Distinct());
            summary.AppendLine(CultureInfo.InvariantCulture,
                $"| {v.Name} | {Median(m.Select(r => r.WallMs)):F1} | {m.Min(r => r.WallMs):F1} | {m.Max(r => r.WallMs):F1} | {Median(m.Select(r => r.CpuMs)):F1} | {Median(m.Select(r => r.PeakWsMb)):F1} | {string.Join(" ", shas.Select(s => s[..12]))} | {exits} |");
        }
        File.WriteAllText(Path.Combine(outDir, "summary.md"), summary.ToString());
        Console.Out.Write(summary);
        return 0;
    }

    private static Row RunOnce(Variant v, int iteration, bool warmup, string outDir)
    {
        var psi = new ProcessStartInfo(v.Exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = string.IsNullOrEmpty(v.Workdir) ? Environment.CurrentDirectory : v.Workdir,
        };
        foreach (var a in v.Args) psi.ArgumentList.Add(a);
        if (v.Env is not null) foreach (var kv in v.Env) psi.Environment[kv.Key] = kv.Value;

        var sw = Stopwatch.StartNew();
        using var p = Process.Start(psi)!;
        var stdoutTask = Task.Run(() => ReadAll(p.StandardOutput.BaseStream));
        var stderrTask = p.StandardError.ReadToEndAsync();
        p.WaitForExit();
        sw.Stop();
        byte[] stdout = stdoutTask.Result;
        string stderr = stderrTask.Result;

        GetProcessTimes(p.SafeHandle, out _, out _, out long kernel, out long user);
        var mem = new ProcessMemoryCounters { cb = (uint)Marshal.SizeOf<ProcessMemoryCounters>() };
        K32GetProcessMemoryInfo(p.SafeHandle, ref mem, mem.cb);

        if (iteration == 0)
        {
            File.WriteAllBytes(Path.Combine(outDir, $"{v.Name}.stdout.txt"), stdout);
            File.WriteAllText(Path.Combine(outDir, $"{v.Name}.stderr.txt"), stderr);
        }

        int lines = 0;
        foreach (byte b in stdout) if (b == (byte)'\n') lines++;

        return new Row(v.Name, iteration, warmup, sw.Elapsed.TotalMilliseconds,
            (kernel + user) / 10_000.0, user / 10_000.0, kernel / 10_000.0,
            mem.PeakWorkingSetSize / (1024.0 * 1024.0), p.ExitCode, lines,
            Convert.ToHexStringLower(SHA256.HashData(stdout)));
    }

    private static byte[] ReadAll(Stream s)
    {
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static double Median(IEnumerable<double> xs)
    {
        var a = xs.OrderBy(x => x).ToArray();
        if (a.Length == 0) return double.NaN;
        return a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) / 2;
    }

    private static bool OnAcPower(out string description)
    {
        if (!GetSystemPowerStatus(out SystemPowerStatus s))
        {
            description = "unknown";
            return true;
        }
        description = s.ACLineStatus switch { 0 => "battery", 1 => "AC", _ => "unknown" } + $" battery={s.BatteryLifePercent}%";
        return s.ACLineStatus != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint cb, PageFaultCount;
        public nuint PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
            QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SystemPowerStatus status);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessTimes(Microsoft.Win32.SafeHandles.SafeProcessHandle h,
        out long creation, out long exit, out long kernel, out long user);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool K32GetProcessMemoryInfo(Microsoft.Win32.SafeHandles.SafeProcessHandle h,
        ref ProcessMemoryCounters counters, uint cb);

    private sealed record Row(string Variant, int Iteration, bool Warmup, double WallMs, double CpuMs,
        double UserMs, double KernelMs, double PeakWsMb, int ExitCode, int StdoutLines, string StdoutSha);
}

internal sealed class Plan
{
    public int Runs { get; set; } = 10;
    public int Warmup { get; set; } = 2;
    public List<Variant> Variants { get; set; } = [];
}

internal sealed class Variant
{
    public string Name { get; set; } = "";
    public string Exe { get; set; } = "";
    public List<string> Args { get; set; } = [];
    public string? Workdir { get; set; }
    public Dictionary<string, string>? Env { get; set; }
}
