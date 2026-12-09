using UmaParser.ObjectModel;

namespace UmaParser.MasterData;

/// <summary>
/// Display name for one outfit. A nickname in <c>OutfitNicknames.cs</c> wins.
/// A card id ending in 01 is the base character name.
/// Any other card with no nickname is the base name plus <c>Alt N</c>, where N is the variant with no leading zero.
/// </summary>
internal static class OutfitName
{
    public static string Format(int charaId, int cardId)
    {
        string baseName = GameMasterService.Current.Catalog.FormatCharaShortName(charaId);
        if (cardId <= 0 || cardId % 100 == 1)
        {
            return baseName;
        }

        string nickname = OutfitNicknames.ByCardId.TryGetValue(cardId, out string? tag) && !string.IsNullOrWhiteSpace(tag)
            ? tag.Trim()
            : OutfitNicknameSync.Placeholder(cardId);
        return $"{baseName} ({nickname})";
    }

    /// <summary>
    /// Same string <see cref="UmaIdentity.GetDisplayName"/> uses, plus <c>#n</c> when
    /// <paramref name="identities"/> contains more than one trained id for that owner and card.
    /// List order is preserved. <c>#n</c> follows ascending <c>trained_chara_id</c>.
    /// </summary>
    public static IReadOnlyList<string> LabelAll(IReadOnlyList<UmaIdentity> identities)
    {
        var numbers = new Dictionary<(string Owner, int Card, int Trained), int>();
        foreach (IGrouping<(string Owner, int Card), UmaIdentity> group in identities
            .Where(identity => identity.CardId > 0)
            .GroupBy(identity => (Owner: identity.OwnerName ?? "", identity.CardId)))
        {
            List<int> trainedIds = group.Select(identity => identity.TrainedCharaId).Distinct().OrderBy(id => id).ToList();
            if (trainedIds.Count < 2)
            {
                continue;
            }

            for (int index = 0; index < trainedIds.Count; index++)
            {
                numbers[(group.Key.Owner, group.Key.Card, trainedIds[index])] = index + 1;
            }
        }

        var labels = new string[identities.Count];
        for (int index = 0; index < identities.Count; index++)
        {
            UmaIdentity identity = identities[index];
            numbers.TryGetValue((identity.OwnerName ?? "", identity.CardId, identity.TrainedCharaId), out int number);
            labels[index] = FormatIdentity(identity, number);
        }

        return labels;
    }

    public static string FormatIdentity(UmaIdentity identity, int buildNumber)
    {
        string label = Format(identity.CharaId, identity.CardId);
        if (buildNumber > 0)
        {
            label = $"{label} #{buildNumber}";
        }

        if (identity.RankScore > 0)
        {
            label = $"{label} ({identity.RankScore})";
        }

        return label;
    }
}
