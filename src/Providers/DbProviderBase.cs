using System.Data;
using System.Diagnostics;
using Dapper;
using DbDumper.Core.Exceptions;
using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using Microsoft.Extensions.Logging;

namespace DbDumper.Providers;

/// <summary>
/// Abstract base for all relational <see cref="IDbProvider"/> implementations.
/// Centralises Dapper query execution, typed error handling, and column extraction.
/// </summary>
public abstract class DbProviderBase : IDbProvider
{
    protected readonly ILogger Logger;

    protected DbProviderBase(ILogger logger) => Logger = logger;

    public abstract string ProviderName { get; }
    public abstract string ProviderKey  { get; }

    public abstract Task<IDbConnection> OpenConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default);

    // ── Shared query execution ───────────────────────────────────────────────

    public async Task<QueryResult> ExecuteQueryAsync(
        ConnectionProfile profile,
        string sql,
        object? parameters = null,
        int timeoutSeconds = 30,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var sw        = Stopwatch.StartNew();

        Logger.LogInformation("[{Provider}] Executing on '{Alias}'…", ProviderName, profile.Alias);

        IDbConnection? connection = null;
        try
        {
            // ── (A) Connection errors ─────────────────────────────────────────
            try
            {
                connection = await OpenConnectionAsync(profile.ConnectionString, cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                sw.Stop();
                throw new ConnectionException(ProviderName, profile.Alias, ex);
            }

            // ── (B) SQL execution errors ──────────────────────────────────────
            List<dynamic> rawRows;
            try
            {
                rawRows = (await connection.QueryAsync(
                    sql,
                    parameters,
                    commandTimeout: timeoutSeconds)).ToList();
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (IsTimeoutException(ex))
            {
                sw.Stop();
                throw new QueryTimeoutException(profile.Alias, timeoutSeconds, ex);
            }
            catch (Exception ex)
            {
                sw.Stop();
                throw new SqlExecutionException(ProviderName, profile.Alias, sql, ex);
            }

            sw.Stop();
            var columns  = ExtractColumns(rawRows);
            var rowCount = rawRows.Count;

            Logger.LogInformation(
                "[{Provider}] Done in {Ms}ms — {Rows} row(s), {Cols} col(s).",
                ProviderName, sw.ElapsedMilliseconds, rowCount, columns.Count);

            return QueryResult.Success(
                query:           sql,
                providerName:    ProviderName,
                connectionAlias: profile.Alias,
                columns:         columns,
                rows:            rawRows.Cast<dynamic>(),
                rowCount:        rowCount,
                executedAt:      startedAt,
                elapsed:         sw.Elapsed);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            Logger.LogWarning("[{Provider}] Query cancelled.", ProviderName);
            return QueryResult.Failure(sql, ProviderName, profile.Alias,
                "Consulta cancelada pelo usuário.", startedAt, sw.Elapsed);
        }
        catch (DbDumperException ex)
        {
            // Already a typed domain exception — log and convert to Failure
            Logger.LogError(ex, "[{Provider}] {Msg}", ProviderName, ex.Message);
            var _qr = QueryResult.Failure(sql, ProviderName, profile.Alias,
                ex.Message, startedAt, sw.Elapsed);
            _qr.Exception = ex;
            return _qr;
        }
        catch (Exception ex)
        {
            sw.Stop();
            Logger.LogError(ex, "[{Provider}] Unexpected error on '{Alias}'.", ProviderName, profile.Alias);
            var _qr = QueryResult.Failure(sql, ProviderName, profile.Alias,
                ex.Message, startedAt, sw.Elapsed);
            _qr.Exception = ex;
            return _qr;
        }
        finally
        {
            if (connection is IAsyncDisposable ad)
                await ad.DisposeAsync();
            else
                connection?.Dispose();
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> TestConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var conn = await OpenConnectionAsync(connectionString, cancellationToken);
            if (conn is IAsyncDisposable ad) await ad.DisposeAsync();
            else conn.Dispose();
            return (true, null);
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static List<string> ExtractColumns(IReadOnlyList<dynamic> rows)
    {
        if (rows.Count == 0) return [];
        if (rows[0] is IDictionary<string, object> dict) return [.. dict.Keys];
        Type rowType = rows[0].GetType();
        return rowType.GetProperties().Select(p => p.Name).ToList();
    }

    /// <summary>
    /// Heuristic: detect timeout exceptions across different providers by
    /// message content since they don't share a common base type.
    /// </summary>
    private static bool IsTimeoutException(Exception ex)
    {
        var msg = ex.Message.ToLowerInvariant();
        return msg.Contains("timeout") || msg.Contains("timed out") ||
               ex.GetType().Name.Contains("Timeout", StringComparison.OrdinalIgnoreCase);
    }
}
