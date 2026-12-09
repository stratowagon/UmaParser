using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using UmaParser.Import;

// Times the Team Trials import pipeline. One process is one round:
// load fixture bytes, warm up, then parse every file --repeat times.
// CI runs the base build and the head build in alternating rounds and
// compares medians. This project is copied onto the base tree before
// that build, so the harness stays the same and UmaParser.Core is what changes.
//
// Usage:
//   dotnet run --project Tools/ParseBench -c Release -- --fixtures <dir> --repeat 4 --json out.json
//
// --fixtures is a directory of capture JSON. Every file whose first 8 KB
// contains "race_start_params_array" is a Team Trials capture (the same
// check CaptureImportService uses). manifest.json is skipped.
// --repeat is how many times that set is parsed inside the timed section.
// Raise it when one pass is too short for a stable median.

if (args.Length == 0 || args.Any(arg => arg is "-h" or "--help" or "/?"))
{
    Console.WriteLine(
        """
        ParseBench times CaptureImportService.TryImport on Team Trials fixtures.

          --fixtures <dir>   Directory of capture JSON (searched recursively)
          --repeat <n>       Timed passes over the set (default 4)
          --warmup <n>       Untimed passes before the clock starts (default 1)
          --json <path>      Write one JSON object with phase milliseconds
        """);
    return args.Length == 0 ? 1 : 0;
}

string? fixtures = null;
int repeat = 4;
int warmup = 1;
string? jsonPath = null;
for (int i = 0; i < args.Length; i++)
{
    string arg = args[i];
    string? Next()
    {
        if (i + 1 >= args.Length)
        {
            throw new InvalidOperationException($"Missing value for {arg}.");
        }

        return args[++i];
    }

    switch (arg)
    {
        case "--fixtures":
            fixtures = Next();
            break;
        case "--repeat":
            repeat = int.Parse(Next()!, CultureInfo.InvariantCulture);
            break;
        case "--warmup":
            warmup = int.Parse(Next()!, CultureInfo.InvariantCulture);
            break;
        case "--json":
            jsonPath = Next();
            break;
        default:
            Console.Error.WriteLine($"Unknown argument: {arg}");
            return 1;
    }
}

if (string.IsNullOrWhiteSpace(fixtures) || !Directory.Exists(fixtures))
{
    Console.Error.WriteLine("--fixtures must be an existing directory.");
    return 1;
}

if (repeat < 1 || warmup < 0)
{
    Console.Error.WriteLine("--repeat must be >= 1 and --warmup must be >= 0.");
    return 1;
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

List<Fixture> files = Load(fixtures);
if (files.Count < 40)
{
    Console.Error.WriteLine($"Expected at least 40 Team Trials fixtures, found {files.Count}.");
    return 1;
}

int sink = 0;
for (int pass = 0; pass < warmup; pass++)
{
    sink += ParseAll(files);
}

GC.Collect();
GC.WaitForPendingFinalizers();
GC.Collect();

ImportPhaseTiming.Reset();
long started = Stopwatch.GetTimestamp();
for (int pass = 0; pass < repeat; pass++)
{
    sink += ParseAll(files);
}

TimeSpan total = Stopwatch.GetElapsedTime(started);
var result = new BenchResult
{
    Files = files.Count,
    Repeats = repeat,
    BindMs = Ms(ImportPhaseTiming.JsonBind),
    DecodeMs = Ms(ImportPhaseTiming.ScenarioDecode),
    ParseMs = Ms(ImportPhaseTiming.ScenarioParse),
    ModelMs = Ms(ImportPhaseTiming.Model),
    TotalMs = Math.Round(total.TotalMilliseconds, 3),
    Sink = sink,
};

string line = string.Create(
    CultureInfo.InvariantCulture,
    $"PARSE_BENCH files={result.Files} repeats={result.Repeats} bind={result.BindMs:0.000} decode={result.DecodeMs:0.000} parse={result.ParseMs:0.000} model={result.ModelMs:0.000} total={result.TotalMs:0.000}");
Console.WriteLine(line);

if (!string.IsNullOrWhiteSpace(jsonPath))
{
    string? directory = Path.GetDirectoryName(Path.GetFullPath(jsonPath));
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }

    File.WriteAllText(jsonPath, JsonSerializer.Serialize(result, BenchResult.Json) + "\n");
}

return 0;

static int ParseAll(List<Fixture> files)
{
    int sink = 0;
    foreach (Fixture file in files)
    {
        CaptureImportResult result = CaptureImportService.TryImport(file.Name, file.Bytes);
        if (!result.IsTeamTrial)
        {
            throw new InvalidOperationException(
                $"{file.Name} imported as {result.Status}: {result.ErrorMessage}");
        }

        sink += result.ResponseTypeName?.Length ?? 0;
    }

    return sink;
}

static List<Fixture> Load(string root)
{
    ReadOnlySpan<byte> marker = "\"race_start_params_array\""u8;
    var files = new List<Fixture>();
    foreach (string path in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal))
    {
        if (string.Equals(Path.GetFileName(path), "manifest.json", StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        byte[] bytes = File.ReadAllBytes(path);
        int limit = Math.Min(bytes.Length, 8192);
        if (bytes.AsSpan(0, limit).IndexOf(marker) < 0)
        {
            continue;
        }

        files.Add(new Fixture(Path.GetFileName(path), bytes));
    }

    return files;
}

static double Ms(TimeSpan time) => Math.Round(time.TotalMilliseconds, 3);

sealed record Fixture(string Name, byte[] Bytes);

sealed class BenchResult
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public int Files { get; set; }
    public int Repeats { get; set; }
    public double BindMs { get; set; }
    public double DecodeMs { get; set; }
    public double ParseMs { get; set; }
    public double ModelMs { get; set; }
    public double TotalMs { get; set; }
    public int Sink { get; set; }
}
