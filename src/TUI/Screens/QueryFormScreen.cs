using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using DbDumper.TUI.Models;
using DbDumper.TUI.Widgets;
using Microsoft.Extensions.Options;
using Spectre.Console;

namespace DbDumper.TUI.Screens;

/// <summary>
/// Multi-step interactive form that collects all data needed to run a query.
/// Steps:
///   1 – Choose source  (saved connection | ad-hoc)
///   2 – Pick / configure connection
///   3 – Enter SQL
///   4 – Optional title
/// Returns a <see cref="QuerySession"/> or null if the user cancels.
/// </summary>
public sealed class QueryFormScreen
{
    private readonly IQueryService      _queryService;
    private readonly IConnectionStore   _store;
    private readonly DbDumperOptions    _options;

    public QueryFormScreen(
        IQueryService queryService,
        IConnectionStore store,
        IOptions<DbDumperOptions> options)
    {
        _queryService = queryService;
        _store        = store;
        _options      = options.Value;
    }

    public async Task<QuerySession?> RunAsync(CancellationToken ct = default)
    {
        // ── Step 1: Source ────────────────────────────────────────────────────
        HeaderWidget.Render("Nova Consulta");
        HeaderWidget.Step(1, 4, "Origem da conexão");

        var source = PromptConnectionSource();

        // ── Step 2: Connection profile ────────────────────────────────────────
        HeaderWidget.Render("Nova Consulta");
        HeaderWidget.Step(2, 4, source == ConnectionSource.SavedConnection
            ? "Selecionar conexão salva"
            : "Configurar conexão ad-hoc");

        ConnectionProfile? profile = source == ConnectionSource.SavedConnection
            ? await PromptSavedConnectionAsync(ct)
            : await PromptAdHocConnectionAsync(ct);

        if (profile is null) return null;

        // ── Step 3: SQL ───────────────────────────────────────────────────────
        HeaderWidget.Render("Nova Consulta");
        HeaderWidget.Step(3, 4, "Consulta SQL");

        var sql = PromptSql(profile);
        if (sql is null) return null;

        // ── Step 4: Title ─────────────────────────────────────────────────────
        HeaderWidget.Render("Nova Consulta");
        HeaderWidget.Step(4, 4, "Título do relatório (opcional)");

        var title = PromptTitle(profile, sql);

        return new QuerySession
        {
            Profile  = profile,
            Sql      = sql,
            Title    = title,
            IsAdHoc  = source == ConnectionSource.AdHoc
        };
    }

    // ── Step 1 ────────────────────────────────────────────────────────────────

