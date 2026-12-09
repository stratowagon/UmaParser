using UmaParser.MasterData;

namespace UmaParser.ObjectModel;

/// <summary>
/// Stable identity for a specific veteran uma (trained character) across multiple races and capture files.
/// 
/// Internal keying prioritizes (OwnerViewerId, TrainedCharaId) when available.
/// This is sufficient to uniquely identify one specific build/variant owned by one trainer.
/// 
/// Display names favor in-game friendly identifiers (especially RankScore) per user preference.
/// </summary>
public sealed record UmaIdentity(
    long OwnerViewerId,
    string OwnerName,
    int TrainedCharaId,
    int CharaId,
    int CardId,
    int RankScore,
    string? Nickname = null,
    bool IsNpc = false,
    bool IsLocalPlayer = false)
{
    /// <summary>
    /// Returns true if this identity represents the same physical veteran uma as the other.
    /// 
    /// Primary: (OwnerViewerId, TrainedCharaId) when viewer ids are present.
    /// For the common case in these capture files (viewer ids stripped): owner name + TrainedCharaId
    /// is treated as sufficient, per user confirmation. This correctly distinguishes different
    /// builds/variants of the same character (different trained_chara_id or card).
    /// </summary>
    public bool IsSameUma(UmaIdentity? other)
    {
        if (other is null) return false;

        if (OwnerViewerId != 0 && other.OwnerViewerId != 0)
        {
            return OwnerViewerId == other.OwnerViewerId && TrainedCharaId == other.TrainedCharaId;
        }

        // Fallback for stripped captures (the normal case for CM/Room/Practice dumps).
        // Owner + TrainedCharaId is the stable key for a specific veteran uma.
        if (TrainedCharaId != 0 && other.TrainedCharaId != 0)
        {
            return string.Equals(OwnerName, other.OwnerName, StringComparison.OrdinalIgnoreCase)
                   && TrainedCharaId == other.TrainedCharaId;
        }

        // Last resort composite (different owners or very old data)
        return string.Equals(OwnerName, other.OwnerName, StringComparison.OrdinalIgnoreCase)
               && CharaId == other.CharaId
               && CardId == other.CardId
               && RankScore == other.RankScore;
    }

    /// <summary>
    /// Human-friendly name suitable for dropdowns (Skills/Tracks selectors).
    /// Examples:
    ///   Local:   "Oguri Cap [RS 17855]"
    ///   Other:   "Oguri Cap (Bojak [RS 12345])"   (only if includeOwner)
    ///   Compact: "Oguri [17855]" (for tighter spaces)
    /// </summary>
    public string GetDisplayName(bool includeOwner = false, bool compact = false)
    {
        string label = OutfitName.FormatIdentity(this, buildNumber: 0);
        if (includeOwner && !string.IsNullOrWhiteSpace(OwnerName) && !IsLocalPlayer)
        {
            // Rank score, when present, is already at the end of the label.
            string rank = "";
            string body = label;
            if (RankScore > 0)
            {
                string suffix = $" ({RankScore})";
                if (label.EndsWith(suffix, StringComparison.Ordinal))
                {
                    body = label[..^suffix.Length];
                    rank = suffix;
                }
            }

            return $"{body} ({OwnerName}){rank}";
        }

        // compact used to shorten the old "(var NN)" suffix. The outfit label is already short.
        _ = compact;
        return label;
    }

    /// <summary>
    /// Short name only (no disambiguation). Useful when context (grid position, etc.) already provides identity.
    /// </summary>
    public string ShortName => GameMasterService.Current.Catalog.FormatCharaShortName(CharaId);

    public override string ToString() => GetDisplayName(includeOwner: !IsLocalPlayer);
}
