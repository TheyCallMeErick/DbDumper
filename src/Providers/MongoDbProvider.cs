using System.Data;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbDumper.Core.Exceptions;
using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;

namespace DbDumper.Providers;

/// <summary>
/// <see cref="IDbProvider"/> implementation for MongoDB.
///
/// Because MongoDB is document-oriented (NoSQL), it does NOT use Dapper or ADO.NET.
/// The "sql" parameter received from the TUI is interpreted as a JSON
/// <see cref="MongoQueryDescriptor"/> that is translated to MongoDB driver calls.
///
/// The provider inherits <see cref="IDbProvider"/> so it integrates transparently
/// with the existing <see cref="Core.Services.QueryService"/> and TUI screens.
/// <see cref="OpenConnectionAsync"/> returns a sentinel connection object;
/// actual connectivity is managed by <see cref="MongoClient"/> internally.
/// </summary>
public sealed class MongoDbProvider : IDbProvider
{
    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling         = JsonCommentHandling.Skip,
        AllowTrailingCommas         = true,
    };

    private static readonly JsonWriterSettings _bsonWriterSettings = new()
    {
        OutputMode = JsonOutputMode.RelaxedExtendedJson
    };

    private readonly ILogger<MongoDbProvider> _logger;

    public MongoDbProvider(ILogger<MongoDbProvider> logger) => _logger = logger;

    public string ProviderName => "MongoDB";
    public string ProviderKey  => "mongodb";

    // ── IDbProvider: OpenConnection is a no-op for Mongo (driver manages pool) ─

    public Task<IDbConnection> OpenConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            "MongoDbProvider manages its own connection pool. " +
            "Use ExecuteQueryAsync directly.");

    // ── IDbProvider: TestConnection ──────────────────────────────────────────

    public async Task<(bool Success, string? ErrorMessage)> TestConnectionAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var (client, dbName) = ParseConnectionString(connectionString);
            var db     = client.GetDatabase(dbName);
            var cursor = await db.ListCollectionNamesAsync(
                cancellationToken: cancellationToken);
            await cursor.MoveNextAsync(cancellationToken);
            return (true, null);
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    // ── IDbProvider: ExecuteQuery ────────────────────────────────────────────

    public async Task<QueryResult> ExecuteQueryAsync(
        ConnectionProfile profile,
        string sql,                          // JSON MongoQueryDescriptor
        object? parameters = null,
        int timeoutSeconds = 30,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var sw        = Stopwatch.StartNew();

        _logger.LogInformation("[MongoDB] Executing on '{Alias}'…", profile.Alias);

        try
        {
            var descriptor = ParseDescriptor(sql);
            var (client, dbName) = ParseConnectionString(profile.ConnectionString);
            var db = client.GetDatabase(dbName);

            List<string> columns;
            IEnumerable<dynamic> rows;
            int rowCount;

            if (descriptor.ListCollections)
            {
                (columns, rows, rowCount) = await ListCollectionsAsync(db, cancellationToken);
            }
            else if (descriptor.Collection is null)
            {
                throw new MongoQueryParseException("'collection' field is required.");
            }
            else if (descriptor.IsAggregation)
            {
                (columns, rows, rowCount) = await RunAggregateAsync(
                    db, descriptor, timeoutSeconds, cancellationToken);
            }
            else
            {
                (columns, rows, rowCount) = await RunFindAsync(
                    db, descriptor, timeoutSeconds, cancellationToken);
            }

            sw.Stop();
            _logger.LogInformation(
                "[MongoDB] Done in {Ms}ms — {Rows} doc(s), {Cols} field(s).",
                sw.ElapsedMilliseconds, rowCount, columns.Count);

            return QueryResult.Success(
                query:           sql,
                providerName:    ProviderName,
                connectionAlias: profile.Alias,
                columns:         columns,
                rows:            rows,
                rowCount:        rowCount,
                executedAt:      startedAt,
                elapsed:         sw.Elapsed);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            _logger.LogWarning("[MongoDB] Query cancelled.");
            return QueryResult.Failure(sql, ProviderName, profile.Alias,
                "Consulta cancelada pelo usuário.", startedAt, sw.Elapsed);
        }
        catch (MongoQueryParseException ex)
        {
            sw.Stop();
            _logger.LogError(ex, "[MongoDB] Parse error");
            var _qr = QueryResult.Failure(sql, ProviderName, profile.Alias,
                ex.Message, startedAt, sw.Elapsed);
            _qr.Exception = ex;
            return _qr;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "[MongoDB] Error on '{Alias}'", profile.Alias);
            var _qr = QueryResult.Failure(sql, ProviderName, profile.Alias,
                ex.Message, startedAt, sw.Elapsed);
            _qr.Exception = ex;
            return _qr;
        }
    }

    // ── Query runners ─────────────────────────────────────────────────────────

    private static async Task<(List<string>, IEnumerable<dynamic>, int)>
        ListCollectionsAsync(IMongoDatabase db, CancellationToken ct)
    {
        var cursor = await db.ListCollectionNamesAsync(cancellationToken: ct);
        var names  = await cursor.ToListAsync(ct);

        var rows = names
            .Select(n => (dynamic)new Dictionary<string, object?> { ["name"] = n })
            .ToList();

        return (["name"], rows, rows.Count);
    }

    private static async Task<(List<string>, IEnumerable<dynamic>, int)>
        RunFindAsync(
            IMongoDatabase db,
            MongoQueryDescriptor descriptor,
            int timeoutSeconds,
            CancellationToken ct)
    {
        var collection = db.GetCollection<BsonDocument>(descriptor.Collection!);

        var filter     = descriptor.Filter is not null
            ? BsonDocument.Parse(ToJson(descriptor.Filter))
            : new BsonDocument();

        var findOpts = new FindOptions<BsonDocument>
        {
            MaxTime = TimeSpan.FromSeconds(timeoutSeconds),
            Limit   = descriptor.Limit > 0 ? descriptor.Limit : null,
            Skip    = descriptor.Skip > 0  ? descriptor.Skip  : null,
        };

        if (descriptor.Projection is not null)
            findOpts.Projection = BsonDocument.Parse(ToJson(descriptor.Projection));

        if (descriptor.Sort is not null)
            findOpts.Sort = BsonDocument.Parse(ToJson(descriptor.Sort));

        var cursor   = await collection.FindAsync(filter, findOpts, ct);
        var bsonDocs = await cursor.ToListAsync(ct);
        return FlattenBsonDocuments(bsonDocs);
    }

    private static async Task<(List<string>, IEnumerable<dynamic>, int)>
        RunAggregateAsync(
            IMongoDatabase db,
            MongoQueryDescriptor descriptor,
            int timeoutSeconds,
            CancellationToken ct)
    {
        var collection = db.GetCollection<BsonDocument>(descriptor.Collection!);

        var stages = descriptor.Pipeline!
            .Select(s => BsonDocument.Parse(ToJson(s)))
            .ToList<BsonDocument>();

        var pipeline = new BsonDocumentStagePipelineDefinition<BsonDocument, BsonDocument>(stages);
        var opts     = new AggregateOptions { MaxTime = TimeSpan.FromSeconds(timeoutSeconds) };

        var cursor   = await collection.AggregateAsync(pipeline, opts, ct);
        var bsonDocs = await cursor.ToListAsync(ct);
        return FlattenBsonDocuments(bsonDocs);
    }

    // ── BSON → dynamic rows ───────────────────────────────────────────────────

    private static (List<string>, IEnumerable<dynamic>, int)
        FlattenBsonDocuments(List<BsonDocument> docs)
    {
        if (docs.Count == 0)
            return ([], Enumerable.Empty<dynamic>(), 0);

        // Union of all field names across first 50 docs for column detection
        var columns = docs
            .Take(50)
            .SelectMany(d => d.Names)
            .Distinct()
            .ToList();

        var rows = docs.Select(doc =>
        {
            var dict = new Dictionary<string, object?>();
            foreach (var col in columns)
            {
                if (doc.TryGetValue(col, out var bsonVal))
                    dict[col] = BsonValueToClr(bsonVal);
                else
                    dict[col] = null;
            }
            return (dynamic)dict;
        });

        return (columns, rows.ToList(), docs.Count);
    }

    private static object? BsonValueToClr(BsonValue v) => v.BsonType switch
    {
        BsonType.Null      => null,
        BsonType.Boolean   => v.AsBoolean,
        BsonType.Int32     => v.AsInt32,
        BsonType.Int64     => v.AsInt64,
        BsonType.Double    => v.AsDouble,
        BsonType.Decimal128=> v.AsDecimal128.ToString(),
        BsonType.DateTime  => v.ToUniversalTime().ToString("o"),
        BsonType.ObjectId  => v.AsObjectId.ToString(),
        BsonType.Array     => v.AsBsonArray.ToJson(_bsonWriterSettings),
        BsonType.Document  => v.AsBsonDocument.ToJson(_bsonWriterSettings),
        _                  => v.ToString()
    };

    // ── Connection string parsing ─────────────────────────────────────────────

    /// <summary>
    /// Parses a MongoDB connection string. Accepts:
    /// - Standard URI:  <c>mongodb://user:pass@host/dbname</c>
    /// - With db query: <c>mongodb://host/dbname?authSource=admin</c>
    /// - Explicit db:   <c>mongodb://host|dbname</c> (DbDumper extension)
    /// </summary>
    private static (IMongoClient Client, string DbName) ParseConnectionString(string cs)
    {
        string connStr = cs;
        string dbName;

        // DbDumper extension: "mongodb://host|mydb"
        if (cs.Contains('|'))
        {
            var parts = cs.Split('|', 2);
            connStr = parts[0].Trim();
            dbName  = parts[1].Trim();
        }
        else
        {
            // Extract database from URI path
            var url = new MongoUrl(cs);
            dbName  = url.DatabaseName ?? "test";
        }

        var settings = MongoClientSettings.FromConnectionString(connStr);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(10);
        settings.ConnectTimeout         = TimeSpan.FromSeconds(10);

        return (new MongoClient(settings), dbName);
    }

    // ── Descriptor parsing ────────────────────────────────────────────────────

    private static MongoQueryDescriptor ParseDescriptor(string json)
    {
        json = json.Trim();

        // Shortcut: bare collection name like "users"
        if (!json.StartsWith('{'))
            return new MongoQueryDescriptor { Collection = json };

        try
        {
            var descriptor = JsonSerializer.Deserialize<MongoQueryDescriptor>(json, _jsonOpts);
            return descriptor ?? throw new MongoQueryParseException("Descriptor is null.");
        }
        catch (JsonException ex)
        {
            throw new MongoQueryParseException($"JSON parse error: {ex.Message}");
        }
    }

    private static string ToJson(object obj)
        => JsonSerializer.Serialize(obj);
}
