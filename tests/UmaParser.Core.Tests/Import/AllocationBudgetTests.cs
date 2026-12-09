using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using UmaParser.Core.Tests.TestSupport;
using UmaParser.Import;
using Xunit;

namespace UmaParser.Core.Tests.Import;

/// <summary>
/// Steady-state managed bytes for a Team Trials import.
/// <see cref="CaptureImportService.TryImport(string, byte[])"/> is the app pipeline:
/// raw UTF-8, JSON bind, scenario decode, scenario parse, and model build.
///
/// The checked-in baseline is allocation-baseline.json beside this file. The test
/// prints actual against baseline for every file and for the total. It fails when
/// a file or the total is more than <see cref="OverRatio"/> over that baseline.
/// Wall-clock limits are the wrong tool on a shared runner (they move 20–30%),
/// so this gate is bytes. The 15% margin is the headroom for OS differences and
/// SDK patch versions. Refresh it only on purpose, from a Release build:
///
///   UPDATE_ALLOCATION_BASELINE=1 dotnet test tests/UmaParser.Core.Tests/UmaParser.Core.Tests.csproj -c Release --filter FullyQualifiedName~AllocationBudgetTests
///
/// The scripts under .github/scripts/update-allocation-baseline set that variable.
/// The comparison runs in Debug and Release. Writing the baseline from Debug is refused.
/// </summary>
public sealed class AllocationBudgetTests
{
    public const double OverRatio = 0.15;
    const int WarmupPasses = 2;
    const int MeasuredPasses = 5;

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    readonly ITestOutputHelper _output;

    public AllocationBudgetTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void TeamTrial_import_stays_within_the_allocation_budget()
    {
        string baselinePath = BaselinePath();
        List<LoadedFixture> files = LoadTeamTrials();
        Assert.True(files.Count >= 40, $"Expected the Team Trials fixture set, found {files.Count}.");

        Warmup(files);
        Measurement measured = Measure(files);
        string report = Report(measured, baselinePath, ReadBaseline(baselinePath));
        Log(report);

        if (Accepting)
        {
            if (!IsReleaseBuild)
            {
                Assert.Fail(
                    "UPDATE_ALLOCATION_BASELINE is set, and this process is a Debug build. " +
                    "Debug numbers must not replace the Release baseline. Re-run with -c Release.");
            }

            WriteBaseline(baselinePath, measured);
            Log($"Wrote allocation baseline {baselinePath}");
            return;
        }

        BaselineDocument? baseline = ReadBaseline(baselinePath);
        if (baseline == null)
        {
            Assert.Fail(
                $"Allocation baseline is missing: {baselinePath}{Environment.NewLine}" +
                "Generate it from a Release build with UPDATE_ALLOCATION_BASELINE=1 " +
                "and commit allocation-baseline.json. See AGENTS.md.");
        }

        var expected = baseline.Files.ToDictionary(file => file.Path, file => file.Bytes, StringComparer.Ordinal);
        var actualPaths = new HashSet<string>(measured.Best.Keys, StringComparer.Ordinal);
        var missing = expected.Keys.Where(path => !actualPaths.Contains(path)).OrderBy(path => path, StringComparer.Ordinal).ToList();
        var added = actualPaths.Where(path => !expected.ContainsKey(path)).OrderBy(path => path, StringComparer.Ordinal).ToList();
        if (missing.Count > 0 || added.Count > 0)
        {
            Assert.Fail(
                "Allocation baseline does not list the current Team Trials fixtures." + Environment.NewLine +
                "Missing from this run: " + (missing.Count == 0 ? "(none)" : string.Join(", ", missing)) + Environment.NewLine +
                "Not in the baseline: " + (added.Count == 0 ? "(none)" : string.Join(", ", added)) + Environment.NewLine +
                "Refresh with UPDATE_ALLOCATION_BASELINE=1 when the fixture set change is intentional.");
        }

        var over = new List<string>();
        foreach (string path in actualPaths.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (Over(measured.Best[path], expected[path]))
            {
                over.Add(path);
            }
        }

        if (Over(measured.Total, baseline.Total))
        {
            over.Add("TOTAL");
        }

        if (over.Count > 0)
        {
            Assert.Fail(
                $"Allocation budget exceeded (more than {OverRatio * 100:0}% over the Release baseline).{Environment.NewLine}" +
                report + Environment.NewLine +
                "Over: " + string.Join(", ", over) + Environment.NewLine +
                "If the increase is intentional, refresh from a Release build with UPDATE_ALLOCATION_BASELINE=1 " +
                "and commit allocation-baseline.json.");
        }
    }

