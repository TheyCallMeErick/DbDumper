using DbDumper.Core.Models;

namespace DbDumper.Core.Interfaces;

/// <summary>
/// Orchestrates query execution by selecting the correct <see cref="IDbProvider"/>
/// for a given <see cref="ConnectionProfile"/>.
/// </summary>
public interface IQueryService
{
    /// <summary>
    /// Runs <paramref name="sql"/> against the database described by <paramref name="profile"/>
    /// and returns a structured <see cref="QueryResult"/>.
    /// </summary>
    Task<QueryResult> RunQueryAsync(
        ConnectionProfile profile,
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the registered <see cref="IDbProvider"/> for <paramref name="providerKey"/>,
    /// or <c>null</c> if none is registered.
    /// </summary>
    IDbProvider? GetProvider(string providerKey);

    /// <summary>All registered provider keys.</summary>
    IReadOnlyCollection<string> RegisteredProviderKeys { get; }
}