    private ConnectionSource PromptConnectionSource()
    {
        var allProfiles = AllProfiles();

        var choices = new List<string>();

        if (allProfiles.Count > 0)
            choices.Add("  Conexão salva    [dim]Usar uma conexão já configurada[/]");

        choices.Add("  Ad-hoc           [dim]Informar provider e connection string agora[/]");

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]De onde vem a conexão?[/]")
                .PageSize(6)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(choices));

        return choice.Contains("salva") && allProfiles.Count > 0
            ? ConnectionSource.SavedConnection
            : ConnectionSource.AdHoc;
    }

    // ── Step 2a: saved ────────────────────────────────────────────────────────

    private Task<ConnectionProfile?> PromptSavedConnectionAsync(CancellationToken ct)
    {
        var profiles = AllProfiles();

        if (profiles.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]Nenhuma conexão salva. Crie uma ad-hoc.[/]");
            return Task.FromResult<ConnectionProfile?>(null);
        }

        // Build display items: "alias  (provider)"
        var items = profiles
            .Select(p => $"  [bold]{Markup.Escape(p.Alias)}[/]  [dim]({Markup.Escape(p.Provider)})[/]")
            .ToList();

        items.Add("  [dim]← Cancelar[/]");

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Selecione a conexão:[/]")
                .PageSize(12)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(items));

        if (choice.Contains("Cancelar")) return Task.FromResult<ConnectionProfile?>(null);

        // Extract alias from markup (text between first bold tags)
        var cleanChoice = Markup.Remove(choice).Trim();
        var alias       = cleanChoice.Split("  ")[0].Trim();
        var found       = profiles.FirstOrDefault(p => p.Alias == alias);

        return Task.FromResult<ConnectionProfile?>(found);
    }

    // ── Step 2b: ad-hoc ──────────────────────────────────────────────────────

    private async Task<ConnectionProfile?> PromptAdHocConnectionAsync(CancellationToken ct)
    {
        // 2b-i  Provider
        var providerKey = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Provider:[/]")
                .PageSize(6)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(
                    _queryService.RegisteredProviderKeys
                        .Select(k => $"  {k}")
                        .ToArray()))
            .Trim();

        // 2b-ii  Connection string
        AnsiConsole.MarkupLine(BuildConnectionHint(providerKey));
        AnsiConsole.WriteLine();

        var connStr = AnsiConsole.Prompt(
            new TextPrompt<string>("[bold]Connection String:[/]")
                .PromptStyle(Style.Parse("cyan"))
                .ValidationErrorMessage("[red]Connection string não pode ser vazia.[/]")
                .Validate(s => !string.IsNullOrWhiteSpace(s)));

        // 2b-iii  Test connection?
        AnsiConsole.WriteLine();
        var shouldTest = AnsiConsole.Confirm("[dim]Testar conexão antes de continuar?[/]", defaultValue: true);

        if (shouldTest)
        {
            var provider = _queryService.GetProvider(providerKey);
            if (provider is null)
            {
                AnsiConsole.MarkupLine($"[red]Provider '{providerKey}' não encontrado.[/]");
                return null;
            }

            (bool ok, string? err) result = (false, null);
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots2)
                .SpinnerStyle(Style.Parse("cyan"))
                .StartAsync("[cyan]Testando conexão…[/]",
                    async _ => result = await provider.TestConnectionAsync(connStr, ct));

            if (!result.ok)
            {
                AnsiConsole.MarkupLine($"[red]✗ Falha na conexão:[/] {Markup.Escape(result.err ?? "erro desconhecido")}");
                AnsiConsole.WriteLine();
                if (!AnsiConsole.Confirm("[yellow]Continuar mesmo assim?[/]", defaultValue: false))
                    return null;
            }
            else
            {
                AnsiConsole.MarkupLine("[green]✓ Conexão estabelecida com sucesso.[/]");
            }
        }

        // 2b-iv  Alias + save for session?
        AnsiConsole.WriteLine();
        var alias = AnsiConsole.Prompt(
            new TextPrompt<string>("[dim]Apelido para esta conexão (Enter = ad-hoc):[/]")
                .DefaultValue($"adhoc-{providerKey}-{DateTime.Now:HHmmss}")
                .PromptStyle(Style.Parse("grey")));

        var profile = new ConnectionProfile
        {
            Alias            = alias,
            Provider         = providerKey,
            ConnectionString = connStr
        };

        if (AnsiConsole.Confirm("[dim]Salvar em settings.json para uso futuro?[/]", defaultValue: true))
            _store.Add(profile);

        return profile;
    }

    // ── Step 3: SQL ───────────────────────────────────────────────────────────

    private static string? PromptSql(ConnectionProfile profile)
    {
        AnsiConsole.Write(new Panel(
            $"  [dim]Provider:[/] [bold]{Markup.Escape(profile.Provider)}[/]\n" +
            $"  [dim]Conexão: [/] [bold]{Markup.Escape(profile.Alias)}[/]")
        {
            Border      = BoxBorder.Rounded,
            BorderStyle = Style.Parse("grey23"),
            Padding     = new Padding(0, 0)
        });

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine(GetSqlHint(profile.Provider));
        AnsiConsole.WriteLine();

        var lines = new List<string>();
        while (true)
        {
            var n = lines.Count + 1;
            // Dim purple for first line, grey for continuations — signals multi-line mode
            var promptColor = n == 1 ? "mediumpurple1" : "grey";
            AnsiConsole.Markup($"[dim {promptColor}]  {n,2} │[/] ");

            var line = Console.ReadLine();

            if (line is null) break;                          // EOF / Ctrl+Z
            if (string.IsNullOrWhiteSpace(line) && lines.Count == 0) continue; // ignore leading blank
            if (string.IsNullOrWhiteSpace(line)) break;       // blank after content = submit

            lines.Add(line);
        }

        if (lines.Count > 0)
            AnsiConsole.MarkupLine($"\n[dim]  ✓ {lines.Count} linha(s) capturada(s).[/]");

        var sql = string.Join(Environment.NewLine, lines).Trim();
        return string.IsNullOrWhiteSpace(sql) ? null : sql;
    }

    // ── Step 4: Title ─────────────────────────────────────────────────────────

    private static string? PromptTitle(ConnectionProfile profile, string sql)
    {
        // Show a compact preview of what will be executed
        AnsiConsole.Write(new Panel(Markup.Escape(sql.Length > 200 ? sql[..197] + "…" : sql))
        {
            Header      = new PanelHeader(" [dim]SQL[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = Style.Parse("grey23"),
            Padding     = new Padding(1, 0)
        });

        AnsiConsole.WriteLine();

        var title = AnsiConsole.Prompt(
            new TextPrompt<string>("[dim]Título do relatório HTML[/] [grey](Enter para usar padrão)[/][dim]:[/]")
                .DefaultValue($"Relatório — {profile.Alias}")
                .PromptStyle(Style.Parse("grey")));

        return string.IsNullOrWhiteSpace(title) ? null : title;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private List<ConnectionProfile> AllProfiles()
    {
        var list = new List<ConnectionProfile>(_options.Connections);
        list.AddRange(_store.GetAll()
            .Where(s => !_options.Connections.Any(c =>
                c.Alias.Equals(s.Alias, StringComparison.OrdinalIgnoreCase))));
        return list;
    }

    private static string BuildConnectionHint(string providerKey) => providerKey.ToLower() switch
    {
        "sqlite"    => "[dim]Exemplo:[/] [grey]Data Source=./meu-banco.db[/]",
        "postgres"  => "[dim]Exemplo:[/] [grey]Host=localhost;Database=mydb;Username=user;Password=pass[/]",
        "mysql"     => "[dim]Exemplo:[/] [grey]Server=localhost;Database=mydb;Uid=root;Pwd=secret;[/]",
        "sqlserver" => "[dim]Exemplo:[/] [grey]Server=localhost;Database=mydb;User Id=sa;Password=secret;TrustServerCertificate=True[/]",
        "mongodb"   => "[dim]Exemplo:[/] [grey]mongodb://localhost:27017/mydb[/]\n" +
                       "           [dim]Com auth:[/] [grey]mongodb://user:pass@host:27017/mydb[/]\n" +
                       "           [dim]Separador de banco:[/] [grey]mongodb://host:27017|mydb[/]",
        _           => "[dim]Informe a connection string do provider.[/]"
    };

    /// <summary>
    /// Returns the input hint text for the SQL / query editor.
    /// MongoDB shows a JSON descriptor guide; all others show a SQL hint.
    /// </summary>
    private static string GetSqlHint(string providerKey)
    {
        if (providerKey.ToLower() == "mongodb")
            return
                "[dim]Para MongoDB, informe um [bold]JSON descriptor[/]. " +
                "Linha em branco [bold]finaliza[/]. [grey]Ctrl+C[/] para cancelar.\n" +
                "  Busca simples:  [grey]{ \"collection\": \"users\" }[/]\n" +
                "  Com filtro:     [grey]{ \"collection\": \"orders\", \"filter\": { \"status\": \"active\" }, \"limit\": 100 }[/]\n" +
                "  Pipeline:       [grey]{ \"collection\": \"sales\", \"pipeline\": [{ \"$group\": { \"_id\": \"$region\", \"total\": { \"$sum\": \"$amount\" } } }] }[/]\n" +
                "  Listar coleções:[grey]{ \"listCollections\": true }[/]\n" +
                "  Nome da coleção:[grey]users[/][/]";

        return "[dim]Digite o SQL abaixo. " +
               "Linha em branco [bold]finaliza[/] a entrada. " +
               "[grey]Ctrl+C[/] para cancelar.[/]";
    }
}
