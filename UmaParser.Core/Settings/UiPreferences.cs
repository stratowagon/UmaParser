using System.Text.Json;
using UmaParser.Analysis;
using UmaParser.Json;
using UmaParser.MasterData;
using UmaParser.Presentation;

namespace UmaParser.Settings;

/// <summary>
/// The preference fields both shells keep. The desktop app stores them in settings.json.
/// The browser stores the same JSON in localStorage. Window placement and the master.mdb
/// path stay on the desktop file and are not part of this object.
/// </summary>
public sealed class UiPreferences
{
    public string? ColorMode { get; set; }

    /// <summary>Average, Median, Max, P75, or P90. Null or unknown means Average.</summary>
    public string? PerformanceSort { get; set; }

    /// <summary>Null or true means ascending. False means descending.</summary>
    public bool? PerformanceSortAscending { get; set; }

    /// <summary>
    /// Performance tab "Only show current team". Null or false shows every loaded row.
    /// The name box is not stored.
    /// </summary>
    public bool? PerformanceOnlyCurrentTeam { get; set; }

    public int? PerformanceSampleSoftThreshold { get; set; }

    public int? PerformanceSampleHardThreshold { get; set; }

    public GridColumnPreferencesStore? GridColumns { get; set; }

    public PerformanceSortKey SortKey => PerformanceSortSetting.Parse(PerformanceSort);

    public bool SortAscending => PerformanceSortSetting.AscendingOrDefault(PerformanceSortAscending);

    /// <summary>Null or false shows every Performance row. True keeps the newest file's roster.</summary>
    public bool OnlyCurrentTeam => PerformanceOnlyCurrentTeam == true;

    public PerformanceSampleThresholds SampleThresholds =>
        PerformanceSampleThresholds.FromSaved(PerformanceSampleSoftThreshold, PerformanceSampleHardThreshold);

    public GridColumnGridPreferences ColumnsFor(string gridKey)
    {
        GameMasterSettings settings = ToSettings();
        return gridKey switch
        {
            GridKeys.Analysis => SavedGridColumns.ForAnalysis(settings),
            GridKeys.Skills => SavedGridColumns.ForSkills(settings),
            GridKeys.Tracks => SavedGridColumns.ForTracks(settings),
            _ => new GridColumnGridPreferences(),
        };
    }

    public string ToJson() => JsonSerializer.Serialize(this, UmaJsonContext.Default.UiPreferences);

    public static UiPreferences Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new UiPreferences();
        }

        try
        {
            UiPreferences? prefs = JsonSerializer.Deserialize(json, UmaJsonContext.Default.UiPreferences);
            if (prefs == null)
            {
                return new UiPreferences();
            }

            prefs.GridColumns = Normalize(prefs.GridColumns);
            return prefs;
        }
        catch (JsonException)
        {
            return new UiPreferences();
        }
    }

    internal GameMasterSettings ToSettings() => new()
    {
        ColorMode = ColorMode,
        PerformanceSort = PerformanceSort,
        PerformanceSortAscending = PerformanceSortAscending,
        PerformanceOnlyCurrentTeam = PerformanceOnlyCurrentTeam,
        PerformanceSampleSoftThreshold = PerformanceSampleSoftThreshold,
        PerformanceSampleHardThreshold = PerformanceSampleHardThreshold,
        GridColumns = GridColumns,
    };

    private static GridColumnPreferencesStore? Normalize(GridColumnPreferencesStore? store)
    {
        if (store == null)
        {
            return null;
        }

        var copy = new GridColumnPreferencesStore();
        foreach (KeyValuePair<string, GridColumnGridPreferences> pair in store.Grids)
        {
            if (pair.Value == null)
            {
                continue;
            }

            copy.Grids[pair.Key] = new GridColumnGridPreferences
            {
                Order = pair.Value.Order ?? new List<string>(),
                Hidden = pair.Value.Hidden ?? new List<string>(),
            };
        }

        return copy;
    }
}
