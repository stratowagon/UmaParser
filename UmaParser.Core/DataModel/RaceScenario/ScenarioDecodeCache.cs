namespace UmaParser.DataModel.RaceScenario;

/// <summary>
/// Scenarios parsed while JSON binding is still walking <c>race_scenario</c> bytes.
/// One import at a time. The web host and the tests run the import on a single thread.
/// </summary>
internal static class ScenarioDecodeCache
{
    [ThreadStatic]
    private static List<RaceScenarioData>? _parsed;

    public static void Begin()
    {
        _parsed ??= new List<RaceScenarioData>();
        _parsed.Clear();
    }

    public static void Add(RaceScenarioData data) => (_parsed ??= new List<RaceScenarioData>()).Add(data);

    public static bool TryTake(int expected, List<RaceScenarioData> destination)
    {
        if (_parsed == null || _parsed.Count != expected)
        {
            return false;
        }

        destination.AddRange(_parsed);
        _parsed.Clear();
        return true;
    }

    public static void Clear() => _parsed?.Clear();
}
