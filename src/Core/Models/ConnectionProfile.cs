namespace DbDumper.Core.Models;

/// <summary>
/// Represents a named database connection profile loaded from configuration.
/// </summary>
public sealed class ConnectionProfile
{
    /// <summary>Human-readable alias shown in the TUI (e.g., "prod-postgres", "local-sqlite").</summary>
    public required string Alias { get; init; }

    /// <summary>The provider type key: "sqlite" | "postgres".</summary>
    public required string Provider { get; init; }

    /// <summary>The raw connection string.</summary>
    public required string ConnectionString { get; init; }
}

/// <summary>
/// Root configuration section for DbDumper.
/// </summary>
public sealed class DbDumperOptions
{
    public const string SectionName = "DbDumper";

    public List<ConnectionProfile> Connections { get; init; } = [];

    /// <summary>Default output directory for generated HTML reports.</summary>
    public string ReportsOutputPath { get; init; } = "./reports";

    /// <summary>Default query timeout in seconds.</summary>
    public int QueryTimeoutSeconds { get; init; } = 30;
}
