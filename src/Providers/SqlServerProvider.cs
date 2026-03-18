using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace DbDumper.Providers;

/// <summary>
/// <see cref="Core.Interfaces.IDbProvider"/> for Microsoft SQL Server / Azure SQL
/// via <c>Microsoft.Data.SqlClient</c>.
/// Supports Windows Auth, SQL Auth, and Azure AD authentication
/// via the connection string (<c>Authentication=Active Directory Interactive</c>).
/// </summary>
public sealed class SqlServerProvider : DbProviderBase
{
    public SqlServerProvider(ILogger<SqlServerProvider> logger) : base(logger) { }

    public override string ProviderName => "SQL Server";
    public override string ProviderKey  => "sqlserver";

    public override async Task<IDbConnection> OpenConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
