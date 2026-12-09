using UmaParser.Analysis;
using UmaParser.Import;
using UmaParser.MasterData;
using UmaParser.ObjectModel;
using UmaParser.Settings;

namespace UmaParser.Presentation;

/// <summary>One entry in the Skills uma selector.</summary>
public sealed class SkillsUmaOption
{
    public required int TrainedCharaId { get; init; }
    public required string Name { get; init; }

    /// <summary>Grade, stats, and the other facts that tell two builds of one outfit apart.</summary>
    public string Detail { get; init; } = "";

    /// <summary>Team Trials files this trained id appears in. 0 for a single-race option.</summary>
    public int FileCount { get; init; }

    /// <summary>
    /// One line for a mixed roster: <c>Air Groove #1 (Late): 3 of 4 files.</c>
    /// Empty unless this option is from a roster mismatch.
    /// </summary>
    public string CoverageLine { get; init; } = "";

    /// <summary>Set for Champions Meet, Room Match, and Practice. Null for Team Trials.</summary>
    public UmaIdentity? Identity { get; init; }

    /// <summary>The selector shows this. A combo box with no item template falls back to it.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// The Skills tab after a drop: which umas are in the selector, which one is selected,
/// the grid rows, the visible columns, and the summary line.
/// The WinForms form and the WPF <c>SkillsViewModel</c> both display this. They do not
/// decide the list themselves.
/// </summary>
public sealed class SkillsScreen
{
    private readonly IReadOnlyList<TeamTrialResult> _trials;
    private readonly IReadOnlyList<SingleRaceParticipants> _races;
    private readonly GridColumnGridPreferences _preferences;
    private readonly bool _teamTrial;

    private SkillsScreen(
        IReadOnlyList<SkillsUmaOption> umas,
        int selectedIndex,
        string summary,
        string summaryToolTip,
        IReadOnlyList<SkillActivationRow> rows,
        IReadOnlyList<GridColumnDefinition<SkillActivationRow>> columns,
        SkillActivationReport? report,
        IReadOnlyList<TeamTrialResult> trials,
        IReadOnlyList<SingleRaceParticipants> races,
        GridColumnGridPreferences preferences,
        bool teamTrial)
    {
        Umas = umas;
        SelectedIndex = selectedIndex;
        Summary = summary;
        SummaryToolTip = summaryToolTip;
        Rows = rows;
        Columns = columns;
        Report = report;
        _trials = trials;
        _races = races;
        _preferences = preferences;
        _teamTrial = teamTrial;
    }

    public IReadOnlyList<SkillsUmaOption> Umas { get; }
    public int SelectedIndex { get; }
    public string Summary { get; }

    /// <summary>Full per-build file list. Shown as the tooltip on <see cref="Summary"/>.</summary>
    public string SummaryToolTip { get; }

    /// <summary>Rows in the same order as the WinForms default header sort.</summary>
    public IReadOnlyList<SkillActivationRow> Rows { get; }

    public IReadOnlyList<GridColumnDefinition<SkillActivationRow>> Columns { get; }
    public SkillActivationReport? Report { get; }

    /// <summary>True when the drop is Team Trials, including a roster mismatch.</summary>
    public bool IsTeamTrial => _teamTrial;

    public static SkillsScreen Empty { get; } = new(
        Array.Empty<SkillsUmaOption>(),
        selectedIndex: -1,
        summary: "",
        summaryToolTip: "",
        rows: Array.Empty<SkillActivationRow>(),
        columns: Array.Empty<GridColumnDefinition<SkillActivationRow>>(),
        report: null,
        trials: Array.Empty<TeamTrialResult>(),
        races: Array.Empty<SingleRaceParticipants>(),
        preferences: new GridColumnGridPreferences(),
        teamTrial: false);

