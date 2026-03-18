using System.Data;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace DbDumper.Providers;

/// <summary>
/// <see cref="Core.Interfaces.IDbProvider"/> for MySQL / MariaDB via MySqlConnector.
/// MySqlConnector is fully async-native and ADO.NET 2.0 compliant.
/// </summary>
public sealed class MySqlProvider : DbProviderBase
{
    public MySqlProvider(ILogger<MySqlProvider> logger) : base(logger) { }

    public override string ProviderName => "MySQL";
    public override string ProviderKey  => "mysql";

    public override async Task<IDbConnection> OpenConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        // AllowUserVariables lets SET @var queries work without extra config
        var builder = new MySqlConnectionStringBuilder(connectionString)
        {
            AllowUserVariables = true,
            UseAffectedRows    = false,   // match standard COUNT(*) semantics
        };

        var connection = new MySqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
