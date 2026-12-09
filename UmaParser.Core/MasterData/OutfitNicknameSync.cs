using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UmaParser.MasterData;

/// <summary>One alternate card ExportFallback knows about. Originals (id ending in 01) are not listed.</summary>
internal readonly record struct OutfitNicknameCard(int CardId, string ShortName, string CardName, string OutfitTitle);

/// <summary>Counts from a nickname-file rewrite.</summary>
internal readonly record struct OutfitNicknameSyncResult(string Source, int CustomKept, int Placeholders, int Added)
{
    public int Total => CustomKept + Placeholders;
}

/// <summary>
/// Rewrites <c>OutfitNicknames.cs</c>. Values other than <c>Alt N</c> stay.
/// Comments are refreshed from master data, new alternate cards get an <c>Alt N</c> placeholder, and the file is sorted by card id.
/// </summary>
internal static class OutfitNicknameSync
{
    private static readonly Regex EntryPattern = new(
        @"^\s*\[(?<id>\d+)\]\s*=\s*""(?<value>(?:\\.|[^""\\])*)""\s*,?\s*(?://(?<comment>.*))?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex PlaceholderPattern = new(
        @"^Alt \d+$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool IsOriginal(int cardId) => cardId > 0 && cardId % 100 == 1;

    public static bool IsPlaceholder(string value) =>
        PlaceholderPattern.IsMatch(value.Trim());

    public static string Placeholder(int cardId) => $"Alt {cardId % 100}";

    public static string CommentFor(OutfitNicknameCard card)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(card.ShortName))
        {
            parts.Add(Collapse(card.ShortName));
        }

        parts.Add((card.CardId % 100).ToString("00", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(card.CardName))
        {
            parts.Add(Collapse(card.CardName));
        }

        if (!string.IsNullOrWhiteSpace(card.OutfitTitle))
        {
            parts.Add(Collapse(card.OutfitTitle));
        }

        return string.Join(" · ", parts);
    }

    public static OutfitNicknameSyncResult Merge(string? existingSource, IReadOnlyList<OutfitNicknameCard> cards)
    {
        Dictionary<int, ParsedEntry> parsed = Parse(existingSource);
        var entries = new SortedDictionary<int, ParsedEntry>();
        foreach ((int cardId, ParsedEntry entry) in parsed)
        {
            if (IsOriginal(cardId))
            {
                continue;
            }

            string value = IsCustom(entry.Value) ? entry.Value.Trim() : Placeholder(cardId);
            entries[cardId] = entry with { Value = value };
        }

        int added = 0;
        foreach (OutfitNicknameCard card in cards)
        {
            if (card.CardId <= 0 || IsOriginal(card.CardId))
            {
                continue;
            }

            string comment = CommentFor(card);
            if (entries.TryGetValue(card.CardId, out ParsedEntry existing) && IsCustom(existing.Value))
            {
                entries[card.CardId] = existing with { Comment = comment };
                continue;
            }

            if (!entries.ContainsKey(card.CardId))
            {
                added++;
            }

            entries[card.CardId] = new ParsedEntry(Placeholder(card.CardId), comment);
        }

        int custom = entries.Values.Count(entry => IsCustom(entry.Value));
        int placeholders = entries.Count - custom;
        return new OutfitNicknameSyncResult(Render(entries), custom, placeholders, added);
    }

    public static OutfitNicknameSyncResult UpdateFile(string path, IReadOnlyList<OutfitNicknameCard> cards)
    {
        string existing = File.Exists(path) ? File.ReadAllText(path) : "";
        OutfitNicknameSyncResult result = Merge(existing, cards);
        File.WriteAllText(path, result.Source, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return result;
    }

    private static bool IsCustom(string value) =>
        !string.IsNullOrWhiteSpace(value) && !IsPlaceholder(value);

    private static Dictionary<int, ParsedEntry> Parse(string? source)
    {
        var entries = new Dictionary<int, ParsedEntry>();
        if (string.IsNullOrEmpty(source))
        {
            return entries;
        }

        int lineNumber = 0;
        foreach (string line in source.Split('\n'))
        {
            lineNumber++;
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || !trimmed.StartsWith('['))
            {
                continue;
            }

            Match match = EntryPattern.Match(trimmed);
            if (!match.Success || !int.TryParse(match.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int cardId))
            {
                throw new InvalidDataException($"Could not parse outfit nickname line {lineNumber}: {trimmed}");
            }

            entries[cardId] = new ParsedEntry(Unescape(match.Groups["value"].Value), match.Groups["comment"].Value.Trim());
        }

        return entries;
    }

    private static string Render(SortedDictionary<int, ParsedEntry> entries)
    {
        var text = new StringBuilder();
        text.AppendLine("namespace UmaParser.MasterData;");
        text.AppendLine();
        text.AppendLine("/// <summary>");
        text.AppendLine("/// Hand-edited nicknames for alternate outfit cards. Original cards (id ending in 01) are not listed.");
        text.AppendLine("/// Each line is a card id, a nickname, and a comment: short name, variant, card name, outfit title.");
        text.AppendLine("/// Alt N is a placeholder (N is the variant with no leading zero). ExportFallback keeps every");
        text.AppendLine("/// other value, refreshes the comments from master data, adds placeholders for new alternate cards,");
        text.AppendLine("/// and sorts by card id.");
        text.AppendLine("/// </summary>");
        text.AppendLine("internal static class OutfitNicknames");
        text.AppendLine("{");
        text.AppendLine("    internal static readonly Dictionary<int, string> ByCardId = new()");
        text.AppendLine("    {");
        foreach ((int cardId, ParsedEntry entry) in entries)
        {
            text.Append("        [");
            text.Append(cardId.ToString(CultureInfo.InvariantCulture));
            text.Append("] = ");
            text.Append(ToLiteral(entry.Value));
            text.Append(',');
            if (!string.IsNullOrWhiteSpace(entry.Comment))
            {
                text.Append(" // ");
                text.Append(entry.Comment.Trim());
            }

            text.AppendLine();
        }

        text.AppendLine("    };");
        text.AppendLine("}");
        return text.ToString();
    }

    private static string ToLiteral(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private static string Unescape(string value)
    {
        var text = new StringBuilder(value.Length);
        for (int index = 0; index < value.Length; index++)
        {
            if (value[index] != '\\' || index + 1 >= value.Length)
            {
                text.Append(value[index]);
                continue;
            }

            index++;
            text.Append(value[index] switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => value[index],
            });
        }

        return text.ToString();
    }

    private static string Collapse(string value) =>
        value.Replace("\r\n", " ", StringComparison.Ordinal)
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();

    private readonly record struct ParsedEntry(string Value, string Comment);
}
