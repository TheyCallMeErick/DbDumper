using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using DbDumper.Infrastructure;
using DbDumper.Providers;
using DbDumper.Reports;
using DbDumper.Services;
using DbDumper.TUI;
using DbDumper.TUI.Models;
using DbDumper.TUI.Screens;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DbDumper;

/// <summary>
/// Extension methods for registering all DbDumper services into the DI container.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDbDumper(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── Options ──────────────────────────────────────────────────────────
        services.Configure<DbDumperOptions>(
            configuration.GetSection(DbDumperOptions.SectionName));

        // ── Strategy: Relational Providers ───────────────────────────────────
        services.AddSingleton<IDbProvider, SqliteProvider>();
        services.AddSingleton<IDbProvider, PostgresProvider>();
        services.AddSingleton<IDbProvider, MySqlProvider>();
        services.AddSingleton<IDbProvider, SqlServerProvider>();

        // ── Strategy: NoSQL Providers ────────────────────────────────────────
        // MongoDbProvider implements IDbProvider directly (no Dapper base)
        services.AddSingleton<IDbProvider, MongoDbProvider>();

        // ── Core services ─────────────────────────────────────────────────────
        services.AddSingleton<IQueryService, QueryService>();
        services.AddSingleton<IReportGenerator, HtmlReportGenerator>();

        // ── Persistence: JsonConnectionStore (replaces InMemoryConnectionStore) ─
        // Singleton so all screens share the same loaded file state.
        services.AddSingleton<IConnectionStore, JsonConnectionStore>();

        // ── TUI screens ───────────────────────────────────────────────────────
        services.AddTransient<QueryFormScreen>();
        services.AddTransient<ResultScreen>();
        services.AddTransient<SavedConnectionsScreen>();

        // ── App shell ─────────────────────────────────────────────────────────
        services.AddSingleton<DbDumperApp>();

        return services;
    }
}
