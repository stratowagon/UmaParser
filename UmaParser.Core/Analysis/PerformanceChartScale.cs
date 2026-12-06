namespace UmaParser.Analysis;

/// <summary>
/// Horizontal scale for the Performance chart. The WPF sheet and the web shell both
/// draw ticks, bars, and the lineup line from this, so a score lands on the same tick.
/// </summary>
public readonly record struct PerformanceChartScale(double Min, double Max, double Step)
{
    public double Span
    {
        get
        {
            double span = Max - Min;
            return span <= 0 ? 1 : span;
        }
    }

    /// <summary>0 at <see cref="Min"/>, 1 at <see cref="Max"/>.</summary>
    public double Fraction(double value) => (value - Min) / Span;

    public static PerformanceChartScale For(PerformanceChart chart)
    {
        double dataMin = 0;
        double dataMax = chart.TeamAverage;
        foreach (PerformanceUmaRow row in chart.Rows)
        {
            dataMin = Math.Min(dataMin, row.Min);
            dataMax = Math.Max(dataMax, Math.Max(row.Max, Math.Max(row.P90, row.Average)));
            double positive = 0;
            double negative = 0;
            foreach (PerformanceSegment segment in row.Segments)
            {
                if (segment.Average >= 0)
                {
                    positive += segment.Average;
                }
                else
                {
                    negative += segment.Average;
                }
            }

            dataMax = Math.Max(dataMax, positive);
            dataMin = Math.Min(dataMin, negative);
        }

        if (dataMax <= dataMin)
        {
            dataMax = dataMin + 1000;
        }

        double step = NiceStep((dataMax - dataMin) / 4.0);
        double min = Math.Floor(dataMin / step) * step;
        double max = Math.Ceiling(dataMax / step) * step;
        if (max <= min)
        {
            max = min + step;
        }

        if (dataMax > max - step * 0.08)
        {
            max += step;
        }

        return new PerformanceChartScale(min, max, step);
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 1;
        }

        double exp = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double fraction = raw / exp;
        double nice = fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 5 ? 5 : 10;
        return nice * exp;
    }
}
