using System.Text.Json;
using DbDumper.Core.Models;
using DbDumper.TUI.Models;
using Microsoft.Extensions.Logging;

namespace DbDumper.Infrastructure;

/// <summary>
/// <see cref="IConnectionStore"/> implementation that persists connections
/// to a <c>settings.json</c> file in the application's base directory.
///
/// Thread-safe for single-process sequential TUI use (no locking needed).
/// The file is loaded eagerly on first access and saved after every mutation.
/// </summary>
public sealed class JsonConnectionStore : IConnectionStore
{
    // ── Constants ─────────────────────────────────────────────────────────────
    private static readonly string SettingsPath =
        Path.Combine(AppContext.BaseDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented                  = true,
        PropertyNameCaseInsensitive    = true,
        Encoder                        = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // ── State ─────────────────────────────────────────────────────────────────
    private readonly ILogger<JsonConnectionStore> _logger;
    private SettingsFile _settings = null!;      // lazy-loaded
    private bool         _loaded   = false;

    public JsonConnectionStore(ILogger<JsonConnectionStore> logger)
        => _logger = logger;

    // ── IConnectionStore ──────────────────────────────────────────────────────

    public IReadOnlyList<ConnectionProfile> GetAll()
    {
        EnsureLoaded();
        return _settings.Connections
            .Select(ToProfile)
            .ToList()
            .AsReadOnly();
    }

    public void Add(ConnectionProfile profile)
    {
        EnsureLoaded();

        if (_settings.Connections.Any(c =>
                c.Alias.Equals(profile.Alias, StringComparison.OrdinalIgnoreCase)))
            return;                              // already present — no duplicate

        _settings.Connections.Add(new PersistedConnection
        {
            Alias            = profile.Alias,
            Provider         = profile.Provider,
            ConnectionString = profile.ConnectionString,
            AddedAt          = DateTimeOffset.UtcNow.ToString("o")
        });

        Persist();
    }

    public void Remove(string alias)
    {
        EnsureLoaded();
        var removed = _settings.Connections.RemoveAll(c =>
            c.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));

        if (removed > 0) Persist();
    }

    public bool Exists(string alias)
    {
        EnsureLoaded();
        return _settings.Connections.Any(c =>
            c.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Updates the note attached to a persisted connection.
    /// No-op if the alias is not found.
    /// </summary>
    public void SetNote(string alias, string note)
    {
        EnsureLoaded();
        var entry = _settings.Connections
            .FirstOrDefault(c => c.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));
        if (entry is null) return;
        entry.Note = note;
        Persist();
    }

    /// <summary>Returns the absolute path of the settings file.</summary>
    public static string FilePath => SettingsPath;

    // ── Load / Save ───────────────────────────────────────────────────────────

    private void EnsureLoaded()
    {
        if (_loaded) return;

        if (File.Exists(SettingsPath))
        {
            try
            {
                var json = File.ReadAllText(SettingsPath);
                _settings = JsonSerializer.Deserialize<SettingsFile>(json, JsonOpts)
                            ?? new SettingsFile();
                _logger.LogDebug("Loaded {Count} connection(s) from {Path}",
                    _settings.Connections.Count, SettingsPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Could not parse {Path} — starting with empty store.", SettingsPath);
                _settings = new SettingsFile();
            }
        }
        else
        {
            _settings = new SettingsFile();
            _logger.LogDebug("No settings.json found — starting with empty store.");
        }

        _loaded = true;
    }

    private void Persist()
    {
        try
        {
            _settings.LastSaved = DateTimeOffset.UtcNow.ToString("o");
            var json = JsonSerializer.Serialize(_settings, JsonOpts);
            File.WriteAllText(SettingsPath, json);
            _logger.LogDebug("Saved {Count} connection(s) to {Path}",
                _settings.Connections.Count, SettingsPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist settings to {Path}", SettingsPath);
        }
    }

    // ── Mapping ───────────────────────────────────────────────────────────────

    private static ConnectionProfile ToProfile(PersistedConnection c) => new()
    {
        Alias            = c.Alias,
        Provider         = c.Provider,
        ConnectionString = c.ConnectionString
    };
}
