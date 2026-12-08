using System.Diagnostics;
using UmaParser.Analysis;
using UmaParser.Import;
using UmaParser.Presentation;
using UmaParser.Settings;

namespace UmaParser.Web;

/// <summary>
/// Captures kept for this browser session. A later pick is appended.
/// The same file (name, size, and last-modified time) is stored once, including a file that failed to import.
/// </summary>
public sealed class WebSession
{
    private const long MaxBytes = 64L * 1024 * 1024;

    private readonly List<CaptureImportResult> _imports = new();
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private PerformanceChart _performanceBase = EmptyPerformance();
    private PerformanceSortKey _performanceSort = PerformanceSortKey.Average;
    private bool _performanceAscending = true;
    private bool _performanceOnlyCurrentTeam;
    private TeamTrialBatch? _batch;
    private NonTeamTrialLoad? _singleRace;

    public WebSession(string masterStatus)
    {
        MasterStatus = masterStatus;
    }

    public UiPreferences Preferences { get; private set; } = new();

    public string MasterStatus { get; private set; }

    public string StatusText { get; private set; } = "Drop one or more .json capture files.";

    public ColorTheme Theme { get; private set; } = ColorTheme.Light;

    /// <summary>Kind of the last published batch. The shell uses this to pick the same tab as the desktop app.</summary>
    public TeamTrialBatchKind BatchKind { get; private set; } = TeamTrialBatchKind.Empty;

    public ResultsScreen Results { get; private set; } = ResultsScreen.Empty;

    public AnalysisScreen Analysis { get; private set; } = AnalysisScreen.Blank;

    public PerformanceChart Performance { get; private set; } = EmptyPerformance();

    public PerformanceSortKey PerformanceSort => _performanceSort;

    public bool PerformanceSortAscending => _performanceAscending;

    public bool PerformanceOnlyCurrentTeam => _performanceOnlyCurrentTeam;

    public SkillsScreen Skills { get; private set; } = SkillsScreen.Empty;

    public TracksScreen Tracks { get; private set; } = TracksScreen.Empty;

    /// <summary>Files included in the published screens. Unchanged while a drop is still parsing.</summary>
    public int LoadedCount { get; private set; }

    /// <summary>True after a drop has been published to the screens. False while files are only staged.</summary>
    public bool HasLoaded { get; private set; }

    /// <summary>True after <see cref="Stage"/> stored a file that <see cref="PublishScreens"/> has not built yet.</summary>
    public bool NeedsPublish { get; private set; }

    public static long MaxFileBytes => MaxBytes;

    /// <summary>
    /// Parses one capture into this session. Does not build Results, Skills, Tracks, or any other screen.
    /// Returns false when the file was already stored.
    /// </summary>
    public bool Stage(IncomingCapture file)
    {
        long started = Stopwatch.GetTimestamp();
        if (!_known.Add(Key(file)))
        {
            ImportPhaseTiming.AddBookkeeping(Stopwatch.GetElapsedTime(started));
            return false;
        }

        string name = UniqueName(file.FileName);
        ImportPhaseTiming.AddBookkeeping(Stopwatch.GetElapsedTime(started));
        _imports.Add(Import(name, file));
        NeedsPublish = true;
        return true;
    }

    /// <summary>
    /// Score colors follow the shell theme. A change repaints the open Results grid
    /// and does not rebuild rows or re-read captures.
    /// </summary>
    public void SetTheme(ColorTheme theme)
    {
        if (Theme == theme)
        {
            return;
        }

        Theme = theme;
        ResultsScreen.ApplyHeatTheme(Results.Rows, theme);
    }

    /// <summary>
    /// Replaces the saved preferences. When a drop is already published, columns, sort,
    /// and sample thresholds are applied again without reading the capture files.
    /// </summary>
    public void UsePreferences(UiPreferences? preferences)
    {
        Preferences = preferences ?? new UiPreferences();
        _performanceSort = Preferences.SortKey;
        _performanceAscending = Preferences.SortAscending;
        _performanceOnlyCurrentTeam = Preferences.OnlyCurrentTeam;
        if (_batch != null)
        {
            ApplyBatch(keepSelection: true);
        }
    }

    public void NoteMasterStatus(string status) => MasterStatus = status;

    public GridColumnContext ColumnContext() => new()
    {
        IsTeamTrial = Skills.IsTeamTrial || Tracks.IsTeamTrial,
        HasSkillLotMetadata = Skills.Report?.HasSkillLotMetadata ?? false,
    };

    /// <summary>
    /// Builds every screen once from every capture staged so far.
    /// Call this after the whole drop has been parsed, not after each file.
    /// </summary>
    public void PublishScreens()
    {
        Rebuild();
        LoadedCount = _imports.Count;
        HasLoaded = _imports.Count > 0;
        NeedsPublish = false;
    }

    public void NoteAlreadyLoaded() => StatusText = "Already loaded.";

    public void Clear()
    {
        _imports.Clear();
        _known.Clear();
        _names.Clear();
        _batch = null;
        _singleRace = null;
        Results = ResultsScreen.Empty;
        Analysis = AnalysisScreen.Blank;
        _performanceBase = EmptyPerformance();
        Performance = _performanceBase;
        Skills = SkillsScreen.Empty;
        Tracks = TracksScreen.Empty;
        BatchKind = TeamTrialBatchKind.Empty;
        StatusText = DropStatusText.Cleared;
        LoadedCount = 0;
        HasLoaded = false;
        NeedsPublish = false;
    }

