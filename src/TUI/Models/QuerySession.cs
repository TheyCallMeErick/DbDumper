using DbDumper.Core.Models;

namespace DbDumper.TUI.Models;

/// <summary>
/// Carries user-selected values across all steps of the "Nova Consulta" form.
/// </summary>
public sealed class QuerySession
{
    public required ConnectionProfile Profile   { get; init; }
    public required string            Sql       { get; init; }
    public string?                    Title     { get; init; }
    public bool                       IsAdHoc   { get; init; }
}

/// <summary>
/// A single entry kept in in-memory query history.
/// </summary>
public sealed class HistoryEntry
{
    public required string            Alias     { get; init; }
    public required string            Provider  { get; init; }
    public required string            Sql       { get; init; }
    public required DateTimeOffset    ExecutedAt{ get; init; }
    public required TimeSpan          Elapsed   { get; init; }
    public required bool              Success   { get; init; }
    public required int               RowCount  { get; init; }
    public string?                    ReportPath{ get; set; }
}
