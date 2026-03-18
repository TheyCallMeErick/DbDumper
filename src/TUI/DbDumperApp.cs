using DbDumper.Core.Models;
using DbDumper.TUI.Models;
using DbDumper.TUI.Screens;
using DbDumper.TUI.Widgets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Spectre.Console;

namespace DbDumper.TUI;

/// <summary>
/// Application entry point and screen router.
/// Owns the main loop and delegates every UI concern to the screen classes.
/// </summary>
public sealed class DbDumperApp
{
    private readonly QueryFormScreen         _queryForm;
    private readonly ResultScreen            _resultScreen;
    private readonly SavedConnectionsScreen  _connectionsScreen;
    private readonly IConnectionStore        _store;
    private readonly DbDumperOptions         _options;
    private readonly ILogger<DbDumperApp>    _logger;

    // In-memory history shared across screens
    private readonly List<HistoryEntry> _history = [];

    public DbDumperApp(
        QueryFormScreen          queryForm,
        ResultScreen             resultScreen,
        SavedConnectionsScreen   connectionsScreen,
        IConnectionStore         store,
        IOptions<DbDumperOptions> options,
        ILogger<DbDumperApp>     logger)
    {
        _queryForm         = queryForm;
        _resultScreen      = resultScreen;
        _connectionsScreen = connectionsScreen;
        _store             = store;
        _options           = options.Value;
        _logger            = logger;
    }

    // ── Main loop ────────────────────────────────────────────────────────────

    public async Task RunAsync(CancellationToken ct = default)
    {
        // Warn only when no connections exist from any source
        if (_options.Connections.Count == 0 && _store.GetAll().Count == 0)
        {
            HeaderWidget.Render();
            AnsiConsole.Write(new Panel(
                "[yellow]Nenhuma conexão configurada em [bold]config/appsettings.json[/].[/]\n\n" +
                "Você pode adicionar conexões ad-hoc via [bold]Conexões Salvas → Adicionar[/],\n" +
                "ou editar o arquivo de configuração e reiniciar.")
            {
                Header      = new PanelHeader(" [yellow]Atenção[/] "),
                Border      = BoxBorder.Rounded,
                BorderStyle = Style.Parse("yellow")
            });
            AnsiConsole.WriteLine();
        }

        while (!ct.IsCancellationRequested)
        {
            var action = MainMenuScreen.Show(AllProfileCount(), _history.Count);

            try
            {
                switch (action)
                {
                    case MainMenuAction.NewQuery:
                        await RunNewQueryAsync(ct);
                        break;

                    case MainMenuAction.SavedConnections:
                        await _connectionsScreen.RunAsync(ct);
                        break;

                    case MainMenuAction.History:
                        // Fix: HistoryScreen now returns the selected HistoryEntry so we
                        // can re-run it directly instead of opening a blank query form.
                        var entry = new HistoryScreen(_history).Run();
                        if (entry is not null)
                            await RunRerunAsync(entry, ct);
                        break;

                    case MainMenuAction.About:
                        MainMenuScreen.ShowAbout();
                        break;

                    case MainMenuAction.Exit:
                        RenderGoodbye();
                        return;
                }
            }
            catch (OperationCanceledException)
            {
                AnsiConsole.MarkupLine("\n[yellow]  Operação cancelada.[/]");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception in application loop");
                AnsiConsole.WriteException(ex, ExceptionFormats.ShortenEverything);
                AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  ← Continuar"));
            }
        }

        RenderGoodbye();
    }

    // ── Query flows ──────────────────────────────────────────────────────────

    private async Task RunNewQueryAsync(CancellationToken ct)
    {
        var session = await _queryForm.RunAsync(ct);
        if (session is null) return;

        var result = await _resultScreen.RunAsync(session, ct);
        _history.Insert(0, result);
    }

    /// <summary>
    /// Re-runs a history entry by looking up the original connection and skipping
    /// the query form entirely.
    /// </summary>
    private async Task RunRerunAsync(HistoryEntry entry, CancellationToken ct)
    {
        var profile = FindProfile(entry.Alias);
        if (profile is null)
        {
            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine(
                $"[yellow]  Conexão [bold]{Markup.Escape(entry.Alias)}[/] não encontrada na sessão atual.[/]\n" +
                "  [dim]A conexão pode ter sido removida. Inicie uma nova consulta.[/]");
            AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  ← Continuar"));
            return;
        }

        var session = new QuerySession
        {
            Profile = profile,
            Sql     = entry.Sql,
            Title   = null,
            IsAdHoc = false
        };

        var result = await _resultScreen.RunAsync(session, ct);
        _history.Insert(0, result);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private ConnectionProfile? FindProfile(string alias) =>
        _options.Connections.FirstOrDefault(c =>
            c.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase))
        ?? _store.GetAll().FirstOrDefault(c =>
            c.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns the deduplicated count of all available connection profiles.</summary>
    private int AllProfileCount()
    {
        var configAliases = _options.Connections
            .Select(c => c.Alias)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return _options.Connections.Count
             + _store.GetAll().Count(s => !configAliases.Contains(s.Alias));
    }

    // ── Goodbye ───────────────────────────────────────────────────────────────

    private static void RenderGoodbye()
    {
        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Rule("[dim]Até logo![/]") { Style = Style.Parse("dim mediumpurple1") });
        AnsiConsole.WriteLine();
    }
}
