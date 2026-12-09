using UmaParser.DataModel.ResponseData;
using UmaParser.MasterData;
using UmaParser.ObjectModel;

namespace UmaParser.Analysis;

/// <summary>
/// One trained uma across a Team Trials drop.
/// <see cref="Label"/> is the string Performance rows expose and the other tabs display.
/// <see cref="BuildNumber"/> is 0 when this card appears as only one trained id in the drop.
/// </summary>
public sealed class UmaBuildInfo
{
    public required int TrainedCharaId { get; init; }
    public required int CharaId { get; init; }
    public required int CardId { get; init; }
    public required string Label { get; init; }
    public required int BuildNumber { get; init; }
    public required int FileCount { get; init; }
    public required int DistanceType { get; init; }
    public required int RunningStyle { get; init; }
    public required bool DistanceMixed { get; init; }
    public required bool StyleMixed { get; init; }
    public required string Grade { get; init; }
    public required int Speed { get; init; }
    public required int Stamina { get; init; }
    public required int Power { get; init; }
    public required int Guts { get; init; }
    public required int Wit { get; init; }
    public required int Rarity { get; init; }
    public required int Talent { get; init; }

    /// <summary>Label plus running style, without the distance prefix. <c>Air Groove #1 (Late)</c>.</summary>
    public string NameWithStyle
    {
        get
        {
            string style = StyleMixed ? "mixed" : RunningStyleNames.FormatRoster(RunningStyle);
            return $"{Label} ({style})";
        }
    }

    /// <summary>Dropdown text for a mixed roster: distance, label, style.</summary>
    public string PlacedName
    {
        get
        {
            string distance = DistanceMixed ? "Mixed" : DistanceTypeNames.Format(DistanceType);
            string style = StyleMixed ? "mixed" : RunningStyleNames.FormatRoster(RunningStyle);
            return $"{distance}: {Label} ({style})";
        }
    }

    /// <summary>Distance, style, grade, the five stats, rarity, talent, file count, and id.</summary>
    public string Tooltip()
    {
        string distance = DistanceMixed ? "Mixed" : DistanceTypeNames.Format(DistanceType);
        string style = StyleMixed ? "mixed" : RunningStyleNames.FormatRoster(RunningStyle);
        string files = FileCount == 1 ? "1 file" : $"{FileCount} files";
        return $"{Label}\n{distance} · {style} · {Grade} · {files}\n{Speed}/{Stamina}/{Power}/{Guts}/{Wit} · {Rarity}★ · talent {Talent}\nid {TrainedCharaId}";
    }

    /// <summary>Same facts, using the chart row's own distance, style, and race count.</summary>
    public string ChartTooltip(string subtitle)
    {
        return $"{Label}\n{subtitle}\n{Grade} · {Speed}/{Stamina}/{Power}/{Guts}/{Wit} · {Rarity}★ · talent {Talent}\nid {TrainedCharaId}";
    }
}

/// <summary>
/// Labels for every trained id in a Team Trials drop.
/// <c>#n</c> is assigned per card id, oldest <c>trained_chara_id</c> first, and only when that card appears more than once.
/// </summary>
public sealed class UmaBuildIndex
{
    private readonly Dictionary<int, UmaBuildInfo> _byId;
    private readonly List<int> _firstSeen;

    private UmaBuildIndex(Dictionary<int, UmaBuildInfo> byId, List<int> firstSeen)
    {
        _byId = byId;
        _firstSeen = firstSeen;
    }

    public IReadOnlyList<int> IdsInFirstSeenOrder => _firstSeen;

