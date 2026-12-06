using UmaParser.Presentation;

namespace UmaParser.Web;

/// <summary>CSS for a Results heat-map cell or a roster-mismatch outlier.</summary>
internal static class ResultsStyle
{
    public static string? For(ResultsCell cell, ColorTheme theme)
    {
        if (cell.Heat is ScoreHeatColor heat)
        {
            ScoreHeatColor text = ScoreHeat.Palette(theme).Text;
            return Paint(heat.R, heat.G, heat.B, text.R, text.G, text.B);
        }

        if (cell.Outlier)
        {
            RgbColor fill = ResultsMarks.Fill(theme);
            RgbColor text = ResultsMarks.Text(theme);
            return Paint(fill.R, fill.G, fill.B, text.R, text.G, text.B);
        }

        return null;
    }

    private static string Paint(byte br, byte bg, byte bb, byte tr, byte tg, byte tb) =>
        $"background:rgb({br},{bg},{bb});color:rgb({tr},{tg},{tb})";
}