    /// <summary>
    /// Builds the Skills selector, grid, and summary for a drop.
    /// </summary>
    /// <param name="singleRaceLoad">
    /// Pass the load the caller already built for a mixed drop so the sim blobs are not parsed twice.
    /// Null collects them here.
    /// </param>
    public static SkillsScreen Load(
        TeamTrialBatch batch,
        GridColumnGridPreferences preferences,
        NonTeamTrialLoad? singleRaceLoad = null)
    {
        switch (batch.Kind)
        {
            case TeamTrialBatchKind.RosterStats:
            {
                List<TeamTrialResult> trials = CopyTrials(batch);
                if (trials.Count == 0)
                {
                    return Empty;
                }

                UmaBuildIndex labels = UmaBuildIndex.FromTrials(trials);
                List<SkillsUmaOption> umas = trials[0].RosterTrainedCharaIds
                    .Select(id => Option(labels, id))
                    .ToList();
                return Build(umas, 0, trials, Array.Empty<SingleRaceParticipants>(), preferences, teamTrial: true, pinnedSummary: null);
            }
            case TeamTrialBatchKind.RosterMismatch:
            {
                List<TeamTrialResult> trials = CopyTrials(batch);
                UmaBuildIndex labels = UmaBuildIndex.FromTrials(trials);
                List<SkillsUmaOption> umas = labels.IdsInFirstSeenOrder
                    .Select(id => Option(labels, id, trials.Count, placed: true))
                    .ToList();
                var coverage = umas.Select(uma => (uma.Name, uma.FileCount)).ToList();
                string detail = BuildCoverageText.Detail(coverage, trials.Count);
                int index = umas.Count > 0 ? 0 : -1;
                string? pinned = index < 0 ? "No umas found in the loaded Team Trials files." : null;
                return Build(
                    umas,
                    index,
                    trials,
                    Array.Empty<SingleRaceParticipants>(),
                    preferences,
                    teamTrial: true,
                    pinnedSummary: pinned,
                    summaryToolTip: detail);
            }
            case TeamTrialBatchKind.MixedOrNonTT:
            {
                NonTeamTrialLoad load = singleRaceLoad ?? NonTeamTrialLoad.Collect(batch.SingleRaceImports);
                IReadOnlyList<string> names = OutfitName.LabelAll(load.Identities);
                List<SkillsUmaOption> umas = load.Identities
                    .Select((identity, index) => new SkillsUmaOption
                    {
                        TrainedCharaId = identity.TrainedCharaId,
                        Name = names[index],
                        Identity = identity,
                        Detail = names[index],
                    })
                    .ToList();
                string pinned = umas.Count > 0
                    ? $"{umas.Count} local player uma(s) across {batch.SingleRaceImports.Count} single-race file(s). Select one to see skill performance."
                    : "No local player umas detected in the loaded non-TT captures.";
                int index = umas.Count > 0 ? 0 : -1;
                return Build(
                    umas,
                    index,
                    Array.Empty<TeamTrialResult>(),
                    load.Races,
                    preferences,
                    teamTrial: false,
                    pinnedSummary: pinned);
            }
            default:
                return Empty;
        }
    }

    /// <summary>
    /// Another uma from the same drop. The summary switches to that uma's skill report.
    /// The load summary (consistent-roster or single-race hint) stays only until this is called.
    /// </summary>
    public SkillsScreen Select(int index)
    {
        if (index < 0 || index >= Umas.Count || index == SelectedIndex)
        {
            return this;
        }

        return Build(Umas, index, _trials, _races, _preferences, _teamTrial, pinnedSummary: null, summaryToolTip: SummaryToolTip);
    }

    /// <summary>
    /// Same drop and selected uma, with a new column order. When a report is showing, the
    /// summary becomes that report line, which is what the WinForms grid rebind writes.
    /// A selection with no report keeps its summary.
    /// </summary>
    public SkillsScreen WithPreferences(GridColumnGridPreferences preferences)
    {
        if (Report == null)
        {
            return new SkillsScreen(
                Umas,
                SelectedIndex,
                Summary,
                SummaryToolTip,
                Rows,
                Columns,
                Report,
                _trials,
                _races,
                preferences,
                _teamTrial);
        }

        var context = new GridColumnContext
        {
            IsTeamTrial = _teamTrial,
            HasSkillLotMetadata = Report.HasSkillLotMetadata,
        };
        IReadOnlyList<GridColumnDefinition<SkillActivationRow>> columns =
            GridColumnLayout.ResolveEffectiveColumns(SkillsColumnSet.All, preferences, context);
        bool pointsVisible = columns.Any(column => column.Id == GridColumnIds.Skills.PtsRace);
        List<SkillActivationRow> rows = SortRows(Report.Rows, pointsVisible);
        string summary = !string.IsNullOrEmpty(Umas[SelectedIndex].CoverageLine)
            ? Umas[SelectedIndex].CoverageLine
            : FormatReport(Report);
        return new SkillsScreen(
            Umas,
            SelectedIndex,
            summary,
            SummaryToolTip,
            rows,
            columns,
            Report,
            _trials,
            _races,
            preferences,
            _teamTrial);
    }

