using DbDumper.Core.Models;
using DbDumper.TUI.Models;
using DbDumper.TUI.Widgets;
using Spectre.Console;

namespace DbDumper.TUI.Screens;

/// <summary>
/// Interactive loop shown after a successful query.
/// Renders three accordion panels (Filtros / Ordenação / Colunas) plus
/// a live preview, and lets the user manage each before choosing a final action.
/// </summary>
public static class ResultRefineScreen
{
    public static (ResultViewOptions Options, PostQueryAction Action) Run(QueryResult result)
    {
        var options = new ResultViewOptions();

        while (true)
        {
            AnsiConsole.Clear();
            HeaderWidget.Render("Resultado › Refinar");

            ResultWidget.RenderSummary(result);
            ResultWidget.RenderSqlPanel(result.Query);

            RenderAccordion(result, options);

            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine("[bold]Pré-visualização:[/]");
            ResultWidget.RenderPreviewWithOptions(result, options);

            AnsiConsole.WriteLine();
            var choice = PromptAction(result, options);

            if (choice == Choice.Filters)  ManageFilters(result.Columns, options);
            else if (choice == Choice.Sorts)   ManageSorts(result.Columns, options);
            else if (choice == Choice.Columns) ManageColumns(result.Columns, options);
            else if (choice == Choice.Export)  return (options, PostQueryAction.ExportHtml);
            else if (choice == Choice.NewQuery) return (options, PostQueryAction.NewQuery);
            else return (options, PostQueryAction.BackToMenu);
        }
    }

    // ── Accordion panels ──────────────────────────────────────────────────────

