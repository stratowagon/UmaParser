using UmaParser.Analysis;
using UmaParser.Core.Tests.TestSupport;
using Xunit;

namespace UmaParser.Core.Tests.Analysis;

public sealed class PerformanceChartFilterTests
{
    [Fact]
    public void No_filter_returns_the_same_chart_and_no_count()
    {
        PerformanceChart chart = Chart(
            Row("Spe-chan #1", "Special Week", current: true, average: 10_000),
            Row("Silence Suzuka", "Silence Suzuka", current: false, average: 12_000));

        PerformanceChartSelection selection = PerformanceChartFilter.Apply(chart, "   ", onlyCurrentTeam: false);

        Assert.Same(chart, selection.Chart);
        Assert.False(selection.IsFiltered);
        Assert.Equal(2, selection.ShownCount);
        Assert.Equal(2, selection.TotalCount);
        Assert.Equal("", selection.CountHint);
        Assert.Equal("", selection.EmptyMessage);
    }

    [Fact]
    public void The_name_filter_matches_the_display_label_not_the_short_name()
    {
        PerformanceChart chart = Chart(
            Row("Spe-chan #2", "Special Week", current: true, average: 9_000),
            Row("Spe-chan #1", "Special Week", current: false, average: 8_000),
            Row("Silence Suzuka", "Silence Suzuka", current: true, average: 11_000, subtitle: "Sprint · Special · 4 races"));

        PerformanceChartSelection builds = PerformanceChartFilter.Apply(chart, "spe-CHAN", onlyCurrentTeam: false);

        Assert.Equal(2, builds.ShownCount);
        Assert.Equal(["Spe-chan #2", "Spe-chan #1"], builds.Chart.Rows.Select(row => row.Name));
        Assert.Equal(PerformanceChartFilter.FormatShown(2, 3), builds.CountHint);
        Assert.Equal(chart.TeamAverage, builds.Chart.TeamAverage);
        Assert.Equal(chart.TrialCount, builds.Chart.TrialCount);

        PerformanceChartSelection tag = PerformanceChartFilter.Apply(chart, " #2", onlyCurrentTeam: false);
        PerformanceUmaRow secondBuild = Assert.Single(tag.Chart.Rows);
        Assert.Equal("Spe-chan #2", secondBuild.Name);

        PerformanceChartSelection shortNameOnly = PerformanceChartFilter.Apply(chart, "special week", onlyCurrentTeam: false);
        Assert.Empty(shortNameOnly.Chart.Rows);
        Assert.Equal(PerformanceChartFilter.NoMatchMessage, shortNameOnly.EmptyMessage);
        Assert.Equal(PerformanceChartFilter.FormatShown(0, 3), shortNameOnly.CountHint);
        Assert.True(shortNameOnly.Chart.Available);

        PerformanceChartSelection subtitle = PerformanceChartFilter.Apply(chart, "sprint", onlyCurrentTeam: false);
        Assert.Empty(subtitle.Chart.Rows);
    }

