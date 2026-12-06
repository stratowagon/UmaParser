namespace UmaParser.Import;

/// <summary>
/// Accumulates time spent inside capture import. The web shell resets this for each drop
/// and writes one console line. Not a profile of the UI.
/// </summary>
public static class ImportPhaseTiming
{
    public static TimeSpan Json { get; private set; }

    /// <summary>Base64 decode plus gzip inflate of <c>race_scenario</c> blobs.</summary>
    public static TimeSpan ScenarioDecode { get; private set; }

    /// <summary>Byte-level parse of the inflated scenario buffer.</summary>
    public static TimeSpan ScenarioParse { get; private set; }

    public static void Reset()
    {
        Json = TimeSpan.Zero;
        ScenarioDecode = TimeSpan.Zero;
        ScenarioParse = TimeSpan.Zero;
    }

    internal static void AddJson(TimeSpan time) => Json += time;

    internal static void AddScenarioDecode(TimeSpan time) => ScenarioDecode += time;

    internal static void AddScenarioParse(TimeSpan time) => ScenarioParse += time;
}
