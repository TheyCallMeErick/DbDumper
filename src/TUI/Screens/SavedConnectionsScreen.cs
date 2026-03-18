using DbDumper.Core.Interfaces;
using DbDumper.Infrastructure;
using DbDumper.Core.Models;
using DbDumper.TUI.Models;
using DbDumper.TUI.Widgets;
using Microsoft.Extensions.Options;
using Spectre.Console;

namespace DbDumper.TUI.Screens;

/// <summary>
/// "Conexões Salvas" screen: lists all connections (from config + session store),
/// allows testing, removing ad-hoc ones, and adding new ones.
/// </summary>
public sealed class SavedConnectionsScreen
{
    private readonly IConnectionStore _store;
    private readonly IQueryService    _queryService;
    private readonly DbDumperOptions  _options;

    public SavedConnectionsScreen(
        IConnectionStore store,
        IQueryService queryService,
        IOptions<DbDumperOptions> options)
    {
        _store        = store;
        _queryService = queryService;
        _options      = options.Value;
    }

    public async Task RunAsync(CancellationToken ct = default)
    {
        while (!ct.IsCancellationRequested)
        {
            HeaderWidget.Render("Conexões Salvas");
            AnsiConsole.MarkupLine($"  [dim]Arquivo: [grey]{Markup.Escape(JsonConnectionStore.FilePath)}[/][/]");
            AnsiConsole.WriteLine();
            RenderConnectionTable();
            AnsiConsole.WriteLine();

            var action = PromptAction();

            switch (action)
            {
                case "test":
                    await TestSelectedAsync(ct);
                    break;
                case "add":
                    AddAdHoc();
                    break;
                case "remove":
                    RemoveAdHoc();
                    break;
                case "back":
                    return;
            }
        }
    }

    // ── Connection table ──────────────────────────────────────────────────────

    private void RenderConnectionTable()
    {
        var all = AllProfiles();

        if (all.Count == 0)
        {
            AnsiConsole.MarkupLine(
                "[yellow]  Nenhuma conexão configurada.[/]\n" +
                "  [dim]Edite [grey]config/appsettings.json[/] ou adicione uma conexão ad-hoc.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("grey23"))
            .Expand()
            .AddColumn(new TableColumn("[bold]Apelido[/]").NoWrap())
            .AddColumn(new TableColumn("[bold]Provider[/]").Centered().NoWrap())
            .AddColumn(new TableColumn("[bold]Origem[/]").Centered())
            .AddColumn(new TableColumn("[bold]Connection String[/]"));

        var configAliases = _options.Connections.Select(c => c.Alias).ToHashSet();

        foreach (var p in all)
        {
            var origin = configAliases.Contains(p.Alias)
                ? "[dim]appsettings.json[/]"
                : "[cyan]sessão (ad-hoc)[/]";

            // Mask password in the connection string for display
            var displayCs = MaskPassword(p.ConnectionString);

            table.AddRow(
                $"[bold]{Markup.Escape(p.Alias)}[/]",
                Markup.Escape(p.Provider),
                origin,
                $"[dim]{Markup.Escape(displayCs)}[/]");
        }

        AnsiConsole.Write(table);
    }

    // ── Actions ───────────────────────────────────────────────────────────────

    private string PromptAction()
    {
        var all     = AllProfiles();
        var choices = new List<string>();

        if (all.Count > 0)
            choices.Add("  Testar conexão(ões)");

        choices.Add("  Adicionar conexão ad-hoc");

        if (_store.GetAll().Count > 0)
            choices.Add("  Remover conexão ad-hoc");

        choices.Add("  ← Voltar");

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Ação:[/]")
                .PageSize(8)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(choices));

        return choice switch
        {
            var s when s.Contains("Testar")   => "test",
            var s when s.Contains("Adicionar")=> "add",
            var s when s.Contains("Remover")  => "remove",
            _                                 => "back"
        };
    }

    private async Task TestSelectedAsync(CancellationToken ct)
    {
        var all = AllProfiles();
        if (all.Count == 0) return;

        var items = all.Select(p => $"  {p.Alias}  [dim]({p.Provider})[/]").ToList();

        var selected = AnsiConsole.Prompt(
            new MultiSelectionPrompt<string>()
                .Title("[bold]Selecione as conexões a testar:[/]")
                .PageSize(12)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .InstructionsText("[dim](Espaço para marcar, Enter para confirmar)[/]")
                .AddChoices(items));

        var resultTable = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("grey23"))
            .AddColumn("[bold]Apelido[/]")
            .AddColumn("[bold]Provider[/]")
            .AddColumn("[bold]Status[/]")
            .AddColumn("[bold]Mensagem[/]");

        AnsiConsole.WriteLine();

        foreach (var item in selected)
        {
            var cleanItem = Markup.Remove(item).Trim();
            var alias     = cleanItem.Split("  ")[0].Trim();
            var profile   = all.First(p => p.Alias == alias);
            var provider  = _queryService.GetProvider(profile.Provider);

            if (provider is null)
            {
                resultTable.AddRow(
                    alias, profile.Provider,
                    "[red]✗ Provider desconhecido[/]", "");
                continue;
            }

            (bool ok, string? err) testResult = (false, null);
            await AnsiConsole.Status()
                .Spinner(Spinner.Known.Dots2)
                .SpinnerStyle(Style.Parse("cyan"))
                .StartAsync($"  Testando [cyan]{Markup.Escape(alias)}[/]…",
                    async _ => testResult = await provider.TestConnectionAsync(
                        profile.ConnectionString, ct));

            resultTable.AddRow(
                $"[bold]{Markup.Escape(alias)}[/]",
                Markup.Escape(profile.Provider),
                testResult.ok ? "[green bold]✓ OK[/]" : "[red]✗ Falha[/]",
                testResult.err is not null ? Markup.Escape(testResult.err) : "");
        }

        AnsiConsole.Write(resultTable);
        AnsiConsole.WriteLine();
        AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  ← Continuar"));
    }