    public static UmaBuildIndex FromTrials(IReadOnlyList<TeamTrialResult> trials)
    {
        var drafts = new Dictionary<int, Draft>();
        var firstSeen = new List<int>();
        foreach (TeamTrialResult trial in trials)
        {
            foreach (KeyValuePair<int, RaceHorseData> entry in trial.RaceRoster)
            {
                int id = entry.Key;
                RaceHorseData horse = entry.Value;
                if (!drafts.TryGetValue(id, out Draft? draft))
                {
                    draft = new Draft(horse);
                    if (trial.RosterDetails.TryGetValue(id, out (int DistanceType, int RunningStyle) detail))
                    {
                        draft.DistanceType = detail.DistanceType;
                        draft.RunningStyle = detail.RunningStyle;
                    }

                    drafts[id] = draft;
                    firstSeen.Add(id);
                    draft.FileCount = 1;
                    continue;
                }

                draft.FileCount++;
                if (trial.RosterDetails.TryGetValue(id, out (int DistanceType, int RunningStyle) other))
                {
                    if (other.DistanceType != draft.DistanceType)
                    {
                        draft.DistanceMixed = true;
                    }

                    if (other.RunningStyle != draft.RunningStyle)
                    {
                        draft.StyleMixed = true;
                    }
                }
            }
        }

        var numbers = new Dictionary<int, int>();
        foreach (IGrouping<int, Draft> group in drafts.Values.Where(draft => draft.CardId > 0).GroupBy(draft => draft.CardId))
        {
            List<Draft> builds = group.OrderBy(draft => draft.TrainedCharaId).ToList();
            if (builds.Count < 2)
            {
                continue;
            }

            for (int index = 0; index < builds.Count; index++)
            {
                numbers[builds[index].TrainedCharaId] = index + 1;
            }
        }

        var byId = new Dictionary<int, UmaBuildInfo>(drafts.Count);
        foreach (KeyValuePair<int, Draft> entry in drafts)
        {
            Draft draft = entry.Value;
            numbers.TryGetValue(draft.TrainedCharaId, out int number);
            string label = OutfitName.Format(draft.CharaId, draft.CardId);
            if (number > 0)
            {
                label = $"{label} #{number}";
            }

            byId[entry.Key] = new UmaBuildInfo
            {
                TrainedCharaId = draft.TrainedCharaId,
                CharaId = draft.CharaId,
                CardId = draft.CardId,
                Label = label,
                BuildNumber = number,
                FileCount = draft.FileCount,
                DistanceType = draft.DistanceType,
                RunningStyle = draft.RunningStyle,
                DistanceMixed = draft.DistanceMixed,
                StyleMixed = draft.StyleMixed,
                Grade = FinalGradeNames.Format(draft.FinalGrade),
                Speed = draft.Speed,
                Stamina = draft.Stamina,
                Power = draft.Power,
                Guts = draft.Guts,
                Wit = draft.Wit,
                Rarity = draft.Rarity,
                Talent = draft.Talent,
            };
        }

        return new UmaBuildIndex(byId, firstSeen);
    }

    public bool TryGet(int trainedCharaId, out UmaBuildInfo info) =>
        _byId.TryGetValue(trainedCharaId, out info!);

    public string Label(int trainedCharaId) =>
        _byId.TryGetValue(trainedCharaId, out UmaBuildInfo? info) ? info.Label : $"#{trainedCharaId}";

    public int BuildNumber(int trainedCharaId) =>
        _byId.TryGetValue(trainedCharaId, out UmaBuildInfo? info) ? info.BuildNumber : 0;

    private sealed class Draft
    {
        public Draft(RaceHorseData horse)
        {
            TrainedCharaId = horse.TrainedCharaId;
            CharaId = horse.CharaId;
            CardId = horse.CardId;
            Speed = horse.Speed;
            Stamina = horse.Stamina;
            Power = horse.Power;
            Guts = horse.Guts;
            Wit = horse.Wiz;
            Rarity = horse.Rarity;
            Talent = horse.TalentLevel;
            FinalGrade = horse.FinalGrade;
            RunningStyle = horse.RunningStyle;
        }

        public int TrainedCharaId { get; }
        public int CharaId { get; }
        public int CardId { get; }
        public int Speed { get; }
        public int Stamina { get; }
        public int Power { get; }
        public int Guts { get; }
        public int Wit { get; }
        public int Rarity { get; }
        public int Talent { get; }
        public int FinalGrade { get; }
        public int DistanceType { get; set; }
        public int RunningStyle { get; set; }
        public bool DistanceMixed { get; set; }
        public bool StyleMixed { get; set; }
        public int FileCount { get; set; }
    }
}
