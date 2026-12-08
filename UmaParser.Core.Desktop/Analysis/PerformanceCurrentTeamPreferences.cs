using UmaParser.MasterData;

namespace UmaParser.Analysis;

/// <summary>
/// Reads and writes the Performance "Only show current team" checkbox in the shared settings file.
/// Other keys in that file are left as they were. The name filter is not stored.
/// </summary>
internal static class PerformanceCurrentTeamPreferences
{
    public static bool Load(string? path)
    {
        GameMasterSettings settings = GameMasterSettingsStore.Load(path);
        return settings.PerformanceOnlyCurrentTeam == true;
    }

    public static void Save(string? path, bool onlyCurrentTeam)
    {
        GameMasterSettings settings = GameMasterSettingsStore.Load(path);
        settings.PerformanceOnlyCurrentTeam = onlyCurrentTeam;
        settings.Save(path);
    }
}
