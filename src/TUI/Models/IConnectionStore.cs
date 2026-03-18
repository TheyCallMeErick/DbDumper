using DbDumper.Core.Models;

namespace DbDumper.TUI.Models;

/// <summary>
/// Runtime store for ad-hoc connections added during the session
/// (separate from appsettings.json static profiles).
/// </summary>
public interface IConnectionStore
{
    IReadOnlyList<ConnectionProfile> GetAll();
    void Add(ConnectionProfile profile);
    void Remove(string alias);
    bool Exists(string alias);
}

public sealed class InMemoryConnectionStore : IConnectionStore
{
    private readonly List<ConnectionProfile> _profiles = [];

    public IReadOnlyList<ConnectionProfile> GetAll() => _profiles.AsReadOnly();

    public void Add(ConnectionProfile profile)
    {
        if (!_profiles.Any(p => p.Alias.Equals(profile.Alias, StringComparison.OrdinalIgnoreCase)))
            _profiles.Add(profile);
    }

    public void Remove(string alias)
        => _profiles.RemoveAll(p => p.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));

    public bool Exists(string alias)
        => _profiles.Any(p => p.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));
}
