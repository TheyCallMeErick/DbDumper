using System.Data;
using DbDumper.Core.Models;

namespace DbDumper.Core.Interfaces;

/// <summary>
/// Strategy interface for database providers.
/// Each concrete implementation handles connection creation and query execution
/// for a specific database engine.
/// </summary>
public interface IDbProvider
{
    /// <summary>
    /// Human-readable provider name shown in logs and reports (e.g., "SQLite", "PostgreSQL").
    /// </summary>
    string ProviderName { get; }

    /// <summary>
    /// The provider key used in configuration (e.g., "sqlite", "postgres").
    /// Must be lowercase and match the value in <c>appsettings.json</c>.
    /// </summary>
    string ProviderKey { get; }

    /// <summary>
    /// Opens and returns a ready-to-use <see cref="IDbConnection"/> for the given connection string.
    /// The caller is responsible for disposing the connection.
    /// </summary>
    /// <param name="connectionString">Provider-specific connection string.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IDbConnection> OpenConnectionAsync(string connectionString, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a SQL query and returns a typed <see cref="QueryResult"/>.
    /// </summary>
    /// <param name="profile">The connection profile to use.</param>
    /// <param name="sql">Raw SQL to execute.</param>
    /// <param name="parameters">Optional Dapper parameter object or dictionary.</param>
    /// <param name="timeoutSeconds">Query execution timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<QueryResult> ExecuteQueryAsync(
        ConnectionProfile profile,
        string sql,
        object? parameters = null,
        int timeoutSeconds = 30,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tests the connection defined by <paramref name="connectionString"/>.
    /// Returns <c>true</c> if a connection can be established, <c>false</c> otherwise.
    /// </summary>
    Task<(bool Success, string? ErrorMessage)> TestConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default);
}
