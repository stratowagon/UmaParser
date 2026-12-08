using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace UmaParser.Web;

/// <summary>
/// Content-sized columns, plus widths the user set by dragging a header edge.
/// Dragged widths are stored in <c>localStorage</c> under <c>umaparser-column-widths</c>,
/// next to the <c>umaparser-settings</c> preferences. Other columns stay sized to their text.
/// </summary>
internal sealed class ColumnWidthLayout : IDisposable
{
    public const double MinWidth = 36;
    private const double MaxWidth = 4000;

    private readonly string _grid;
    private readonly IJSRuntime _js;
    private readonly Dictionary<string, double> _custom = new(StringComparer.Ordinal);
    private Dictionary<string, double>? _fixed;
    private DotNetObjectReference<ColumnWidthLayout>? _self;
    private bool _measure;
    private bool _attached;

    public ColumnWidthLayout(string grid, IJSRuntime js)
    {
        _grid = grid;
        _js = js;
    }

    public event Action? Changed;

    public bool IsFixed => _fixed != null;

    public string? TableStyle
    {
        get
        {
            if (_fixed == null || _fixed.Count == 0)
            {
                return null;
            }

            double sum = 0;
            foreach (double width in _fixed.Values)
            {
                sum += width;
            }

            return "width:" + sum.ToString("0.##", CultureInfo.InvariantCulture) + "px";
        }
    }

    public string? ColStyle(string id)
    {
        if (_fixed == null || !_fixed.TryGetValue(id, out double width))
        {
            return null;
        }

        return "width:" + width.ToString("0.##", CultureInfo.InvariantCulture) + "px";
    }

    public void Load()
    {
        if (_js is not IJSInProcessRuntime js)
        {
            return;
        }

        string json;
        try
        {
            json = js.Invoke<string>("umaColumns.load");
        }
        catch (JSException)
        {
            return;
        }

        Dictionary<string, double>? saved = ReadGrid(json, _grid);
        if (saved == null)
        {
            return;
        }

        foreach (KeyValuePair<string, double> pair in saved)
        {
            if (IsUsable(pair.Value))
            {
                _custom[pair.Key] = pair.Value;
            }
        }
    }

    /// <summary>
    /// Call when the rows or columns change. Dragged columns keep their width.
    /// The rest are measured from the text on the next render.
    /// </summary>
    public void RequestMeasure(IReadOnlyList<string> ids)
    {
        if (_custom.Count == 0)
        {
            _fixed = null;
            _measure = false;
            return;
        }

        if (ids.Count > 0 && ids.All(_custom.ContainsKey))
        {
            _fixed = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                _fixed[id] = _custom[id];
            }

            _measure = false;
            return;
        }

        _fixed = null;
        _measure = true;
    }

    public void AfterRender(ElementReference table, IReadOnlyList<string> ids)
    {
        Attach();
        if (!_measure || ids.Count == 0 || _js is not IJSInProcessRuntime js)
        {
            return;
        }

        double[]? measured;
        try
        {
            measured = js.Invoke<double[]>("umaColumns.measure", table);
        }
        catch (JSException)
        {
            _measure = false;
            return;
        }

        _measure = false;
        if (measured == null || measured.Length != ids.Count || measured.Any(width => width < 1))
        {
            return;
        }

        var next = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int i = 0; i < ids.Count; i++)
        {
            next[ids[i]] = _custom.TryGetValue(ids[i], out double custom)
                ? custom
                : Math.Max(MinWidth, measured[i]);
        }

        _fixed = next;
        Changed?.Invoke();
    }

    [JSInvokable]
    public void CommitWidths(string columnId, string[] ids, double[] widths)
    {
        if (string.IsNullOrEmpty(columnId) || ids.Length != widths.Length || ids.Length == 0)
        {
            return;
        }

        var next = new Dictionary<string, double>(StringComparer.Ordinal);
        double? dragged = null;
        for (int i = 0; i < ids.Length; i++)
        {
            if (string.IsNullOrEmpty(ids[i]) || !IsUsable(widths[i]))
            {
                continue;
            }

            double width = Math.Clamp(widths[i], MinWidth, MaxWidth);
            next[ids[i]] = width;
            if (ids[i] == columnId)
            {
                dragged = width;
            }
        }

        if (dragged == null)
        {
            return;
        }

        _custom[columnId] = dragged.Value;
        _fixed = next;
        _measure = false;
        Persist();
        Changed?.Invoke();
    }

    [JSInvokable]
    public void ResetWidth(string columnId)
    {
        if (string.IsNullOrEmpty(columnId))
        {
            return;
        }

        bool removed = _custom.Remove(columnId);
        if (!removed && _fixed == null)
        {
            return;
        }

        Persist();
        if (_custom.Count == 0)
        {
            _fixed = null;
            _measure = false;
        }
        else
        {
            _fixed = null;
            _measure = true;
        }

        Changed?.Invoke();
    }

    public void Dispose()
    {
        if (_attached && _js is IJSInProcessRuntime js)
        {
            try
            {
                js.InvokeVoid("umaColumns.unregister", _grid);
            }
            catch (JSException)
            {
            }
        }

        _self?.Dispose();
        _self = null;
        _attached = false;
    }

    private void Attach()
    {
        if (_attached || _js is not IJSInProcessRuntime js)
        {
            return;
        }

        _self = DotNetObjectReference.Create(this);
        try
        {
            js.InvokeVoid("umaColumns.register", _grid, _self);
            _attached = true;
        }
        catch (JSException)
        {
            _self.Dispose();
            _self = null;
        }
    }

    private void Persist()
    {
        if (_js is not IJSInProcessRuntime js)
        {
            return;
        }

        string json;
        try
        {
            json = js.Invoke<string>("umaColumns.load");
        }
        catch (JSException)
        {
            return;
        }

        Dictionary<string, Dictionary<string, double>> store = ReadStore(json);
        if (_custom.Count == 0)
        {
            store.Remove(_grid);
        }
        else
        {
            store[_grid] = new Dictionary<string, double>(_custom, StringComparer.Ordinal);
        }

        try
        {
            js.InvokeVoid("umaColumns.save", JsonSerializer.Serialize(store));
        }
        catch (JSException)
        {
        }
    }

    private static bool IsUsable(double width) =>
        !double.IsNaN(width) && !double.IsInfinity(width) && width >= MinWidth && width <= MaxWidth;

    private static Dictionary<string, Dictionary<string, double>> ReadStore(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        }

        try
        {
            Dictionary<string, Dictionary<string, double>>? store =
                JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, double>>>(json);
            return store ?? new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        }
    }

    private static Dictionary<string, double>? ReadGrid(string? json, string grid)
    {
        Dictionary<string, Dictionary<string, double>> store = ReadStore(json);
        return store.TryGetValue(grid, out Dictionary<string, double>? widths) ? widths : null;
    }
}
