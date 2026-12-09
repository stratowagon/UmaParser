using System.Text.Json;
using UmaParser.Analysis;
using UmaParser.MasterData;
using UmaParser.Presentation;
using UmaParser.Settings;
using Xunit;

namespace UmaParser.Core.Tests.Settings;

public sealed class UiPreferencesTests
{
    [Fact]
    public void A_desktop_settings_file_round_trips_through_the_browser_preferences()
    {
        var settings = new GameMasterSettings
        {
            CustomMasterDbPath = "D:/games/master.mdb",
            WindowX = 15,
            ColorMode = "Dark",
            PerformanceSort = "P90",
            PerformanceSortAscending = false,
            PerformanceSampleSoftThreshold = 30,
            PerformanceSampleHardThreshold = 12,
        };
        settings.SetGridColumnPreferences(GridKeys.Skills, new GridColumnGridPreferences
        {
            Order =
            [
                GridColumnIds.Skills.Activations,
                GridColumnIds.Skills.PtsRace,
                GridColumnIds.Skills.PerRacePct,
                GridColumnIds.Skills.ProcsPerRacePct,
                GridColumnIds.Skills.WitDelta,
            ],
            Hidden = [GridColumnIds.Skills.WitDelta],
        });

        UiPreferences prefs = UiPreferences.Parse(JsonSerializer.Serialize(settings));

        Assert.Equal("Dark", prefs.ColorMode);
        Assert.Equal(PerformanceSortKey.P90, prefs.SortKey);
        Assert.False(prefs.SortAscending);
        Assert.Equal(30, prefs.SampleThresholds.Soft);
        Assert.Equal(12, prefs.SampleThresholds.Hard);
        GridColumnGridPreferences skills = prefs.ColumnsFor(GridKeys.Skills);
        Assert.Equal(GridColumnIds.Skills.Activations, skills.Order[0]);
        Assert.Contains(GridColumnIds.Skills.WitDelta, skills.Hidden);

        UiPreferences again = UiPreferences.Parse(prefs.ToJson());
        Assert.Equal("P90", again.PerformanceSort);
        Assert.False(again.PerformanceSortAscending);
        Assert.Equal(GridColumnIds.Skills.Activations, again.ColumnsFor(GridKeys.Skills).Order[0]);
    }

    [Fact]
    public void Broken_json_keeps_the_defaults()
    {
        UiPreferences prefs = UiPreferences.Parse("{not json");

        Assert.Equal(PerformanceSortKey.Average, prefs.SortKey);
        Assert.True(prefs.SortAscending);
        Assert.Equal(PerformanceSampleThresholds.Default, prefs.SampleThresholds);
        Assert.False(prefs.OnlyCurrentTeam);
    }

    [Fact]
    public void The_current_team_checkbox_round_trips_and_defaults_off()
    {
        UiPreferences missing = UiPreferences.Parse("{\"ColorMode\":\"Dark\",\"PerformanceSort\":\"P90\"}");
        Assert.False(missing.OnlyCurrentTeam);
        Assert.Equal(PerformanceSortKey.P90, missing.SortKey);

        var prefs = new UiPreferences { PerformanceOnlyCurrentTeam = true, PerformanceSort = "Max" };
        UiPreferences again = UiPreferences.Parse(prefs.ToJson());
        Assert.True(again.OnlyCurrentTeam);
        Assert.Equal("Max", again.PerformanceSort);

        prefs.PerformanceOnlyCurrentTeam = false;
        Assert.False(UiPreferences.Parse(prefs.ToJson()).OnlyCurrentTeam);
        Assert.Equal("Max", UiPreferences.Parse(prefs.ToJson()).PerformanceSort);
    }

    [Fact]
    public void The_column_editor_reorders_and_hides_without_changing_the_sort()
    {
        var prefs = new UiPreferences { PerformanceSort = "Median", PerformanceSortAscending = false };
        var context = new GridColumnContext { IsTeamTrial = true, HasSkillLotMetadata = true };
        ColumnOptionsEditor editor = ColumnOptionsEditor.Load(prefs, context);
        editor.SelectGrid(GridKeys.Tracks);

        int races = IndexOf(editor, GridColumnIds.Tracks.Races);
        editor.SelectColumn(races);
        Assert.True(editor.TryMoveSelected(-1));
        int survival = IndexOf(editor, GridColumnIds.Tracks.Survival);
        Assert.True(editor.TrySetVisible(survival, false));
        editor.WriteColumnsTo(prefs);

        Assert.Equal("Median", prefs.PerformanceSort);
        Assert.False(prefs.SortAscending);
        GridColumnGridPreferences tracks = prefs.ColumnsFor(GridKeys.Tracks);
        Assert.Equal(GridColumnIds.Tracks.Races, tracks.Order[0]);
        Assert.Contains(GridColumnIds.Tracks.Survival, tracks.Hidden);
    }

    private static int IndexOf(ColumnOptionsEditor editor, string id)
    {
        IReadOnlyList<ColumnOptionRow> rows = editor.Rows;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Id == id)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"Column {id} was not in the editor.");
    }
}
