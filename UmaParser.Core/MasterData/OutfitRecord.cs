namespace UmaParser.MasterData;

/// <summary>
/// One support card in the embedded fallback.
/// <see cref="CharaId"/> is the first four digits of the card id.
/// The short character name stays in the per-character table.
/// </summary>
internal readonly record struct OutfitRecord(int CharaId, string CardName, string OutfitTitle);
