using UmaParser.Analysis;
using Xunit;

namespace UmaParser.Core.Tests.Analysis;

public sealed class PerformanceChartScaleTests
{
    [Fact]
    public void Scale_uses_a_nice_step_that_covers_the_highest_score()
    {
        var chart = new PerformanceChart
        {
            Available = true,
            TeamAverage = 10_000,
            Rows = [Row(8_000, 12_000, 10_000, 11_000, positive: 10_000)],
        };

        PerformanceChartScale scale = PerformanceChartScale.For(chart);

        Assert.Equal(0, scale.Min);
        Assert.Equal(15_000, scale.Max);
        Assert.Equal(5_000, scale.Step);
        Assert.Equal(0, scale.Fraction(0), 6);
        Assert.Equal(1, scale.Fraction(15_000), 6);
    }

    [Fact]
    public void A_negative_segment_extends_the_axis_below_zero()
    {
        var chart = new PerformanceChart
        {
            Available = true,
            TeamAverage = 1_000,
            Rows = [Row(-2_000, 1_000, 1_000, 1_000, positive: 1_000, negative: -2_000)],
        };

        PerformanceChartScale scale = PerformanceChartScale.For(chart);

        Assert.Equal(-2_000, scale.Min);
        Assert.Equal(2_000, scale.Max);
        Assert.Equal(1_000, scale.Step);
    }

    [Fact]
    public void Scale_ignores_a_lineup_average_above_the_visible_rows()
    {
        var chart = new PerformanceChart
        {
            Available = true,
            TeamAverage = 40_000,
            Rows = [Row(6_000, 8_000, 7_000, 7_500, positive: 7_000)],
        };

        PerformanceChartScale scale = PerformanceChartScale.For(chart);

        Assert.Equal(0, scale.Min);
        Assert.Equal(10_000, scale.Max);
        Assert.Equal(2_000, scale.Step);
    }

    private static PerformanceUmaRow Row(
        double min,
        double max,
        double average,
        double p90,
        double positive,
        double negative = 0)
    {
        var segments = new List<PerformanceSegment>
        {
            new()
            {
                Source = PerformanceScoreSource.FinishAndMargin,
                Label = "Finish",
                Average = positive,
            },
        };
        if (negative < 0)
        {
            segments.Add(new PerformanceSegment
            {
                Source = PerformanceScoreSource.StyleAndExtras,
                Label = "Style",
                Average = negative,
            });
        }

        return new PerformanceUmaRow
        {
            TrainedCharaId = 1,
            RosterIndex = 0,
            ShortName = "Uma",
            Name = "Uma",
            RankScore = 0,
            Distance = "Sprint",
            Style = "Front",
            Subtitle = "Sprint · Front · 1 race",
            TrialCount = 1,
            InCurrentLineup = true,
            Segments = segments,
            Average = average,
            Median = average,
            Min = min,
            Max = max,
            P25 = min,
            P75 = max,
            P90 = p90,
            SkillAverage = 0,
            Tooltip = "",
        };
    }
}
