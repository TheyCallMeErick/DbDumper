namespace DbDumper.Core.Exceptions;

/// <summary>Base for all DbDumper domain exceptions.</summary>
public class DbDumperException : Exception
{
    public DbDumperException(string message) : base(message) { }
    public DbDumperException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Thrown when a SQL statement contains a syntax or semantic error.</summary>
public sealed class SqlExecutionException : DbDumperException
{
    public string ProviderName  { get; }
    public string Alias         { get; }
    public string Sql           { get; }

    public SqlExecutionException(
        string providerName, string alias, string sql, Exception inner)
        : base($"[{providerName}] SQL error on '{alias}': {inner.Message}", inner)
    {
        ProviderName = providerName;
        Alias        = alias;
        Sql          = sql;
    }
}

/// <summary>Thrown when a database connection cannot be established.</summary>
public sealed class ConnectionException : DbDumperException
{
    public string ProviderName    { get; }
    public string ConnectionAlias { get; }

    public ConnectionException(string providerName, string alias, Exception inner)
        : base($"[{providerName}] Cannot connect to '{alias}': {inner.Message}", inner)
    {
        ProviderName    = providerName;
        ConnectionAlias = alias;
    }
}

/// <summary>Thrown when a query times out.</summary>
public sealed class QueryTimeoutException : DbDumperException
{
    public int TimeoutSeconds { get; }

    public QueryTimeoutException(string alias, int timeoutSeconds, Exception inner)
        : base($"Query on '{alias}' timed out after {timeoutSeconds}s.", inner)
        => TimeoutSeconds = timeoutSeconds;
}

/// <summary>Thrown when a MongoDB query descriptor JSON is invalid.</summary>
public sealed class MongoQueryParseException : DbDumperException
{
    public MongoQueryParseException(string details)
        : base($"Invalid MongoDB query descriptor: {details}") { }
}

/// <summary>Thrown when no provider is registered for the requested key.</summary>
public sealed class UnknownProviderException : DbDumperException
{
    public string RequestedKey      { get; }
    public IEnumerable<string> Known { get; }

    public UnknownProviderException(string key, IEnumerable<string> known)
        : base($"No provider registered for key '{key}'. Known: {string.Join(", ", known)}")
    {
        RequestedKey = key;
        Known        = known;
    }
}
