namespace DbDumper.Core.Models;

/// <summary>
/// Encapsulates the result of a SQL query execution, including rows, column metadata,
/// and execution diagnostics.
/// </summary>
public sealed class QueryResult
{
    /// <summary>The SQL query that was executed.</summary>
    public required string Query { get; init; }

    /// <summary>The data source / provider name (e.g., "SQLite", "PostgreSQL").</summary>
    public required string ProviderName { get; init; }

    /// <summary>The connection string label or alias used.</summary>
    public required string ConnectionAlias { get; init; }

    /// <summary>Ordered list of column names returned by the query.</summary>
    public required List<string> Columns { get; init; }

    /// <summary>Dynamic rows returned. Each row is an IDictionary&lt;string, object&gt; at runtime.</summary>
    public required IEnumerable<dynamic> Rows { get; init; }

    /// <summary>Total number of rows returned.</summary>
    public int RowCount { get; init; }

    /// <summary>Timestamp (UTC) when the query started.</summary>
    public required DateTimeOffset ExecutedAt { get; init; }

    /// <summary>How long the query took end-to-end.</summary>
    public required TimeSpan Elapsed { get; init; }

    /// <summary>Whether the query completed without error.</summary>
    public bool IsSuccess { get; init; } = true;

    /// <summary>Error message if <see cref="IsSuccess"/> is false.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Optional user-defined report title.</summary>
    public string? ReportTitle { get; set; }

    /// <summary>
    /// The underlying exception that caused this failure, if any.
    /// Only set when <see cref="IsSuccess"/> is false.
    /// Available for rich TUI rendering via <c>AnsiConsole.WriteException</c>.
    /// </summary>
    public Exception? Exception { get; set; }

    // ── Convenience factory helpers ──────────────────────────────────────────

    public static QueryResult Success(
        string query,
        string providerName,
        string connectionAlias,
        List<string> columns,
        IEnumerable<dynamic> rows,
        int rowCount,
        DateTimeOffset executedAt,
        TimeSpan elapsed) => new()
        {
            Query           = query,
            ProviderName    = providerName,
            ConnectionAlias = connectionAlias,
            Columns         = columns,
            Rows            = rows,
            RowCount        = rowCount,
            ExecutedAt      = executedAt,
            Elapsed         = elapsed,
            IsSuccess       = true
        };

    public static QueryResult Failure(
        string query,
        string providerName,
        string connectionAlias,
        string errorMessage,
        DateTimeOffset executedAt,
        TimeSpan elapsed) => new()
        {
            Query           = query,
            ProviderName    = providerName,
            ConnectionAlias = connectionAlias,
            Columns         = [],
            Rows            = Enumerable.Empty<dynamic>(),
            RowCount        = 0,
            ExecutedAt      = executedAt,
            Elapsed         = elapsed,
            IsSuccess       = false,
            ErrorMessage    = errorMessage,
            Exception       = null
        };
}
