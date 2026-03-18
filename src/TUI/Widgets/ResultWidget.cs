using DbDumper.Core.Models;
using DbDumper.TUI.Models;
using Spectre.Console;

namespace DbDumper.TUI.Widgets;

/// <summary>
/// All result-related rendering: execution summary panel, 10-row preview table,
/// and the post-query action prompt.
/// </summary>
public static class ResultWidget
{
    private const int PreviewRows = 10;

    // ── Summary panel ────────────────────────────────────────────────────────

    public static void RenderSummary(QueryResult result)
    {
        AnsiConsole.WriteLine();

        if (result.IsSuccess)
        {
            var grid = new Grid()
                .AddColumn(new GridColumn().NoWrap())
                .AddColumn(new GridColumn().NoWrap())
                .AddColumn(new GridColumn().NoWrap())
                .AddColumn(new GridColumn().NoWrap())
                .AddColumn(new GridColumn().NoWrap());

            grid.AddRow(
                "[green bold]✓ Sucesso[/]",
                "[dim] │ [/]",
                $"[bold]{result.RowCount:N0}[/] [dim]linhas[/]",
                "[dim] │ [/]",
                $"[bold]{result.Columns.Count}[/] [dim]colunas[/]");

            var elapsedStr = result.Elapsed.TotalMilliseconds < 1000
                ? $"{result.Elapsed.TotalMilliseconds:F1}ms"
                : $"{result.Elapsed.TotalSeconds:F2}s";

            grid.AddRow(
                $"[dim]{Markup.Escape(result.ProviderName)}[/]",
                "[dim] │ [/]",
                $"[dim]conexão: [/][bold]{Markup.Escape(result.ConnectionAlias)}[/]",
                "[dim] │ [/]",
                $"[dim]tempo: [/][bold]{elapsedStr}[/]");

            AnsiConsole.Write(
                new Panel(grid)
                {
                    Header  = new PanelHeader(" [bold mediumpurple1]Resultado da Consulta[/] "),
                    Border  = BoxBorder.Rounded,
                    Padding = new Padding(1, 1),
                    BorderStyle = Style.Parse("mediumpurple1")
                });
        }
        else
        {
            AnsiConsole.Write(
                new Panel($"[bold red]✗ Erro na execução[/]\n\n{Markup.Escape(result.ErrorMessage ?? "Erro desconhecido.")}")
                {
                    Header      = new PanelHeader(" [bold red]Falha[/] "),
                    Border      = BoxBorder.Rounded,
                    BorderStyle = Style.Parse("red"),
                    Padding     = new Padding(1, 1)
                });
        }

        AnsiConsole.WriteLine();
    }

    // ── 10-row preview table ─────────────────────────────────────────────────

    public static void RenderPreview(QueryResult result)
    {
        if (!result.IsSuccess || result.RowCount == 0)
        {
            AnsiConsole.MarkupLine("[dim]  Nenhuma linha para exibir.[/]");
            return;
        }

        var previewRows = result.Rows.Take(PreviewRows).ToList();

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("grey23"))
            .Title($"[bold]Preview[/] [dim](primeiras {Math.Min(PreviewRows, result.RowCount)} de {result.RowCount:N0} linhas)[/]")
            .Expand();

        // ── Columns ──────────────────────────────────────────────────────────
        // Cap at 8 columns to avoid horizontal overflow; show ellipsis column
        const int maxCols = 8;
        var displayColumns = result.Columns.Take(maxCols).ToList();
        bool truncatedCols = result.Columns.Count > maxCols;

        foreach (var col in displayColumns)
            table.AddColumn(
                new TableColumn($"[bold mediumpurple1]{Markup.Escape(col)}[/]")
                    .NoWrap());

        if (truncatedCols)
            table.AddColumn(
                new TableColumn($"[dim]… +{result.Columns.Count - maxCols} cols[/]")
                    .Centered());

