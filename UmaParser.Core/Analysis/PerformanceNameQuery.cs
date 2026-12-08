namespace UmaParser.Analysis;

/// <summary>
/// Case-insensitive name query for the Performance chart. It matches
/// <see cref="PerformanceUmaRow.Name"/>, the label the row shows.
/// Spaces and <c>&amp;</c> mean and. <c>|</c> means or and binds more loosely,
/// so <c>groove|spe week</c> is groove, or both spe and week. Double quotes
/// match a phrase, spaces included. A leading <c>-</c> on a word or phrase excludes it.
/// An unclosed quote uses the rest of the text as a phrase. A <c>|</c> or <c>&amp;</c>
/// with nothing on one side is skipped. Parsing does not throw.
/// </summary>
public sealed class PerformanceNameQuery
{
    public const string Placeholder = "name | \"phrase\"";

    public const string SyntaxHint =
        "Space and & mean and. | means or, with lower precedence: groove|spe week is groove, or both spe and week. Quotes match a phrase. -word excludes.";

    private static readonly PerformanceNameQuery Inactive = new([]);

    private readonly Factor[][] _clauses;

    private PerformanceNameQuery(Factor[][] clauses)
    {
        _clauses = clauses;
    }

    public bool IsActive => _clauses.Length > 0;

    public static PerformanceNameQuery Parse(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Inactive;
        }

        string text = query.Trim();
        var clauses = new List<Factor[]>();
        var current = new List<Factor>();
        for (int i = 0; i < text.Length;)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            if (text[i] is '&' or '|')
            {
                bool or = text[i] == '|';
                bool hasTerm = HasTermAfter(text, i + 1);
                if (or && current.Count > 0 && hasTerm)
                {
                    clauses.Add(current.ToArray());
                    current = new List<Factor>();
                }

                i++;
                continue;
            }

            bool negated = false;
            if (text[i] == '-' && i + 1 < text.Length && (text[i + 1] == '"' || !IsSeparator(text[i + 1])))
            {
                negated = true;
                i++;
            }

            if (i >= text.Length)
            {
                break;
            }

            if (text[i] == '"')
            {
                int close = text.IndexOf('"', i + 1);
                if (close < 0)
                {
                    Add(current, text[(i + 1)..], negated);
                    break;
                }

                Add(current, text.Substring(i + 1, close - i - 1), negated);
                i = close + 1;
                continue;
            }

            int start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('|' or '&' or '"'))
            {
                i++;
            }

            Add(current, text.Substring(start, i - start), negated);
        }

        if (current.Count > 0)
        {
            clauses.Add(current.ToArray());
        }

        return clauses.Count == 0 ? Inactive : new PerformanceNameQuery(clauses.ToArray());
    }

    /// <summary>True when the query is blank, or <paramref name="displayName"/> passes it.</summary>
    public bool Matches(string? displayName)
    {
        if (!IsActive)
        {
            return true;
        }

        if (string.IsNullOrEmpty(displayName))
        {
            return false;
        }

        foreach (Factor[] clause in _clauses)
        {
            if (ClauseMatches(displayName, clause))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ClauseMatches(string displayName, Factor[] clause)
    {
        foreach (Factor factor in clause)
        {
            bool found = displayName.Contains(factor.Text, StringComparison.OrdinalIgnoreCase);
            if (factor.Negated == found)
            {
                return false;
            }
        }

        return true;
    }

    private static void Add(List<Factor> clause, string text, bool negated)
    {
        if (text.Length > 0)
        {
            clause.Add(new Factor(text, negated));
        }
    }

    private static bool HasTermAfter(string text, int index)
    {
        for (int i = index; i < text.Length; i++)
        {
            if (!char.IsWhiteSpace(text[i]) && text[i] is not ('&' or '|'))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSeparator(char value) =>
        char.IsWhiteSpace(value) || value is '|' or '&' or '"';

    private readonly record struct Factor(string Text, bool Negated);
}
