using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace DbDumper.Providers;

/// <summary>
/// <see cref="Core.Interfaces.IDbProvider"/> implementation for SQLite
/// using <c>Microsoft.Data.Sqlite</c>.
/// </summary>
public sealed class SqliteProvider : DbProviderBase
{
    public SqliteProvider(ILogger<SqliteProvider> logger) : base(logger) { }

    public override string ProviderName => "SQLite";
    public override string ProviderKey  => "sqlite";

    public override async Task<IDbConnection> OpenConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        // Enable WAL mode for better concurrent read performance
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL;";
        await cmd.ExecuteNonQueryAsync(cancellationToken);

        return connection;
    }
}
