using DbDumper.Core.Exceptions;
using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DbDumper.Services;

/// <summary>
/// Orchestrates query execution by resolving the correct <see cref="IDbProvider"/>
/// for a given <see cref="ConnectionProfile"/> and delegating the actual work.
/// Throws typed <see cref="DbDumperException"/> subclasses for domain errors.
/// </summary>
public sealed class QueryService : IQueryService
{
    private readonly Dictionary<string, IDbProvider> _providers;
    private readonly DbDumperOptions                  _options;
    private readonly ILogger<QueryService>            _logger;

    public QueryService(
        IEnumerable<IDbProvider> providers,
        IOptions<DbDumperOptions> options,
        ILogger<QueryService> logger)
    {
        _options   = options.Value;
        _logger    = logger;
        _providers = providers.ToDictionary(
            p => p.ProviderKey,
            p => p,
            StringComparer.OrdinalIgnoreCase);
    }

    // ── IQueryService ────────────────────────────────────────────────────────

    public IReadOnlyCollection<string> RegisteredProviderKeys => _providers.Keys;

    public IDbProvider? GetProvider(string providerKey)
        => _providers.GetValueOrDefault(providerKey);

    public async Task<QueryResult> RunQueryAsync(
        ConnectionProfile profile,
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        if (!_providers.TryGetValue(profile.Provider, out var provider))
        {
            var ex = new UnknownProviderException(profile.Provider, _providers.Keys);
            _logger.LogError(ex, "Unknown provider '{Key}'", profile.Provider);

            var _qr = QueryResult.Failure(
                sql, profile.Provider, profile.Alias,
                ex.Message, DateTimeOffset.UtcNow, TimeSpan.Zero);
            _qr.Exception = ex;
            return _qr;
        }

        try
        {
            return await provider.ExecuteQueryAsync(
                profile,
                sql,
                parameters,
                _options.QueryTimeoutSeconds,
                cancellationToken);
        }
        catch (DbDumperException ex)
        {
            _logger.LogError(ex, "Domain error during query on '{Alias}'", profile.Alias);
            var _qr = QueryResult.Failure(
                sql, provider.ProviderName, profile.Alias,
                ex.Message, DateTimeOffset.UtcNow, TimeSpan.Zero);
            _qr.Exception = ex;
            return _qr;
        }
    }
}
