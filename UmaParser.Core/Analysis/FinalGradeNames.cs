namespace UmaParser.Analysis;

/// <summary>
/// Letter for the race-horse <c>final_grade</c> integer.
/// This is a best guess: 1 is G, 17 is SS, 19 is UG, then ten steps per letter through US9.
/// A CM capture with rank 17 and rank score 18333 sits in the SS band, and rank 22 with 20802 sits in UG3.
/// Values outside that table are returned as <c>Grade N</c>.
/// </summary>
public static class FinalGradeNames
{
    private static readonly string[] Base =
    [
        "G", "G+", "F", "F+", "E", "E+", "D", "D+", "C", "C+",
        "B", "B+", "A", "A+", "S", "S+", "SS", "SS+",
    ];

    private static readonly string[] Extended = ["UG", "UF", "UE", "UD", "UC", "UB", "UA", "US"];

    public static string Format(int grade)
    {
        if (grade >= 1 && grade <= Base.Length)
        {
            return Base[grade - 1];
        }

        int offset = grade - (Base.Length + 1);
        if (offset >= 0)
        {
            int group = offset / 10;
            int step = offset % 10;
            if (group >= 0 && group < Extended.Length)
            {
                return step == 0 ? Extended[group] : Extended[group] + step.ToString();
            }
        }

        return $"Grade {grade}";
    }
}