    static List<LoadedFixture> LoadTeamTrials()
    {
        var files = new List<LoadedFixture>();
        foreach (FixtureEntry entry in FixtureCatalog.TeamTrials.OrderBy(item => item.RelativePath, StringComparer.Ordinal))
        {
            byte[] bytes = File.ReadAllBytes(FixtureCatalog.FullPath(entry));
            files.Add(new LoadedFixture(entry.RelativePath, entry.FileName, bytes));
        }

        return files;
    }

    static void Warmup(List<LoadedFixture> files)
    {
        for (int pass = 0; pass < WarmupPasses; pass++)
        {
            foreach (LoadedFixture file in files)
            {
                CaptureImportResult result = CaptureImportService.TryImport(file.Name, file.Bytes);
                if (!result.IsTeamTrial)
                {
                    throw new InvalidOperationException(
                        $"{file.RelativePath} imported as {result.Status}: {result.ErrorMessage}");
                }
            }
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    static Measurement Measure(List<LoadedFixture> files)
    {
        var best = new Dictionary<string, long>(StringComparer.Ordinal);
        var worst = new Dictionary<string, long>(StringComparer.Ordinal);
        long bestTotal = long.MaxValue;
        long worstTotal = 0;
        for (int pass = 0; pass < MeasuredPasses; pass++)
        {
            long passTotal = 0;
            foreach (LoadedFixture file in files)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                CaptureImportResult result = CaptureImportService.TryImport(file.Name, file.Bytes);
                long delta = GC.GetAllocatedBytesForCurrentThread() - before;
                if (!result.IsTeamTrial)
                {
                    throw new InvalidOperationException(
                        $"{file.RelativePath} imported as {result.Status}: {result.ErrorMessage}");
                }

                // Touch the result so the import stays live through the counter read.
                _ = result.ResponseTypeName;
                passTotal += delta;
                if (!best.TryGetValue(file.RelativePath, out long min) || delta < min)
                {
                    best[file.RelativePath] = delta;
                }

                if (!worst.TryGetValue(file.RelativePath, out long max) || delta > max)
                {
                    worst[file.RelativePath] = delta;
                }
            }

            if (passTotal < bestTotal)
            {
                bestTotal = passTotal;
            }

            if (passTotal > worstTotal)
            {
                worstTotal = passTotal;
            }
        }

        long sumOfMins = 0;
        foreach (long value in best.Values)
        {
            sumOfMins += value;
        }

        return new Measurement(best, worst, sumOfMins, bestTotal, worstTotal);
    }

    string Report(Measurement measured, string baselinePath, BaselineDocument? baseline)
    {
        var expected = baseline?.Files.ToDictionary(file => file.Path, file => file.Bytes, StringComparer.Ordinal);
        var report = new StringBuilder();
        report.AppendLine(CultureInfo.InvariantCulture, $"Allocation budget (fail above +{OverRatio * 100:0}%). Release={IsReleaseBuild}");
        report.AppendLine(baselinePath);
        report.AppendLine(
            $"{"file",-72} {"actual",14} {"baseline",14} {"delta",8} {"spread",8}");
        foreach (string path in measured.Best.Keys.OrderBy(path => path, StringComparer.Ordinal))
        {
            long actual = measured.Best[path];
            long worst = measured.Worst[path];
            long? budget = expected != null && expected.TryGetValue(path, out long baselineBytes) ? baselineBytes : null;
            report.AppendLine(FormatRow(path, actual, budget, worst - actual));
        }

        long? totalBudget = baseline?.Total;
        report.AppendLine(FormatRow("TOTAL", measured.Total, totalBudget, measured.WorstTotal - measured.BestTotal));
        report.AppendLine(CultureInfo.InvariantCulture,
            $"pass totals min={measured.BestTotal:N0} max={measured.WorstTotal:N0} (sum of per-file minimums={measured.Total:N0})");
        return report.ToString();
    }

    static string FormatRow(string name, long actual, long? baseline, long spreadBytes)
    {
        string budget = baseline.HasValue ? baseline.Value.ToString("N0", CultureInfo.InvariantCulture) : "-";
        string delta = "-";
        if (baseline is > 0)
        {
            double ratio = (double)(actual - baseline.Value) / baseline.Value;
            delta = ratio.ToString("+0.0%;-0.0%;+0.0%", CultureInfo.InvariantCulture);
        }

        double spread = actual == 0 ? 0 : (double)spreadBytes / actual;
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0,-72} {1,14:N0} {2,14} {3,8} {4,8:0.0%}",
            name,
            actual,
            budget,
            delta,
            spread);
    }

    static bool Over(long actual, long baseline)
    {
        if (baseline < 0)
        {
            return true;
        }

        double limit = baseline + (baseline * OverRatio);
        return actual > limit;
    }

    static void WriteBaseline(string path, Measurement measured)
    {
        var document = new BaselineDocument
        {
            Note = "Steady-state managed bytes for CaptureImportService.TryImport(fileName, utf8Bytes) " +
                   $"on Team Trials fixtures. Minimum of {MeasuredPasses} passes after {WarmupPasses} warm-up passes, Release. " +
                   $"The test fails when a file or the total is more than {OverRatio * 100:0}% over. " +
                   "Refresh with UPDATE_ALLOCATION_BASELINE=1 from a Release build (see AGENTS.md).",
            Total = measured.Total,
            Files = measured.Best
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new BaselineEntry { Path = pair.Key, Bytes = pair.Value })
                .ToList(),
        };
        string json = JsonSerializer.Serialize(document, JsonOptions).Replace("\r\n", "\n", StringComparison.Ordinal);
        if (!json.EndsWith('\n'))
        {
            json += "\n";
        }

        File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    static BaselineDocument? ReadBaseline(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return JsonSerializer.Deserialize<BaselineDocument>(File.ReadAllText(path), JsonOptions);
    }

    void Log(string text)
    {
        Console.WriteLine(text);
        _output.WriteLine(text);
    }

    static bool Accepting =>
        string.Equals(Environment.GetEnvironmentVariable("UPDATE_ALLOCATION_BASELINE"), "1", StringComparison.Ordinal);

    static bool IsReleaseBuild
    {
        get
        {
            DebuggableAttribute? debuggable = typeof(AllocationBudgetTests).Assembly.GetCustomAttribute<DebuggableAttribute>();
            return debuggable != null && !debuggable.IsJITOptimizerDisabled;
        }
    }

    static string BaselinePath([CallerFilePath] string sourceFile = "") =>
        Path.Combine(Path.GetDirectoryName(sourceFile)!, "allocation-baseline.json");

    sealed record LoadedFixture(string RelativePath, string Name, byte[] Bytes);

    sealed record Measurement(
        Dictionary<string, long> Best,
        Dictionary<string, long> Worst,
        long Total,
        long BestTotal,
        long WorstTotal);

    sealed class BaselineDocument
    {
        public string Note { get; set; } = "";
        public long Total { get; set; }
        public List<BaselineEntry> Files { get; set; } = new();
    }

    sealed class BaselineEntry
    {
        public string Path { get; set; } = "";
        public long Bytes { get; set; }
    }
}
