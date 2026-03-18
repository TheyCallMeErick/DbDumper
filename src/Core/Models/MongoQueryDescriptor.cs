using System.Text.Json.Serialization;

namespace DbDumper.Core.Models;

/// <summary>
/// Describes a MongoDB query in a structured, human-writable JSON format.
///
/// Users enter this JSON string in the SQL prompt when using the MongoDB provider.
/// DbDumper parses it and translates to a MongoDB find / aggregate call.
///
/// Minimal example (fetch all docs):
/// <code>
/// { "collection": "users" }
/// </code>
///
/// Find with filter and projection:
/// <code>
/// {
///   "collection": "orders",
///   "filter":     { "status": "shipped" },
///   "projection": { "customerId": 1, "total": 1, "_id": 0 },
///   "sort":       { "total": -1 },
///   "limit":      100,
///   "skip":       0
/// }
/// </code>
///
/// Aggregation pipeline:
/// <code>
/// {
///   "collection": "sales",
///   "pipeline": [
///     { "$match":  { "year": 2024 } },
///     { "$group":  { "_id": "$region", "total": { "$sum": "$amount" } } },
///     { "$sort":   { "total": -1 } }
///   ]
/// }
/// </code>
///
/// List collections (no collection required):
/// <code>
/// { "listCollections": true }
/// </code>
/// </summary>
public sealed class MongoQueryDescriptor
{
    /// <summary>Target collection name. Required unless <see cref="ListCollections"/> is true.</summary>
    [JsonPropertyName("collection")]
    public string? Collection { get; set; }

    /// <summary>MongoDB filter document as a JSON object. Defaults to {} (match all).</summary>
    [JsonPropertyName("filter")]
    public object? Filter { get; set; }

    /// <summary>Fields to include/exclude. Omit for all fields.</summary>
    [JsonPropertyName("projection")]
    public object? Projection { get; set; }

    /// <summary>Sort specification, e.g. <c>{ "createdAt": -1 }</c>.</summary>
    [JsonPropertyName("sort")]
    public object? Sort { get; set; }

    /// <summary>Maximum documents to return. Defaults to 1000.</summary>
    [JsonPropertyName("limit")]
    public int Limit { get; set; } = 1000;

    /// <summary>Documents to skip (for pagination).</summary>
    [JsonPropertyName("skip")]
    public int Skip { get; set; } = 0;

    /// <summary>
    /// Aggregation pipeline stages. When present, <see cref="Filter"/>,
    /// <see cref="Projection"/> and <see cref="Sort"/> are ignored.
    /// </summary>
    [JsonPropertyName("pipeline")]
    public List<object>? Pipeline { get; set; }

    /// <summary>
    /// When true, lists all collection names in the database and ignores other fields.
    /// </summary>
    [JsonPropertyName("listCollections")]
    public bool ListCollections { get; set; }

    /// <summary>Whether <see cref="Pipeline"/> takes precedence over find fields.</summary>
    public bool IsAggregation => Pipeline is { Count: > 0 };
}