        // ── Rows ─────────────────────────────────────────────────────────────
        foreach (var row in previewRows)
        {
            var dict   = (IDictionary<string, object?>)row;
            var values = displayColumns
                .Select(col =>
                {
                    var v = dict.TryGetValue(col, out var val) ? val : null;
                    if (v is null or DBNull)
                        return "[dim italic grey]NULL[/]";

                    var text = v.ToString() ?? "";
                    // Truncate long cell values for the preview
                    text = text.Length > 50 ? text[..47] + "…" : text;
                    return Markup.Escape(text);
                })
                .ToList();

            if (truncatedCols) values.Add("[dim]…[/]");
            table.AddRow(values.ToArray());
        }

        AnsiConsole.Write(table);

        if (result.RowCount > PreviewRows)
            AnsiConsole.MarkupLine(
                $"  [dim]… mais {result.RowCount - PreviewRows:N0} linha(s) disponíveis no relatório HTML.[/]");
    }

    // ── Preview with view options (filters / sorts / visible columns) ────────

    public static void RenderPreviewWithOptions(QueryResult result, ResultViewOptions options)
    {
        if (!result.IsSuccess || result.RowCount == 0)
        {
            AnsiConsole.MarkupLine("[dim]  Nenhuma linha para exibir.[/]");
            return;
        }

        var visibleCols = options.GetVisibleColumns(result.Columns);
        var allFiltered = options.Apply(result.Rows).ToList();

        if (allFiltered.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim yellow]  Nenhuma linha corresponde aos filtros ativos.[/]");
            return;
        }

        var previewRows = allFiltered.Take(PreviewRows).ToList();

        var filteredNote = allFiltered.Count != result.RowCount
            ? $" [dim]/ {result.RowCount:N0} total[/]"
            : "";

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(Style.Parse("grey23"))
            .Title($"[bold]Preview[/] [dim](primeiras {Math.Min(PreviewRows, allFiltered.Count)} de {allFiltered.Count:N0} linhas{filteredNote})[/]")
            .Expand();

        const int maxCols     = 8;
        var displayColumns    = visibleCols.Take(maxCols).ToList();
        bool truncatedCols    = visibleCols.Count > maxCols;

        foreach (var col in displayColumns)
            table.AddColumn(
                new TableColumn($"[bold mediumpurple1]{Markup.Escape(col)}[/]").NoWrap());

        if (truncatedCols)
            table.AddColumn(
                new TableColumn($"[dim]… +{visibleCols.Count - maxCols} cols[/]").Centered());

        foreach (var row in previewRows)
        {
            var dict   = (IDictionary<string, object?>)row;
            var values = displayColumns
                .Select(col =>
                {
                    var v = dict.TryGetValue(col, out var val) ? val : null;
                    if (v is null or DBNull) return "[dim italic grey]NULL[/]";
                    var text = v.ToString() ?? "";
                    text = text.Length > 50 ? text[..47] + "…" : text;
                    return Markup.Escape(text);
                })
                .ToList();

            if (truncatedCols) values.Add("[dim]…[/]");
            table.AddRow(values.ToArray());
        }

        AnsiConsole.Write(table);

        if (allFiltered.Count > PreviewRows)
            AnsiConsole.MarkupLine(
                $"  [dim]… mais {allFiltered.Count - PreviewRows:N0} linha(s) disponíveis no relatório HTML.[/]");
    }

    // ── SQL panel (collapsible) ───────────────────────────────────────────────

    public static void RenderSqlPanel(string sql)
    {
        AnsiConsole.Write(
            new Panel(Markup.Escape(sql.Length > 400 ? sql[..397] + "…" : sql))
            {
                Header      = new PanelHeader(" [dim]SQL Executado[/] "),
                Border      = BoxBorder.Rounded,
                BorderStyle = Style.Parse("grey23"),
                Padding     = new Padding(1, 0)
            });
    }
}