    private static void RenderAccordion(QueryResult result, ResultViewOptions options)
    {
        // ── Filters ───────────────────────────────────────────────────────────
        var filterContent = options.HasFilters
            ? string.Join("\n", options.Filters.Select(f =>
                $"  [cyan]{Markup.Escape(f.Column)}[/] [dim]{ColumnFilter.OperatorLabel(f.Operator)}[/] [yellow]\"{Markup.Escape(f.Value)}\"[/]"))
            : "  [dim italic]Nenhum filtro ativo — todos os resultados exibidos.[/]";

        AnsiConsole.Write(new Panel(filterContent)
        {
            Header      = new PanelHeader($" [bold]Filtros[/] [dim]({options.Filters.Count} ativo(s))[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = options.HasFilters ? Style.Parse("cyan") : Style.Parse("grey23"),
            Padding     = new Padding(0, 0)
        });

        // ── Sorts ─────────────────────────────────────────────────────────────
        var sortContent = options.HasSorts
            ? string.Join("\n", options.Sorts.Select((s, i) =>
                $"  [dim]{i + 1}.[/] [cyan]{Markup.Escape(s.Column)}[/] [dim]{(s.Descending ? "DESC ↓" : "ASC ↑")}[/]"))
            : "  [dim italic]Nenhuma ordenação ativa — ordem original do banco.[/]";

        AnsiConsole.Write(new Panel(sortContent)
        {
            Header      = new PanelHeader($" [bold]Ordenação[/] [dim]({options.Sorts.Count} ativa(s))[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = options.HasSorts ? Style.Parse("cyan") : Style.Parse("grey23"),
            Padding     = new Padding(0, 0)
        });

        // ── Columns ───────────────────────────────────────────────────────────
        var visibleCols = options.GetVisibleColumns(result.Columns);
        var colContent  = string.Join("  ", result.Columns.Select(c =>
            visibleCols.Contains(c)
                ? $"[green]✓[/] {Markup.Escape(c)}"
                : $"[dim]✗ {Markup.Escape(c)}[/]"));

        AnsiConsole.Write(new Panel(colContent)
        {
            Header      = new PanelHeader($" [bold]Colunas[/] [dim]({visibleCols.Count}/{result.Columns.Count} visíveis)[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = Style.Parse("grey23"),
            Padding     = new Padding(0, 0)
        });
    }

    // ── Action prompt ─────────────────────────────────────────────────────────

    private enum Choice { Filters, Sorts, Columns, Export, NewQuery, BackToMenu }

    private static Choice PromptAction(QueryResult result, ResultViewOptions options)
    {
        var visible = options.GetVisibleColumns(result.Columns);

        var items = new List<(string Label, Choice Value)>
        {
            ($"  [mediumpurple1]▶[/] Filtros      [dim]{options.Filters.Count} ativo(s)[/]",   Choice.Filters),
            ($"  [mediumpurple1]▶[/] Ordenação    [dim]{options.Sorts.Count} ativa(s)[/]",     Choice.Sorts),
            ($"  [mediumpurple1]▶[/] Colunas      [dim]{visible.Count}/{result.Columns.Count} visíveis[/]", Choice.Columns),
        };

        if (result.RowCount > 0)
            items.Add(("  Exportar para HTML   [dim]Gerar relatório offline[/]", Choice.Export));

        items.Add(("  Nova Consulta        [dim]Executar outra query[/]",       Choice.NewQuery));
        items.Add(("  ← Voltar ao menu     [dim]Retornar ao menu principal[/]", Choice.BackToMenu));

        var labels = items.Select(i => i.Label).ToList();

        var chosen = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Ação:[/]")
                .PageSize(10)
                .HighlightStyle(Style.Parse("bold mediumpurple1"))
                .AddChoices(labels));

        return items[labels.IndexOf(chosen)].Value;
    }

    // ── Filter management ─────────────────────────────────────────────────────

    private static void ManageFilters(List<string> columns, ResultViewOptions options)
    {
        while (true)
        {
            AnsiConsole.Clear();
            HeaderWidget.Render("Resultado › Filtros");

            if (options.HasFilters)
            {
                var tbl = new Table()
                    .Border(TableBorder.Rounded)
                    .BorderStyle(Style.Parse("cyan"))
                    .AddColumn(new TableColumn("[dim]#[/]").Centered())
                    .AddColumn("[bold]Coluna[/]")
                    .AddColumn("[bold]Operador[/]")
                    .AddColumn("[bold]Valor[/]");

                for (int i = 0; i < options.Filters.Count; i++)
                {
                    var f = options.Filters[i];
                    tbl.AddRow(
                        $"[dim]{i + 1}[/]",
                        $"[cyan]{Markup.Escape(f.Column)}[/]",
                        $"[dim]{ColumnFilter.OperatorLabel(f.Operator)}[/]",
                        $"[yellow]\"{Markup.Escape(f.Value)}\"[/]");
                }

                AnsiConsole.Write(tbl);
            }
            else
            {
                AnsiConsole.MarkupLine("[dim]  Nenhum filtro ativo.[/]");
            }

            AnsiConsole.WriteLine();

            var choices = new List<string> { "  + Adicionar filtro" };
            if (options.HasFilters) choices.Add("  - Remover filtro");
            if (options.HasFilters) choices.Add("  ✕ Limpar todos os filtros");
            choices.Add("  ← Voltar");

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .HighlightStyle(Style.Parse("bold mediumpurple1"))
                    .AddChoices(choices));

            if      (choice.Contains("Adicionar")) AddFilter(columns, options);
            else if (choice.Contains("Remover"))   RemoveFilter(options);
            else if (choice.Contains("Limpar"))    options.Filters.Clear();
            else break;
        }
    }

    private static void AddFilter(List<string> columns, ResultViewOptions options)
    {
        var column = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Coluna:[/]")
                .HighlightStyle(Style.Parse("cyan"))
                .AddChoices(columns));

        var operators = new[]
        {
            "=  Igual",
            "≠  Diferente",
            "   Contém",
            ">  Maior que",
            "<  Menor que",
            "≥  Maior ou igual",
            "≤  Menor ou igual"
        };

        var opLabel = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Operador:[/]")
                .HighlightStyle(Style.Parse("cyan"))
                .AddChoices(operators));

        var op = opLabel[0] switch
        {
            '=' => FilterOperator.Equals,
            '≠' => FilterOperator.NotEquals,
            '>' => FilterOperator.GreaterThan,
            '<' => FilterOperator.LessThan,
            '≥' => FilterOperator.GreaterOrEqual,
            '≤' => FilterOperator.LessOrEqual,
            _   => FilterOperator.Contains
        };

        var value = AnsiConsole.Prompt(
            new TextPrompt<string>("[bold]Valor:[/]")
                .PromptStyle(Style.Parse("yellow")));

