using System.Text.Json.Serialization;

namespace DbDumper.Infrastructure;

/// <summary>
/// Root model written to / read from <c>settings.json</c>.
/// Kept deliberately flat so the file is human-editable.
/// </summary>
public sealed class SettingsFile
{
    /// <summary>Saved connection profiles.</summary>
    [JsonPropertyName("connections")]
    public List<PersistedConnection> Connections { get; set; } = [];

    /// <summary>Timestamp of the last save (informational).</summary>
    [JsonPropertyName("lastSaved")]
    public string LastSaved { get; set; } = "";
}

/// <summary>
/// One saved connection entry.
/// The connection string is stored as-is (plain text).
/// Users who need encryption should use OS credential managers.
/// </summary>
public sealed class PersistedConnection
{
    [JsonPropertyName("alias")]
    public required string Alias { get; set; }

    [JsonPropertyName("provider")]
    public required string Provider { get; set; }

    [JsonPropertyName("connectionString")]
    public required string ConnectionString { get; set; }

    /// <summary>Free-form note shown in the connection list.</summary>
    [JsonPropertyName("note")]
    public string Note { get; set; } = "";

    /// <summary>UTC timestamp when this connection was first saved.</summary>
    [JsonPropertyName("addedAt")]
    public string AddedAt { get; set; } = DateTimeOffset.UtcNow.ToString("o");
}