    private static SkillsScreen Build(
        IReadOnlyList<SkillsUmaOption> umas,
        int index,
        IReadOnlyList<TeamTrialResult> trials,
        IReadOnlyList<SingleRaceParticipants> races,
        GridColumnGridPreferences preferences,
        bool teamTrial,
        string? pinnedSummary,
        string summaryToolTip = "")
    {
        if (index < 0 || index >= umas.Count)
        {
            return new SkillsScreen(
                umas,
                -1,
                pinnedSummary ?? "",
                summaryToolTip,
                Array.Empty<SkillActivationRow>(),
                Array.Empty<GridColumnDefinition<SkillActivationRow>>(),
                null,
                trials,
                races,
                preferences,
                teamTrial);
        }

        SkillsUmaOption uma = umas[index];
        SkillActivationReport? report = TryAnalyze(uma, trials, races, teamTrial);
        if (report == null)
        {
            string summary = CoverageOr(uma, pinnedSummary) ?? UnavailableSummary(uma, races);
            return new SkillsScreen(
                umas,
                index,
                summary,
                summaryToolTip,
                Array.Empty<SkillActivationRow>(),
                Array.Empty<GridColumnDefinition<SkillActivationRow>>(),
                null,
                trials,
                races,
                preferences,
                teamTrial);
        }

        var context = new GridColumnContext
        {
            IsTeamTrial = teamTrial,
            HasSkillLotMetadata = report.HasSkillLotMetadata,
        };
        IReadOnlyList<GridColumnDefinition<SkillActivationRow>> columns =
            GridColumnLayout.ResolveEffectiveColumns(SkillsColumnSet.All, preferences, context);
        bool pointsVisible = columns.Any(column => column.Id == GridColumnIds.Skills.PtsRace);
        List<SkillActivationRow> rows = SortRows(report.Rows, pointsVisible);

        return new SkillsScreen(
            umas,
            index,
            CoverageOr(uma, pinnedSummary) ?? ReportSummary(uma, trials.Count, FormatReport(report)),
            summaryToolTip,
            rows,
            columns,
            report,
            trials,
            races,
            preferences,
            teamTrial);
    }

    /// <summary>The selected build's file line, when this drop is a roster mismatch. Otherwise the caller's text.</summary>
    private static string? CoverageOr(SkillsUmaOption uma, string? pinnedSummary) =>
        !string.IsNullOrEmpty(uma.CoverageLine) ? uma.CoverageLine : pinnedSummary;

    private static SkillsUmaOption Option(UmaBuildIndex labels, int trainedCharaId, int fileCount = 0, bool placed = false)
    {
        if (!labels.TryGet(trainedCharaId, out UmaBuildInfo? info))
        {
            return new SkillsUmaOption { TrainedCharaId = trainedCharaId, Name = $"#{trainedCharaId}" };
        }

        return new SkillsUmaOption
        {
            TrainedCharaId = trainedCharaId,
            Name = placed ? info.PlacedName : info.Label,
            Detail = info.Tooltip(),
            FileCount = info.FileCount,
            CoverageLine = placed && fileCount > 0
                ? BuildCoverageText.Selected(info.NameWithStyle, info.FileCount, fileCount)
                : "",
        };
    }

    /// <summary>
    /// After the user picks a build that is not in every file, keep that file count on the report line.
    /// </summary>
    private static string ReportSummary(SkillsUmaOption uma, int fileCount, string report)
    {
        if (fileCount > 0 && uma.FileCount > 0 && uma.FileCount < fileCount)
        {
            return $"{uma.FileCount} of {fileCount} files. {report}";
        }

        return report;
    }

    private static SkillActivationReport? TryAnalyze(
        SkillsUmaOption uma,
        IReadOnlyList<TeamTrialResult> trials,
        IReadOnlyList<SingleRaceParticipants> races,
        bool teamTrial)
    {
        if (teamTrial)
        {
            if (trials.Count == 0)
            {
                return null;
            }

            return SkillActivationAnalyzer.Analyze(trials, uma.TrainedCharaId, uma.Name);
        }

        if (uma.Identity == null || races.Count == 0)
        {
            return null;
        }

        List<RaceAppearance> appearances = RaceAppearanceBuilder.ForSkills(races, uma.Identity);
        if (appearances.Count == 0)
        {
            return null;
        }

        return SkillActivationAnalyzer.Analyze(appearances, uma.Name);
    }

    private static string UnavailableSummary(SkillsUmaOption uma, IReadOnlyList<SingleRaceParticipants> races)
    {
        if (uma.Identity != null && races.Count > 0)
        {
            return $"{uma.Name}: No appearances found.";
        }

        return $"{uma.Name}: analysis not available for this selection.";
    }

    /// <summary>Same sentence the WinForms Skills tab writes under the uma selector.</summary>
    public static string FormatReport(SkillActivationReport report) =>
        $"{report.UmaName}: {report.Rows.Count} skills, {report.RaceCount} race(s). " +
        $"Click column headers to sort. " +
        $"Avg wit {report.AverageWit} → {report.ExpectedWitPercentForUma:0.#}% activation rate. ";

    private static List<SkillActivationRow> SortRows(IReadOnlyList<SkillActivationRow> rows, bool pointsColumnVisible)
    {
        // WinForms sorts by Pts/race when that column exists, otherwise by Activations. Both descending.
        if (pointsColumnVisible)
        {
            return rows.OrderByDescending(row => row.PointsPerRace).ToList();
        }

        return rows.OrderByDescending(row => row.ActivationCount).ToList();
    }

    private static List<TeamTrialResult> CopyTrials(TeamTrialBatch batch)
    {
        var trials = new List<TeamTrialResult>(batch.Trials.Count);
        foreach (TeamTrialResult trial in batch.Trials.Values)
        {
            trials.Add(trial);
        }

        return trials;
    }
}
