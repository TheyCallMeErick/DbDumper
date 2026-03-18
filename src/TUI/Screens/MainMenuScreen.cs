using DbDumper.TUI.Models;
using DbDumper.TUI.Widgets;
using Spectre.Console;

namespace DbDumper.TUI.Screens;

/// <summary>
/// Renders the main menu and returns the user's choice.
/// </summary>
public static class MainMenuScreen
{
    /// <param name="connections">Total of available connection profiles (shown as a live count).</param>
    /// <param name="history">Number of queries executed this session.</param>
    public static MainMenuAction Show(int connections = 0, int history = 0)
    {
        HeaderWidget.Render();

        // Build dynamic labels so live counts appear next to the relevant items
        var connSuffix = connections > 0
            ? $" [bold cyan]{connections}[/] [dim]disponível(is)[/]"
            : "[dim]Gerenciar conexões da sessão[/]";

        var histSuffix = history > 0
            ? $" [bold cyan]{history}[/] [dim]nesta sessão[/]"
            : "[dim]Consultas executadas nesta sessão[/]";

        var items = new List<(string Label, MainMenuAction Action)>
        {
            ("  Nova Consulta         [dim]Executar SQL e gerar relatório[/]", MainMenuAction.NewQuery),
            ($"  Conexões Salvas      {connSuffix}",                          MainMenuAction.SavedConnections),
            ($"  Histórico            {histSuffix}",                          MainMenuAction.History),
            ("  Sobre                [dim]Informações do DbDumper[/]",        MainMenuAction.About),
            ("  Sair",                                                         MainMenuAction.Exit),
        };

        var labels = items.Select(i => i.Label).ToList();

        var chosen = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]O que deseja fazer?[/]")
                .PageSize(10)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(labels));

        return items[labels.IndexOf(chosen)].Action;
    }

    public static void ShowAbout()
    {
        HeaderWidget.Render("Sobre");

        AnsiConsole.Write(new Panel(
            """
            [bold]DbDumper[/] [dim]v1.0.0[/]

            Ferramenta TUI para execução de consultas SQL
            e geração de relatórios HTML [bold]100% offline[/].

            [bold]Providers suportados:[/]
              [mediumpurple1]•[/] [cyan]SQLite[/]      via Microsoft.Data.Sqlite
              [mediumpurple1]•[/] [cyan]PostgreSQL[/]  via Npgsql

            [bold]Tecnologias:[/]
              [mediumpurple1]•[/] [green]Dapper[/]                                — query execution
              [mediumpurple1]•[/] [green]Spectre.Console[/]                       — TUI
              [mediumpurple1]•[/] [green]Microsoft.Extensions.DependencyInjection[/] — IoC
              [mediumpurple1]•[/] [green]Strategy Pattern[/] via IDbProvider      — providers
            """)
        {
            Header      = new PanelHeader(" [mediumpurple1]ℹ Sobre[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = Style.Parse("mediumpurple1"),
            Padding     = new Padding(2, 1)
        });

        AnsiConsole.WriteLine();
        AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .AddChoices("  ← Voltar ao menu principal"));
    }
}