    [Fact]
    public void Summer_and_build_number_queries_match_the_outfit_labels()
    {
        PerformanceChart summerChart = PerformanceChartEngine.Build(TrialSets.Build("TT-K0"));
        PerformanceChartSelection summer = PerformanceChartFilter.Apply(summerChart, "summer", onlyCurrentTeam: false);

        Assert.NotEmpty(summer.Chart.Rows);
        Assert.All(summer.Chart.Rows, row => Assert.Contains("summer", row.Name, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(summer.Chart.Rows, row => row.Name == "Special Week (Summer)");
        Assert.Equal(
            summerChart.Rows.Where(row => row.Name.Contains("summer", StringComparison.OrdinalIgnoreCase)).Select(row => row.TrainedCharaId),
            summer.Chart.Rows.Select(row => row.TrainedCharaId));

        PerformanceChart builds = PerformanceChartEngine.Build(TrialSets.Build("TT-Mismatch"));
        PerformanceChartSelection numbered = PerformanceChartFilter.Apply(builds, "#2", onlyCurrentTeam: false);

        Assert.Contains(numbered.Chart.Rows, row => row.Name == "Air Groove #2");
        Assert.DoesNotContain(numbered.Chart.Rows, row => row.Name == "Air Groove #1");
        Assert.All(numbered.Chart.Rows, row => Assert.Contains("#2", row.Name, StringComparison.Ordinal));
        Assert.Equal(
            builds.Rows.Where(row => row.Name.Contains("#2", StringComparison.Ordinal)).Select(row => row.TrainedCharaId),
            numbered.Chart.Rows.Select(row => row.TrainedCharaId));
    }

    [Fact]
    public void A_rank_suffix_on_the_label_is_part_of_the_match()
    {
        PerformanceUmaRow rated = Row("Special Week [18,317]", "Special Week", current: true, average: 18_317, rank: 18317);
        PerformanceChart chart = Chart(rated);

        Assert.Single(PerformanceChartFilter.Apply(chart, "18,317", false).Chart.Rows);
        Assert.Empty(PerformanceChartFilter.Apply(chart, "18317", false).Chart.Rows);
    }

    [Fact]
    public void Current_team_and_name_combine_and_keep_sort_order()
    {
        PerformanceChart chart = Chart(
            Row("Other", "Other", current: true, average: 4_000),
            Row("Spe-chan #1", "Special Week", current: true, average: 9_000),
            Row("Spe-chan #2", "Special Week", current: false, average: 12_000));

        PerformanceChartSelection team = PerformanceChartFilter.Apply(chart, null, onlyCurrentTeam: true);
        Assert.Equal(["Other", "Spe-chan #1"], team.Chart.Rows.Select(row => row.Name));
        Assert.All(team.Chart.Rows, row => Assert.True(row.InCurrentLineup));
        Assert.Equal(PerformanceChartFilter.FormatShown(2, 3), team.CountHint);

        PerformanceChartSelection both = PerformanceChartFilter.Apply(chart, "spe", onlyCurrentTeam: true);
        PerformanceUmaRow only = Assert.Single(both.Chart.Rows);
        Assert.Equal("Spe-chan #1", only.Name);
        Assert.True(only.InCurrentLineup);
        Assert.Equal(PerformanceChartFilter.FormatShown(1, 3), both.CountHint);
        Assert.Equal("", both.EmptyMessage);
    }

    [Fact]
    public void A_name_filter_rescales_from_the_visible_rows()
    {
        PerformanceChart chart = Chart(
            Row("High", "High", current: true, average: 40_000, min: 40_000, max: 40_000, p90: 40_000),
            Row("Spe-chan #2", "Special Week", current: true, average: 7_000, min: 6_000, max: 8_000, p90: 7_500));
        chart = new PerformanceChart
        {
            Available = chart.Available,
            TrialCount = chart.TrialCount,
            TeamAverage = 40_000,
            Rows = chart.Rows,
        };

        PerformanceChartScale full = PerformanceChartScale.For(chart);
        PerformanceChartSelection selection = PerformanceChartFilter.Apply(chart, "#2", onlyCurrentTeam: false);
        PerformanceChartScale visible = PerformanceChartScale.For(selection.Chart);

        Assert.Equal(50_000, full.Max);
        Assert.Equal(10_000, visible.Max);
        Assert.Equal(0, visible.Min);
        Assert.True(visible.Max < full.Max);
        Assert.Equal(40_000, selection.Chart.TeamAverage);
    }

    [Fact]
    public void An_unavailable_chart_keeps_its_own_empty_message()
    {
        var chart = new PerformanceChart
        {
            Available = false,
            EmptyMessage = PerformanceChartEngine.DropMessage,
        };

        PerformanceChartSelection selection = PerformanceChartFilter.Apply(chart, "spe", onlyCurrentTeam: true);

        Assert.Same(chart, selection.Chart);
        Assert.False(selection.IsFiltered);
        Assert.Equal("", selection.CountHint);
        Assert.Equal(PerformanceChartEngine.DropMessage, selection.EmptyMessage);
    }

    private static PerformanceChart Chart(params PerformanceUmaRow[] rows) => new()
    {
        Available = true,
        TrialCount = 4,
        TeamAverage = 10_000,
        Rows = rows,
    };

    private static PerformanceUmaRow Row(
        string name,
        string shortName,
        bool current,
        double average,
        string subtitle = "Sprint · Front · 2 races",
        int rank = 0,
        double? min = null,
        double? max = null,
        double? p90 = null)
    {
        double low = min ?? average;
        double high = max ?? average;
        double upper = p90 ?? average;
        return new PerformanceUmaRow
        {
            TrainedCharaId = name.GetHashCode(StringComparison.Ordinal),
            RosterIndex = 0,
            ShortName = shortName,
            Name = name,
            RankScore = rank,
            Distance = "Sprint",
            Style = "Front",
            Subtitle = subtitle,
            TrialCount = 2,
            InCurrentLineup = current,
            Segments =
            [
                new PerformanceSegment
                {
                    Source = PerformanceScoreSource.FinishAndMargin,
                    Label = "Finish",
                    Average = average,
                },
            ],
            Average = average,
            Median = average,
            Min = low,
            Max = high,
            P25 = low,
            P75 = high,
            P90 = upper,
            SkillAverage = 0,
            Tooltip = name,
        };
    }
}