    private void AddAdHoc()
    {
        HeaderWidget.Render("Conexões Salvas › Adicionar");

        var providerKey = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Provider:[/]")
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(_queryService.RegisteredProviderKeys
                    .Select(k => $"  {k}").ToArray()))
            .Trim();

        var alias = AnsiConsole.Prompt(
            new TextPrompt<string>("[bold]Apelido:[/]")
                .PromptStyle(Style.Parse("cyan"))
                .Validate(s =>
                {
                    if (string.IsNullOrWhiteSpace(s))       return ValidationResult.Error("Apelido obrigatório.");
                    if (_store.Exists(s))                   return ValidationResult.Error("Apelido já existe.");
                    return ValidationResult.Success();
                }));

        var connStr = AnsiConsole.Prompt(
            new TextPrompt<string>("[bold]Connection String:[/]")
                .PromptStyle(Style.Parse("cyan"))
                .ValidationErrorMessage("[red]Connection string obrigatória.[/]")
                .Validate(s => !string.IsNullOrWhiteSpace(s)));

        _store.Add(new ConnectionProfile
        {
            Alias            = alias,
            Provider         = providerKey,
            ConnectionString = connStr
        });

        AnsiConsole.MarkupLine($"\n[green]✓ Conexão [bold]{Markup.Escape(alias)}[/] adicionada à sessão.[/]");
        AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  ← Continuar"));
    }

    private void RemoveAdHoc()
    {
        var adhoc = _store.GetAll().ToList();
        if (adhoc.Count == 0) return;

        var items = adhoc
            .Select(p => $"  {p.Alias}  [dim]({p.Provider})[/]")
            .Append("  ← Cancelar")
            .ToList();

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Remover qual conexão?[/]")
                .PageSize(10)
                .HighlightStyle(Style.Parse("bold red"))
                .AddChoices(items));

        if (choice.Contains("Cancelar")) return;

        var alias = Markup.Remove(choice).Trim().Split("  ")[0].Trim();
        _store.Remove(alias);
        AnsiConsole.MarkupLine($"[yellow]  Conexão '{Markup.Escape(alias)}' removida da sessão.[/]");
        AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  ← Continuar"));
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

    private static string MaskPassword(string cs)
    {
        // Naively mask anything after "password=" or "pwd=" (case-insensitive)
        return System.Text.RegularExpressions.Regex.Replace(
            cs,
            @"(?i)(password|pwd)\s*=\s*[^;]+",
            "$1=****");
    }
}
