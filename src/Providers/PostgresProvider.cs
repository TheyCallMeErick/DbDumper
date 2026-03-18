using System.Data;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DbDumper.Providers;

/// <summary>
/// <see cref="Core.Interfaces.IDbProvider"/> implementation for PostgreSQL
/// using <c>Npgsql</c>.
/// </summary>
public sealed class PostgresProvider : DbProviderBase
{
    public PostgresProvider(ILogger<PostgresProvider> logger) : base(logger) { }

    public override string ProviderName => "PostgreSQL";
    public override string ProviderKey  => "postgres";

    public override async Task<IDbConnection> OpenConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        await using var dataSource = dataSourceBuilder.Build();

        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return connection;
    }
}
