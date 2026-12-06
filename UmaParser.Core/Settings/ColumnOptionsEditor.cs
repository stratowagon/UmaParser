using UmaParser.MasterData;

namespace UmaParser.Settings;

/// <summary>One grid in the Options dialog.</summary>
public sealed record ColumnOptionGridChoice(string Key, string DisplayName);

/// <summary>
/// Working copy of the Options column lists. Edits stay here until <see cref="WriteColumnsTo"/>.
/// The same <see cref="ColumnOptionsSession"/> the desktop options window drives.
/// </summary>
public sealed class ColumnOptionsEditor
{
    private readonly ColumnOptionsSession _session;

    private ColumnOptionsEditor(ColumnOptionsSession session)
    {
        _session = session;
        Grids = session.Grids
            .Select(grid => new ColumnOptionGridChoice(grid.Key, grid.DisplayName))
            .ToList();
    }

    public IReadOnlyList<ColumnOptionGridChoice> Grids { get; }

    public string CurrentGridKey => _session.CurrentGridKey;

    public int SelectedColumnIndex => _session.SelectedIndex;

    public string LockedColumnText => _session.LockedColumnText;

    public string Description => _session.Description;

    public bool CanMoveUp => _session.CanMoveUp;

    public bool CanMoveDown => _session.CanMoveDown;

    public IReadOnlyList<ColumnOptionRow> Rows => _session.Rows;

    public static ColumnOptionsEditor Load(UiPreferences preferences, GridColumnContext context) =>
        new(ColumnOptionsSession.Load(preferences.ToSettings(), context));

    public void SetContext(GridColumnContext context) => _session.SetContext(context);

    public void SelectGrid(string key) => _session.SelectGrid(key);

    public void SelectColumn(int index) => _session.SelectColumn(index);

    public bool TrySetVisible(int index, bool visible) => _session.TrySetVisible(index, visible);

    public bool TryMoveSelected(int delta) => _session.TryMoveSelected(delta);

    public void RestoreColumnDefaults() => _session.RestoreDefaults();

    /// <summary>Writes the column lists onto <paramref name="preferences"/> and leaves the other fields alone.</summary>
    public void WriteColumnsTo(UiPreferences preferences)
    {
        GameMasterSettings settings = preferences.ToSettings();
        _session.WriteTo(settings);
        preferences.GridColumns = settings.GridColumns;
    }
}
