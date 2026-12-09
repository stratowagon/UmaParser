namespace UmaParser.MasterData;

/// <summary>
/// Hand-edited nicknames for alternate outfit cards. Original cards (id ending in 01) are not listed.
/// Each line is a card id, a nickname, and a comment: short name, variant, card name, outfit title.
/// Alt N is a placeholder (N is the variant with no leading zero). ExportFallback keeps every
/// other value, refreshes the comments from master data, adds placeholders for new alternate cards,
/// and sorts by card id.
/// </summary>
internal static class OutfitNicknames
{
    internal static readonly Dictionary<int, string> ByCardId = new()
    {
        [100102] = "summer", // Special Week · 02 · [Hopp'n♪Happy Heart] Special Week · [Hopp'n♪Happy Heart]
        [100103] = "commander", // Special Week · 03 · [Ruler of Japan] Special Week · [Ruler of Japan]
        [100402] = "stage", // Maruzensky · 02
        [100602] = "holiday", // Oguri Cap · 02
        [101303] = "summer", // Mejiro McQueen · 03
        [101502] = "waltz", // T.M. Opera O · 02
        [101602] = "wolf", // Narita Brian · 02
        [101702] = "autumn", // Symboli Rudolf · 02
        [101802] = "moonlight", // Air Groove · 02
        [102302] = "santa", // Biwa Hayahide · 02
        [103002] = "halloween", // Rice Shower · 02
        [103102] = "cafe", // Ines Fujin · 02
        [103402] = "dance", // Inari One · 02
        [104502] = "mummy", // Super Creek · 02
        [104602] = "idol", // Smart Falcon · 02
        [106102] = "sakura", // King Halo · 02
    };
}
