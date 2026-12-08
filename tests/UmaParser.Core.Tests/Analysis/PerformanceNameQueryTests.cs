using UmaParser.Analysis;
using Xunit;

namespace UmaParser.Core.Tests.Analysis;

public sealed class PerformanceNameQueryTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("|")]
    [InlineData("&")]
    [InlineData("\"")]
    [InlineData("\"\"")]
    public void Blank_or_only_broken_syntax_matches_every_name(string? query)
    {
        PerformanceNameQuery parsed = PerformanceNameQuery.Parse(query);

        Assert.False(parsed.IsActive);
        Assert.True(parsed.Matches("Air Groove"));
        Assert.True(parsed.Matches(null));
    }

    [Fact]
    public void Spaces_and_ampersand_mean_and_and_pipe_means_or()
    {
        Assert.Equal(
            ["Air Groove", "Special Week", "Week Special"],
            Matching("groove|spe week"));
        Assert.Equal(["Special Week", "Week Special"], Matching("spe week"));
        Assert.Equal(["Special Week", "Week Special"], Matching("spe&week"));
        Assert.Equal(["Special Week", "Week Special"], Matching("spe & week"));
        Assert.Equal(["Air Groove", "Silence Suzuka"], Matching("groove | suzuka"));
        Assert.DoesNotContain("Spe-chan #2", Matching("groove|spe week"));
    }

    [Fact]
    public void Quotes_match_a_phrase_and_ignore_case()
    {
        Assert.Equal(["Special Week"], Matching("\"special week\""));
        Assert.Equal(["Special Week"], Matching("\"SPECIAL WEEK\""));
        Assert.Equal(["Week Special"], Matching("\"week special\""));
        Assert.Equal(["Air Groove", "Special Week"], Matching("groove | \"special week\""));
    }

    [Fact]
    public void A_leading_minus_excludes_that_word_or_phrase()
    {
        Assert.Equal(["Air Groove", "Silence Suzuka", "Spe-chan #2"], Matching("-week"));
        Assert.Equal(["Special Week", "Week Special"], Matching("-suzuka week"));
        Assert.Equal(["Air Groove", "Week Special", "Silence Suzuka", "Spe-chan #2"], Matching("-\"special week\""));
        Assert.Equal(["Air Groove", "Spe-chan #2"], Matching("-week -suzuka"));
        Assert.Equal(["Air Groove", "Silence Suzuka", "Spe-chan #2"], Matching("-week|groove"));
    }

    [Fact]
    public void An_unclosed_quote_or_a_dangling_operator_stays_a_search()
    {
        Assert.Equal(["Special Week"], Matching("\"special week"));
        Assert.Equal(["Air Groove"], Matching("groove|"));
        Assert.Equal(["Air Groove"], Matching("|groove"));
        Assert.Equal(["Air Groove", "Silence Suzuka"], Matching("groove||suzuka"));
        Assert.Equal(["Special Week", "Week Special", "Spe-chan #2"], Matching("spe&"));
        Assert.Equal(["Spe-chan #2"], Matching("\"spe-chan"));
        Assert.Equal(["Spe-chan #2"], Matching("-"));

        foreach (string query in new[] { "\"", "spe|", "|spe", "a||b", "spe & | week", "\"spe week", "---", "&spe" })
        {
            PerformanceNameQuery parsed = PerformanceNameQuery.Parse(query);
            _ = parsed.IsActive;
            _ = parsed.Matches("Air Groove");
            _ = parsed.Matches("");
            _ = parsed.Matches(null);
        }
    }

    [Fact]
    public void The_chart_filter_uses_the_query_on_the_display_label()
    {
        PerformanceChart chart = new()
        {
            Available = true,
            TrialCount = 2,
            TeamAverage = 1,
            Rows = Names.Select((name, index) => Row(name, index)).ToArray(),
        };

        PerformanceChartSelection selection = PerformanceChartFilter.Apply(chart, "groove|spe week", onlyCurrentTeam: false);

        Assert.Equal(["Air Groove", "Special Week", "Week Special"], selection.Chart.Rows.Select(row => row.Name));
        Assert.Equal(PerformanceChartFilter.FormatShown(3, Names.Length), selection.CountHint);
        Assert.Empty(PerformanceChartFilter.Apply(chart, "\"week special\" -week", false).Chart.Rows);
    }

    private static readonly string[] Names = ["Air Groove", "Special Week", "Week Special", "Silence Suzuka", "Spe-chan #2"];

    private static IReadOnlyList<string> Matching(string query)
    {
        PerformanceNameQuery parsed = PerformanceNameQuery.Parse(query);
        return Names.Where(parsed.Matches).ToArray();
    }

    private static PerformanceUmaRow Row(string name, int index) => new()
    {
        TrainedCharaId = index,
        RosterIndex = index,
        ShortName = "Catalog",
        Name = name,
        RankScore = 0,
        Distance = "Mile",
        Style = "Pace",
        Subtitle = "Mile · Pace · 2 races",
        TrialCount = 2,
        InCurrentLineup = true,
        Segments = [],
        Average = 1,
        Median = 1,
        Min = 1,
        Max = 1,
        P25 = 1,
        P75 = 1,
        P90 = 1,
        SkillAverage = 0,
        Tooltip = name,
    };
}
