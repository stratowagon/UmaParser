namespace UmaParser.Import;

/// <summary>
/// Accumulates time spent inside capture import. The web shell resets this for each drop
/// and writes one console line. Not a profile of the UI.
/// </summary>
public static class ImportPhaseTiming
{
    /// <summary>Building a <see cref="System.Text.Json.JsonDocument"/> before binding. Zero on the direct UTF-8 path.</summary>
    public static TimeSpan JsonScan { get; private set; }

    /// <summary>Binding JSON into capture objects, excluding scenario decode and byte parse.</summary>
    public static TimeSpan JsonBind { get; private set; }

    /// <summary><see cref="JsonScan"/> plus <see cref="JsonBind"/>.</summary>
    public static TimeSpan Json => JsonScan + JsonBind;

    /// <summary>Base64 decode plus gzip inflate of <c>race_scenario</c> blobs.</summary>
    public static TimeSpan ScenarioDecode { get; private set; }

    /// <summary>Byte-level parse of the inflated scenario buffer.</summary>
    public static TimeSpan ScenarioParse { get; private set; }

    /// <summary><see cref="TeamTrialResult"/> construction outside scenario decode and byte parse.</summary>
    public static TimeSpan Model { get; private set; }

    /// <summary>Dedupe key and file-name bookkeeping around the import call.</summary>
    public static TimeSpan Bookkeeping { get; private set; }

    public static void Reset()
    {
        JsonScan = TimeSpan.Zero;
        JsonBind = TimeSpan.Zero;
        ScenarioDecode = TimeSpan.Zero;
        ScenarioParse = TimeSpan.Zero;
        Model = TimeSpan.Zero;
        Bookkeeping = TimeSpan.Zero;
    }

    internal readonly struct ScenarioMark
    {
        public TimeSpan Decode { get; init; }
        public TimeSpan Parse { get; init; }
    }

    internal static ScenarioMark MarkScenario() => new()
    {
        Decode = ScenarioDecode,
        Parse = ScenarioParse,
    };

    internal static TimeSpan ScenarioSince(ScenarioMark mark) =>
        (ScenarioDecode - mark.Decode) + (ScenarioParse - mark.Parse);

    internal static void AddJsonScan(TimeSpan time) => JsonScan += time;

    internal static void AddJsonBind(TimeSpan time)
    {
        if (time > TimeSpan.Zero)
        {
            JsonBind += time;
        }
    }

    internal static void AddScenarioDecode(TimeSpan time) => ScenarioDecode += time;

    internal static void AddScenarioParse(TimeSpan time) => ScenarioParse += time;

    internal static void AddModel(TimeSpan time)
    {
        if (time > TimeSpan.Zero)
        {
            Model += time;
        }
    }

    public static void AddBookkeeping(TimeSpan time) => Bookkeeping += time;
}
