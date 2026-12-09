using UmaParser.Analysis;
using UmaParser.Import;
using UmaParser.Mvvm;

namespace UmaParser.ViewModels;

/// <summary>One entry in the Performance sort box.</summary>
public sealed class PerformanceSortChoice
{
    public PerformanceSortChoice(PerformanceSortKey key, string label)
    {
        Key = key;
        Label = label;
    }

    public PerformanceSortKey Key { get; }
    public string Label { get; }

    public override string ToString() => Label;
}

/// <summary>
/// Performance tab state. A Team Trials drop fills <see cref="Chart"/> once, including a mixed roster.
/// Changing the sort key reorders those rows and does not read the capture files again.
/// The sort metric, direction, sample thresholds, and current-team checkbox are stored in settings.json,
/// the same file as ColorMode. Sort and the checkbox are written when they change. Thresholds are written
/// from Options. The name filter is kept for this window only.
/// </summary>
public sealed class PerformanceViewModel : ObservableObject
{
    private readonly string? _settingsPath;
    private PerformanceChart? _base;
    private PerformanceChart? _chart;
    private PerformanceSortChoice _selectedSort;
    private PerformanceSampleThresholds _thresholds = PerformanceSampleThresholds.Default;
    private bool _ascending = true;
    private bool _onlyCurrentTeam;
    private bool _showChart;
    private string _nameFilter = "";
    private string _summary = "";
    private string _countHint = "";
    private string _emptyMessage = PerformanceChartEngine.DropMessage;

    public PerformanceViewModel()
        : this(settingsPath: null)
    {
    }

    /// <param name="settingsPath">Null uses the shared settings.json. Tests pass a temporary file.</param>
    internal PerformanceViewModel(string? settingsPath)
    {
        _settingsPath = settingsPath;
        SortChoices =
        [
            new PerformanceSortChoice(PerformanceSortKey.Average, "Average"),
            new PerformanceSortChoice(PerformanceSortKey.Median, "Median"),
            new PerformanceSortChoice(PerformanceSortKey.Max, "Max"),
            new PerformanceSortChoice(PerformanceSortKey.P75, "P75"),
            new PerformanceSortChoice(PerformanceSortKey.P90, "P90"),
        ];
        (PerformanceSortKey key, bool ascending) = PerformanceSortPreferences.Load(settingsPath);
        _thresholds = PerformanceSamplePreferences.Load(settingsPath);
        _onlyCurrentTeam = PerformanceCurrentTeamPreferences.Load(settingsPath);
        _selectedSort = Choice(key);
        _ascending = ascending;
        UseAscendingCommand = new RelayCommand(_ => SetAscending(true));
        UseDescendingCommand = new RelayCommand(_ => SetAscending(false));
        ClearNameFilterCommand = new RelayCommand(_ => NameFilter = "");
    }

    public IReadOnlyList<PerformanceSortChoice> SortChoices { get; }

    public RelayCommand UseAscendingCommand { get; }
    public RelayCommand UseDescendingCommand { get; }
    public RelayCommand ClearNameFilterCommand { get; }

    public string NameFilter
    {
        get => _nameFilter;
        set
        {
            if (SetProperty(ref _nameFilter, value ?? ""))
            {
                Publish();
            }
        }
    }

    public bool OnlyCurrentTeam
    {
        get => _onlyCurrentTeam;
        set
        {
            if (!SetProperty(ref _onlyCurrentTeam, value))
            {
                return;
            }

            PerformanceCurrentTeamPreferences.Save(_settingsPath, value);
            Publish();
        }
    }

    public PerformanceSortChoice SelectedSort
    {
        get => _selectedSort;
        set
        {
            if (value == null || !SetProperty(ref _selectedSort, value))
            {
                return;
            }

            Persist();
            Publish();
        }
    }

    public bool Ascending
    {
        get => _ascending;
        private set
        {
            if (SetProperty(ref _ascending, value))
            {
                OnPropertyChanged(nameof(Descending));
            }
        }
    }

    public bool Descending => !_ascending;

    public PerformanceChart? Chart
    {
        get => _chart;
        private set => SetProperty(ref _chart, value);
    }

    public bool ShowChart
    {
        get => _showChart;
        private set => SetProperty(ref _showChart, value);
    }

    public string Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    /// <summary><c>n of m shown</c> while a filter is on. Empty when every loaded row is shown.</summary>
    public string CountHint
    {
        get => _countHint;
        private set => SetProperty(ref _countHint, value);
    }

    public string EmptyMessage
    {
        get => _emptyMessage;
        private set => SetProperty(ref _emptyMessage, value);
    }

    public void Apply(TeamTrialBatch batch)
    {
        _thresholds = PerformanceSamplePreferences.Load(_settingsPath);
        _base = PerformanceChartEngine.Build(batch, _thresholds);
        Publish();
    }

    /// <summary>Re-reads the Options sample thresholds and recolors the open chart.</summary>
    public void ReloadSampleThresholds()
    {
        _thresholds = PerformanceSamplePreferences.Load(_settingsPath);
        _base?.ApplySampleThresholds(_thresholds);
        Publish();
    }

    private void SetAscending(bool ascending)
    {
        if (_ascending == ascending)
        {
            return;
        }

        Ascending = ascending;
        Persist();
        Publish();
    }

    private PerformanceSortChoice Choice(PerformanceSortKey key)
    {
        foreach (PerformanceSortChoice choice in SortChoices)
        {
            if (choice.Key == key)
            {
                return choice;
            }
        }

        return SortChoices[0];
    }

    private void Persist() =>
        PerformanceSortPreferences.Save(_settingsPath, _selectedSort.Key, _ascending);

    private void Publish()
    {
        if (_base is not { Available: true } || _base.Rows.Count == 0)
        {
            Chart = null;
            ShowChart = false;
            Summary = "";
            CountHint = "";
            EmptyMessage = _base?.EmptyMessage ?? PerformanceChartEngine.DropMessage;
            return;
        }

        PerformanceChart sorted = _base.Sorted(_selectedSort.Key, _ascending);
        PerformanceChartSelection selection = PerformanceChartFilter.Apply(sorted, _nameFilter, _onlyCurrentTeam);
        Summary = PerformanceChartEngine.Describe(_base);
        CountHint = selection.CountHint;
        if (selection.ShownCount == 0)
        {
            Chart = null;
            ShowChart = false;
            EmptyMessage = selection.EmptyMessage;
            return;
        }

        Chart = selection.Chart;
        ShowChart = true;
        EmptyMessage = "";
    }
}
