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
        [100102] = "Summer", // [Hopp'n♪Happy Heart] Special Week
        [100103] = "Commander", // [Ruler of Japan] Special Week
        [100202] = "Summer", // [Emerald Tidings] Silence Suzuka
        [100302] = "Anime", // [Beyond the Horizon] Tokai Teio
        [100402] = "Summer", // [Hot☆Summer Night] Maruzensky
        [100502] = "Ballroom", // [Succès Étoilé] Fuji Kiseki
        [100602] = "Christmas", // [Ashen Miracle] Oguri Cap
        [100702] = "Summer", // [RUN! RUIN! LAUNCHER!] Gold Ship
        [100802] = "Christmas", // [Fiery Aqua Vitae] Vodka
        [100902] = "Christmas", // [Nuit Étoilée de Scarlet] Daiwa Scarlet
        [101002] = "Camping", // [Bubblegum☆Memories] Taiki Shuttle
        [101102] = "Fantasy", // [Saintly Jade Cleric] Grass Wonder
        [101202] = "Wedding", // [Hungry Veil] Hishi Amazon
        [101302] = "Anime", // [End of the Skies] Mejiro McQueen
        [101303] = "Summer", // [Fair Lady of the Waves] Mejiro McQueen
        [101402] = "Fantasy", // [Kukulkan Warrior] El Condor Pasa
        [101502] = "New Years", // [New Year, Same Radiance!] T.M. Opera O
        [101602] = "Blaze", // [Ravenous Wolf] Narita Brian
        [101702] = "Festival", // [Archer by Moonlight] Symboli Rudolf
        [101802] = "Wedding", // [Quercus Civilis] Air Groove
        [101902] = "Halloween", // [Fanatic♡Jiangshi] Agnes Digital
        [102002] = "Ballroom", // [Soirée des Chatons] Seiun Sky
        [102102] = "Festival", // [Raging Thunder] Tamamo Cross
        [102202] = "Wedding", // [Titania] Fine Motion
        [102302] = "Christmas", // [Rouge Caroler] Biwa Hayahide
        [102402] = "Wedding", // [Sunlight Bouquet] Mayano Top Gun
        [102602] = "Valentine", // [CODE: ICING] Mihono Bourbon
        [102702] = "Valentine", // [Marguerite Latte] Mejiro Ryan
        [103002] = "Halloween", // [Vampire Makeover!] Rice Shower
        [103102] = "Valentine", // [Melt Your Heart] Ines Fujin
        [103202] = "Summer", // [Lunatic Lab] Agnes Tachyon
        [103402] = "Festival", // [Golden Dream] Inari One
        [103502] = "Steampunk", // [Dream Deliverer] Winning Ticket
        [103702] = "Valentine", // [Precise Chocolatier] Eishin Flash
        [103802] = "Wedding", // [Ma Chérie of the New Moon] Curren Chan
        [104002] = "Festival", // [Autumn Cosmos] Gold City
        [104102] = "Sports", // [Red Hot☆Leader] Sakura Bakushin O
        [104502] = "Halloween", // [Chiffon-Wrapped Mummy] Super Creek
        [104602] = "Concert", // [Twilight Triumph] Smart Falcon
        [104802] = "Summer", // [Aurore☆Vacances] Tosen Jordan
        [105002] = "Steampunk", // [Difference Engineer] Narita Taishin
        [105102] = "Wedding", // [Sweet Juneberry] Nishino Flower
        [105202] = "New Years", // [New Year ♪ New Urara!] Haru Urara
        [105302] = "Summer Trip", // [Ultra☆Marine] Bamboo Memory
        [105602] = "Full Armor", // [Lucky Tidings] Matikanefukukitaru
        [105802] = "Halloween", // [Dot-o'-Lantern] Meisho Doto
        [105902] = "Camping", // [Sapphire Sojourn] Mejiro Dober
        [106002] = "Cheer", // [Run & Win] Nice Nature
        [106102] = "Cheer", // [Cheerleader in Noble White] King Halo
        [106202] = "Sports", // [Blue Turbulence] Matikanetannhauser
        [106702] = "New Years", // [Jade's Prosperity] Satono Diamond
        [106802] = "New Years", // [Crane's Ambition] Kitasan Black
        [106902] = "Ballroom", // [Fleur Enneigée] Sakura Chiyono O
        [107102] = "Ballroom", // [Neige Émeraude] Mejiro Ardan
    };
}