        options.Filters.Add(new ColumnFilter { Column = column, Operator = op, Value = value });
    }

    private static void RemoveFilter(ResultViewOptions options)
    {
        var items = options.Filters
            .Select((f, i) => $"{i + 1}. {f.Column} {ColumnFilter.OperatorLabel(f.Operator)} \"{f.Value}\"")
            .ToList();

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Remover filtro:[/]")
                .HighlightStyle(Style.Parse("red"))
                .AddChoices(items));

        var idx = items.IndexOf(choice);
        if (idx >= 0) options.Filters.RemoveAt(idx);
    }

    // ── Sort management ───────────────────────────────────────────────────────

    private static void ManageSorts(List<string> columns, ResultViewOptions options)
    {
        while (true)
        {
            AnsiConsole.Clear();
            HeaderWidget.Render("Resultado › Ordenação");

            if (options.HasSorts)
            {
                var tbl = new Table()
                    .Border(TableBorder.Rounded)
                    .BorderStyle(Style.Parse("cyan"))
                    .AddColumn(new TableColumn("[dim]Prioridade[/]").Centered())
                    .AddColumn("[bold]Coluna[/]")
                    .AddColumn("[bold]Direção[/]");

                for (int i = 0; i < options.Sorts.Count; i++)
                {
                    var s = options.Sorts[i];
                    tbl.AddRow(
                        $"[dim]{i + 1}[/]",
                        $"[cyan]{Markup.Escape(s.Column)}[/]",
                        s.Descending ? "[dim]↓ DESC[/]" : "[dim]↑ ASC[/]");
                }

                AnsiConsole.Write(tbl);
            }
            else
            {
                AnsiConsole.MarkupLine("[dim]  Nenhuma ordenação ativa.[/]");
            }

            AnsiConsole.WriteLine();

            var choices = new List<string> { "  + Adicionar ordenação" };
            if (options.HasSorts)
            {
                choices.Add("  - Remover ordenação");
                if (options.Sorts.Count > 1)
                {
                    choices.Add("  ↑ Aumentar prioridade");
                    choices.Add("  ↓ Diminuir prioridade");
                }
                choices.Add("  ✕ Limpar todas");
            }
            choices.Add("  ← Voltar");

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .HighlightStyle(Style.Parse("bold mediumpurple1"))
                    .AddChoices(choices));

            if      (choice.Contains("Adicionar"))  AddSort(columns, options);
            else if (choice.Contains("Remover"))    RemoveSort(options);
            else if (choice.Contains("Aumentar"))   MoveSort(options, -1);
            else if (choice.Contains("Diminuir"))   MoveSort(options, +1);
            else if (choice.Contains("Limpar"))     options.Sorts.Clear();
            else break;
        }
    }

    private static void AddSort(List<string> columns, ResultViewOptions options)
    {
        var available = columns.Where(c => options.Sorts.All(s => s.Column != c)).ToList();
        if (available.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]  Todas as colunas já possuem ordenação definida.[/]");
            AnsiConsole.Prompt(new SelectionPrompt<string>().AddChoices("  OK"));
            return;
        }

        var column = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Coluna:[/]")
                .HighlightStyle(Style.Parse("cyan"))
                .AddChoices(available));

        var dir = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Direção:[/]")
                .HighlightStyle(Style.Parse("cyan"))
                .AddChoices("↑ ASC (crescente)", "↓ DESC (decrescente)"));

        options.Sorts.Add(new SortOrder { Column = column, Descending = dir.StartsWith("↓") });
    }

    private static void RemoveSort(ResultViewOptions options)
    {
        var items = options.Sorts
            .Select((s, i) => $"{i + 1}. {s.Column} {(s.Descending ? "DESC" : "ASC")}")
            .ToList();

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Remover ordenação:[/]")
                .HighlightStyle(Style.Parse("red"))
                .AddChoices(items));

        var idx = items.IndexOf(choice);
        if (idx >= 0) options.Sorts.RemoveAt(idx);
    }

    private static void MoveSort(ResultViewOptions options, int delta)
    {
        var items = options.Sorts
            .Select((s, i) => $"{i + 1}. {s.Column} {(s.Descending ? "DESC" : "ASC")}")
            .ToList();

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Selecionar:[/]")
                .HighlightStyle(Style.Parse("cyan"))
                .AddChoices(items));

        var idx    = items.IndexOf(choice);
        var newIdx = Math.Clamp(idx + delta, 0, options.Sorts.Count - 1);
        if (idx == newIdx) return;

        var item = options.Sorts[idx];
        options.Sorts.RemoveAt(idx);
        options.Sorts.Insert(newIdx, item);
    }

    // ── Column selection ──────────────────────────────────────────────────────

    private static void ManageColumns(List<string> columns, ResultViewOptions options)
    {
        var current = options.GetVisibleColumns(columns);

        var prompt = new MultiSelectionPrompt<string>()
            .Title("[bold]Colunas visíveis:[/]")
            .InstructionsText("[dim](Espaço para marcar/desmarcar, Enter para confirmar)[/]")
            .HighlightStyle(Style.Parse("bold mediumpurple1"))
            .NotRequired()
            .AddChoices(columns);

        foreach (var col in current)
            prompt.Select(col);

        var selected = AnsiConsole.Prompt(prompt);

        // null means "all visible" — avoids unnecessary filtering
        options.VisibleColumns = selected.Count == columns.Count ? null : [.. selected];
    }
}