    public void SetPerformanceSort(PerformanceSortKey key)
    {
        if (_performanceSort == key)
        {
            return;
        }

        _performanceSort = key;
        Preferences.PerformanceSort = PerformanceSortSetting.Format(key);
        Performance = _performanceBase.Sorted(_performanceSort, _performanceAscending);
    }

    public void SetPerformanceAscending(bool ascending)
    {
        if (_performanceAscending == ascending)
        {
            return;
        }

        _performanceAscending = ascending;
        Preferences.PerformanceSortAscending = ascending;
        Performance = _performanceBase.Sorted(_performanceSort, _performanceAscending);
    }

    public void SetPerformanceOnlyCurrentTeam(bool onlyCurrentTeam)
    {
        if (_performanceOnlyCurrentTeam == onlyCurrentTeam)
        {
            return;
        }

        _performanceOnlyCurrentTeam = onlyCurrentTeam;
        Preferences.PerformanceOnlyCurrentTeam = onlyCurrentTeam;
    }

    public void SelectSkills(int index) => Skills = Skills.Select(index);

    public void SelectTracks(int index) => Tracks = Tracks.Select(index);

    private void Rebuild()
    {
        _batch = TeamTrialBatchBuilder.Build(_imports);
        _singleRace = _batch.Kind == TeamTrialBatchKind.MixedOrNonTT
            ? NonTeamTrialLoad.Collect(_batch.SingleRaceImports)
            : null;
        ApplyBatch(keepSelection: false);
    }

    private void ApplyBatch(bool keepSelection)
    {
        TeamTrialBatch batch = _batch ?? new TeamTrialBatch { Kind = TeamTrialBatchKind.Empty };
        BatchKind = batch.Kind;
        GridColumnGridPreferences analysis = Preferences.ColumnsFor(GridKeys.Analysis);
        GridColumnGridPreferences skills = Preferences.ColumnsFor(GridKeys.Skills);
        GridColumnGridPreferences tracks = Preferences.ColumnsFor(GridKeys.Tracks);
        Results = ResultsScreen.Load(batch, Theme);
        Analysis = AnalysisScreen.Load(batch, analysis);
        _performanceBase = PerformanceChartEngine.Build(batch, Preferences.SampleThresholds);
        Performance = _performanceBase.Sorted(_performanceSort, _performanceAscending);
        Skills = keepSelection && !ReferenceEquals(Skills, SkillsScreen.Empty)
            ? Skills.WithPreferences(skills)
            : SkillsScreen.Load(batch, skills, _singleRace);
        Tracks = keepSelection && !ReferenceEquals(Tracks, TracksScreen.Empty)
            ? Tracks.WithPreferences(tracks)
            : TracksScreen.Load(batch, tracks, _singleRace);
        StatusText = batch.Kind == TeamTrialBatchKind.RosterStats && Analysis.Summary.Length > 0
            ? Analysis.Summary
            : DropStatusText.For(batch, _singleRace);
    }

    private static CaptureImportResult Import(string fileName, IncomingCapture file)
    {
        CaptureImportResult result;
        if (!string.IsNullOrEmpty(file.ReadError))
        {
            result = Failed(fileName, ImportStatus.InvalidFormat, file.ReadError);
        }
        else if (!fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            string extension = Path.GetExtension(fileName);
            string message = string.IsNullOrEmpty(extension)
                ? "Unsupported file."
                : $"Unsupported file extension: {extension}";
            result = Failed(fileName, ImportStatus.UnsupportedExtension, message);
        }
        else
        {
            result = file.JsonUtf8 == null
                ? CaptureImportService.TryImport(fileName, jsonText: null)
                : CaptureImportService.TryImport(fileName, file.JsonUtf8);
        }

        return result.WithFileTimestamp(file.LastModified.UtcDateTime);
    }

    private static CaptureImportResult Failed(string fileName, ImportStatus status, string? message) =>
        new()
        {
            FileName = fileName,
            Status = status,
            ErrorMessage = message,
        };

    private string UniqueName(string fileName)
    {
        string name = string.IsNullOrWhiteSpace(fileName) ? "capture.json" : fileName.Trim();
        if (_names.Add(name))
        {
            return name;
        }

        string stem = Path.GetFileNameWithoutExtension(name);
        string extension = Path.GetExtension(name);
        for (int n = 2; ; n++)
        {
            string candidate = $"{stem} ({n}){extension}";
            if (_names.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static PerformanceChart EmptyPerformance() => new()
    {
        Available = false,
        EmptyMessage = PerformanceChartEngine.DropMessage,
    };

    /// <summary>
    /// Name, size, and last-modified ticks. The browser has no full path, so this is the stand-in
    /// for the desktop rule that the same path is kept once.
    /// </summary>
    private static string Key(IncomingCapture file) =>
        $"{file.FileName.Trim().ToUpperInvariant()}|{file.Size}|{file.LastModified.UtcDateTime.Ticks}";
}

public sealed record IncomingCapture(
    string FileName,
    byte[]? JsonUtf8,
    long Size,
    DateTimeOffset LastModified,
    string? ReadError);
