using System.Globalization;

namespace UmaParser.Analysis;

/// <summary>
/// Name and current-team filters for the Performance chart. Both shells call
/// <see cref="Apply"/> and draw <see cref="PerformanceChartSelection.Chart"/>.
/// A row has to pass every active filter. The name query is
/// <see cref="PerformanceNameQuery"/>, matched against <see cref="PerformanceUmaRow.Name"/>,
/// the label the row shows, so a later nickname or build tag is included when that label gains one.
/// The lineup average on the chart is left as it was.
/// </summary>
public static class PerformanceChartFilter
{
    public const string NoMatchMessage = "No umas match this filter.";

    public static PerformanceChartSelection Apply(PerformanceChart chart, string? nameQuery, bool onlyCurrentTeam)
    {
        if (!chart.Available)
        {
            return new PerformanceChartSelection
            {
                Chart = chart,
                TotalCount = 0,
                ShownCount = 0,
                IsFiltered = false,
                CountHint = "",
                EmptyMessage = chart.EmptyMessage,
            };
        }

        PerformanceNameQuery name = PerformanceNameQuery.Parse(nameQuery);
        if (!name.IsActive && !onlyCurrentTeam)
        {
            return new PerformanceChartSelection
            {
                Chart = chart,
                TotalCount = chart.Rows.Count,
                ShownCount = chart.Rows.Count,
                IsFiltered = false,
                CountHint = "",
                EmptyMessage = "",
            };
        }

        var shown = new List<PerformanceUmaRow>(chart.Rows.Count);
        foreach (PerformanceUmaRow row in chart.Rows)
        {
            if (onlyCurrentTeam && !row.InCurrentLineup)
            {
                continue;
            }

            if (!name.Matches(row.Name))
            {
                continue;
            }

            shown.Add(row);
        }

        return new PerformanceChartSelection
        {
            Chart = chart.WithRows(shown),
            TotalCount = chart.Rows.Count,
            ShownCount = shown.Count,
            IsFiltered = true,
            CountHint = FormatShown(shown.Count, chart.Rows.Count),
            EmptyMessage = shown.Count == 0 ? NoMatchMessage : "",
        };
    }

    public static string FormatShown(int shown, int total)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        return shown.ToString(culture) + " of " + total.ToString(culture) + " shown";
    }
}

/// <summary>The Performance rows that passed <see cref="PerformanceChartFilter.Apply"/>.</summary>
public sealed class PerformanceChartSelection
{
    public required PerformanceChart Chart { get; init; }
    public required int TotalCount { get; init; }
    public required int ShownCount { get; init; }
    public required bool IsFiltered { get; init; }

    /// <summary><c>n of m shown</c> while a filter is on. Empty when every loaded row is shown.</summary>
    public required string CountHint { get; init; }

    /// <summary>Friendly text when a filter hides every row. Empty when at least one row is shown.</summary>
    public required string EmptyMessage { get; init; }
}
