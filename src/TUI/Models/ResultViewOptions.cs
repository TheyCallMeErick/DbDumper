namespace DbDumper.TUI.Models;

public enum FilterOperator
{
    Equals,
    NotEquals,
    Contains,
    GreaterThan,
    LessThan,
    GreaterOrEqual,
    LessOrEqual
}

/// <summary>
/// A single column filter condition applied client-side on the query result rows.
/// </summary>
public sealed class ColumnFilter
{
    public required string         Column   { get; init; }
    public required FilterOperator Operator { get; init; }
    public required string         Value    { get; init; }

    public static string OperatorLabel(FilterOperator op) => op switch
    {
        FilterOperator.Equals         => "=",
        FilterOperator.NotEquals      => "≠",
        FilterOperator.Contains       => "contém",
        FilterOperator.GreaterThan    => ">",
        FilterOperator.LessThan       => "<",
        FilterOperator.GreaterOrEqual => "≥",
        FilterOperator.LessOrEqual    => "≤",
        _                             => "?"
    };

    public bool Matches(object? cellValue)
    {
        var cell = cellValue?.ToString() ?? "";
        return Operator switch
        {
            FilterOperator.Equals         => cell.Equals(Value, StringComparison.OrdinalIgnoreCase),
            FilterOperator.NotEquals      => !cell.Equals(Value, StringComparison.OrdinalIgnoreCase),
            FilterOperator.Contains       => cell.Contains(Value, StringComparison.OrdinalIgnoreCase),
            FilterOperator.GreaterThan    => NumericOrString(cell, Value) > 0,
            FilterOperator.LessThan       => NumericOrString(cell, Value) < 0,
            FilterOperator.GreaterOrEqual => NumericOrString(cell, Value) >= 0,
            FilterOperator.LessOrEqual    => NumericOrString(cell, Value) <= 0,
            _                             => true
        };
    }

    private static int NumericOrString(string a, string b)
    {
        if (double.TryParse(a, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var da) &&
            double.TryParse(b, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var db))
            return da.CompareTo(db);
        return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// A single sort criterion applied client-side on the query result rows.
/// </summary>
public sealed class SortOrder
{
    public required string Column     { get; init; }
    public bool            Descending { get; init; }
}

/// <summary>
/// Holds the current TUI-side view state: active filters, sort orders, and visible columns.
/// Provides <see cref="Apply"/> to project and sort rows on demand.
/// </summary>
public sealed class ResultViewOptions
{
    public List<ColumnFilter> Filters        { get; } = [];
    public List<SortOrder>    Sorts          { get; } = [];

    /// <summary>
    /// When <c>null</c> all columns are visible.
    /// When set, only the listed columns are shown in the preview.
    /// </summary>
    public HashSet<string>? VisibleColumns { get; set; }

    public bool HasFilters => Filters.Count > 0;
    public bool HasSorts   => Sorts.Count   > 0;

    public List<string> GetVisibleColumns(List<string> all) =>
        VisibleColumns is null ? all : all.Where(VisibleColumns.Contains).ToList();

    /// <summary>
    /// Applies active filters then sort orders to <paramref name="rows"/>.
    /// The caller must materialise the result (e.g. <c>.ToList()</c>) before iterating twice.
    /// </summary>
    public IEnumerable<dynamic> Apply(IEnumerable<dynamic> rows)
    {
        IEnumerable<dynamic> result = rows;

        if (HasFilters)
            result = result.Where(row =>
            {
                var dict = (IDictionary<string, object?>)row;
                return Filters.All(f =>
                {
                    dict.TryGetValue(f.Column, out var val);
                    return f.Matches(val);
                });
            });

        if (HasSorts)
        {
            static string GetKey(dynamic r, string col) =>
                ((IDictionary<string, object?>)r).TryGetValue(col, out var v) ? v?.ToString() ?? "" : "";

            IOrderedEnumerable<dynamic> ordered = Sorts[0].Descending
                ? result.OrderByDescending(r => GetKey(r, Sorts[0].Column))
                : result.OrderBy(r => GetKey(r, Sorts[0].Column));

            for (int i = 1; i < Sorts.Count; i++)
            {
                var s = Sorts[i];
                ordered = s.Descending
                    ? ordered.ThenByDescending(r => GetKey(r, s.Column))
                    : ordered.ThenBy(r => GetKey(r, s.Column));
            }

            result = ordered;
        }

        return result;
    }
}
