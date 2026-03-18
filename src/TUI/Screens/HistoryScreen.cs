using DbDumper.TUI.Models;
using DbDumper.TUI.Widgets;
using Spectre.Console;

namespace DbDumper.TUI.Screens;

/// <summary>
/// Displays in-memory query history for the current session.
/// Allows the user to inspect a past entry or re-run its SQL.
/// </summary>
public sealed class HistoryScreen
{
    private readonly List<HistoryEntry> _history;

    public HistoryScreen(List<HistoryEntry> history)
        => _history = history;

    /// <summary>
    /// Returns the <see cref="HistoryEntry"/> the user wants to re-run,
    /// or <c>null</c> if they chose to go back.
    /// </summary>
    public HistoryEntry? Run()
    {
        HeaderWidget.Render("Histórico da Sessão");

        if (_history.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]  Nenhuma consulta executada nesta sessão ainda.[/]");
            AnsiConsole.WriteLine();
            AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  ← Voltar"));
            return null;
        }

        RenderHistoryTable();
        AnsiConsole.WriteLine();

        var items = _history
            .Select((e, i) =>
            {
                var status = e.Success ? $"[green]{e.RowCount:N0} linhas[/]" : "[red]falha[/]";
                return $"  [dim]{i + 1,2}.[/] [bold]{Markup.Escape(e.Alias)}[/]  [dim]{Markup.Escape(TruncateSql(e.Sql, 38))}[/]  {status}";
            })
            .Append("  ← Voltar ao menu")
            .ToList();

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Selecionar entrada:[/]")
                .PageSize(14)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(items));

        if (choice.Contains("Voltar")) return null;

        var idx = items.IndexOf(choice);
        if (idx < 0 || idx >= _history.Count) return null;

        var entry = _history[idx];
        RenderEntryDetail(entry);

        var action = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Ação:[/]")
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(
                    "  ↺  Re-executar esta query",
                    "  ←  Voltar"));

        return action.Contains("Re") ? entry : null;
    }

    // ── Render ────────────────────────────────────────────────────────────────

    private void RenderHistoryTable()
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("grey23"))
            .Expand()
            .AddColumn(new TableColumn("[bold]#[/]").Centered().NoWrap())
            .AddColumn(new TableColumn("[bold]Conexão[/]").NoWrap())
            .AddColumn(new TableColumn("[bold]Provider[/]").Centered())
            .AddColumn(new TableColumn("[bold]Status[/]").Centered())
            .AddColumn(new TableColumn("[bold]Linhas[/]").RightAligned())
            .AddColumn(new TableColumn("[bold]Tempo[/]").RightAligned())
            .AddColumn(new TableColumn("[bold]SQL (resumo)[/]"));

        for (var i = 0; i < _history.Count; i++)
        {
            var e       = _history[i];
            var elapsed = FormatElapsed(e.Elapsed);

            table.AddRow(
                $"[dim]{i + 1}[/]",
                $"[bold]{Markup.Escape(e.Alias)}[/]",
                Markup.Escape(e.Provider),
                e.Success ? "[green]✓[/]" : "[red]✗[/]",
                e.Success ? $"[bold]{e.RowCount:N0}[/]" : "[dim]—[/]",
                $"[dim]{elapsed}[/]",
                $"[dim]{Markup.Escape(TruncateSql(e.Sql, 55))}[/]");
        }

        AnsiConsole.Write(table);
    }

    private static void RenderEntryDetail(HistoryEntry entry)
    {
        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Panel(
            $"[dim]Conexão:[/]    [bold]{Markup.Escape(entry.Alias)}[/]\n" +
            $"[dim]Provider:[/]   [bold]{Markup.Escape(entry.Provider)}[/]\n" +
            $"[dim]Executado:[/]  [bold]{entry.ExecutedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}[/]\n" +
            $"[dim]Tempo:[/]      [bold]{FormatElapsed(entry.Elapsed)}[/]\n" +
            $"[dim]Linhas:[/]     [bold]{(entry.Success ? entry.RowCount.ToString("N0") : "—")}[/]\n" +
            (entry.ReportPath is not null
                ? $"[dim]Relatório:[/]  [bold]{Markup.Escape(entry.ReportPath)}[/]\n"
                : "") +
            $"\n[dim]SQL:[/]\n{Markup.Escape(entry.Sql)}")
        {
            Header      = new PanelHeader(" [bold mediumpurple1]Detalhe[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = Style.Parse("mediumpurple1"),
            Padding     = new Padding(1, 1)
        });
    }

    private static string TruncateSql(string sql, int max)
    {
        var flat = sql.ReplaceLineEndings(" ");
        return flat.Length <= max ? flat : flat[..(max - 1)] + "…";
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalMilliseconds < 1000
            ? $"{elapsed.TotalMilliseconds:F1}ms"
            : $"{elapsed.TotalSeconds:F2}s";
}
