using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using DbDumper.Reports;
using DbDumper.TUI.Models;
using DbDumper.TUI.Widgets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Spectre.Console;

namespace DbDumper.TUI.Screens;

/// <summary>
/// Runs the query (with spinner), then renders summary + preview table,
/// then asks whether to export to HTML.
/// Returns a <see cref="HistoryEntry"/> so the caller can log the session.
/// </summary>
public sealed class ResultScreen
{
    private readonly IQueryService                _queryService;
    private readonly IReportGenerator             _reportGenerator;
    private readonly DbDumperOptions              _options;
    private readonly ILogger<ResultScreen>        _logger;

    public ResultScreen(
        IQueryService queryService,
        IReportGenerator reportGenerator,
        IOptions<DbDumperOptions> options,
        ILogger<ResultScreen> logger)
    {
        _queryService    = queryService;
        _reportGenerator = reportGenerator;
        _options         = options.Value;
        _logger          = logger;
    }

    /// <summary>
    /// Executes the session and drives the full result UX.
    /// Returns a <see cref="HistoryEntry"/> summarising the execution.
    /// </summary>
    public async Task<HistoryEntry> RunAsync(QuerySession session, CancellationToken ct = default)
    {
        HeaderWidget.Render("Nova Consulta › Executando");

        // ── 1. Spinner / Execution ────────────────────────────────────────────
        QueryResult result = null!;

        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots2)
            .SpinnerStyle(Style.Parse("mediumpurple1 bold"))
            .StartAsync(
                $"  [bold mediumpurple1]Executando SQL[/] em [cyan]{Markup.Escape(session.Profile.Alias)}[/]…",
                async ctx =>
                {
                    ctx.Status = $"  Consultando [cyan]{Markup.Escape(session.Profile.Alias)}[/]…";
                    result = await _queryService.RunQueryAsync(
                        session.Profile, session.Sql, cancellationToken: ct);
                });

        if (!string.IsNullOrWhiteSpace(session.Title))
            result.ReportTitle = session.Title;

        // ── 2. Error handling (no refine screen for failures) ─────────────────
        if (!result.IsSuccess)
        {
            ResultWidget.RenderSummary(result);
            RenderException(result);
            AnsiConsole.Prompt(
                new SelectionPrompt<string>().AddChoices("  ← Voltar ao menu"));
            return BuildHistory(result, null);
        }

        // ── 3. Refine screen (accordion + live preview + action selection) ────
        var (_, action) = ResultRefineScreen.Run(result);

        string? reportPath = null;

        if (action == PostQueryAction.ExportHtml)
            reportPath = await ExportAsync(result, ct);

        return BuildHistory(result, reportPath);
    }

    // ── Export flow ───────────────────────────────────────────────────────────

    private async Task<string?> ExportAsync(QueryResult result, CancellationToken ct)
    {
        AnsiConsole.WriteLine();

        // ── 1. Ask for filename ───────────────────────────────────────────────
        var safeAlias   = string.Concat(result.ConnectionAlias
            .Split(Path.GetInvalidFileNameChars())).Replace(' ', '_');
        var defaultName = $"report_{safeAlias}_{result.ExecutedAt:yyyyMMdd_HHmmss}.html";

        var filename = AnsiConsole.Prompt(
            new TextPrompt<string>("[dim]Nome do arquivo HTML:[/]")
                .DefaultValue(defaultName)
                .PromptStyle(Style.Parse("cyan"))
                .ValidationErrorMessage("[red]Nome de arquivo inválido.[/]")
                .Validate(s => !string.IsNullOrWhiteSpace(s)));

        // Ensure .html extension
        if (!filename.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            filename += ".html";

        var fullPath = Path.Combine(_options.ReportsOutputPath, filename);

        // ── 2. Generate with progress bar ─────────────────────────────────────
        string? absolutePath = null;

        await AnsiConsole.Progress()
            .HideCompleted(false)
            .Columns(
                new TaskDescriptionColumn { Alignment = Justify.Left },
                new ProgressBarColumn(),
                new SpinnerColumn(Spinner.Known.Dots2))
            .StartAsync(async ctx =>
            {
                // Phase A: serialise data
                var taskA = ctx.AddTask("[dim]Serializando dados…[/]", maxValue: 1);
                taskA.StartTask();
                await Task.Yield(); // allow UI to update
                taskA.Value = 1;
                taskA.Description = "[green]✓[/] [dim]Dados serializados[/]";

                // Phase B: write file
                var taskB = ctx.AddTask("[mediumpurple1]Gerando HTML…[/]", maxValue: 1);
                taskB.StartTask();
                var savedPath = await _reportGenerator.GenerateAsync(result, fullPath, ct);
                absolutePath  = Path.GetFullPath(savedPath);
                taskB.Value   = 1;
                taskB.Description = "[green]✓[/] [dim]HTML gerado[/]";
            });

        // ── 3. Show path + offer to open in browser (Process.Start) ───────────
        ReportBrowserLauncher.PromptAndOpen(absolutePath!, _logger);

        AnsiConsole.WriteLine();
        AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .AddChoices("  ← Voltar ao menu principal"));

        return absolutePath;
    }

    // ── Helper ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Renders the failure error using AnsiConsole.WriteException for rich stack traces
    /// when a typed exception is available, or a plain error panel otherwise.
    /// </summary>
    private static void RenderException(QueryResult result)
    {
        AnsiConsole.WriteLine();

        if (result.Exception is not null)
        {
            // Categorise the exception for a contextual header
            var header = result.Exception switch
            {
                Core.Exceptions.SqlExecutionException     => "[red bold]Erro de SQL[/]",
                Core.Exceptions.ConnectionException       => "[red bold]Falha de Conexão[/]",
                Core.Exceptions.QueryTimeoutException     => "[yellow bold]Timeout da Consulta[/]",
                Core.Exceptions.MongoQueryParseException  => "[red bold]Erro no Descriptor MongoDB[/]",
                Core.Exceptions.UnknownProviderException  => "[red bold]Provider Desconhecido[/]",
                _                                         => "[red bold]Erro Inesperado[/]"
            };

            AnsiConsole.MarkupLine($"  {header}");
            AnsiConsole.WriteLine();

            // Full exception with Spectre's rich renderer (type, message, stack trace)
            AnsiConsole.WriteException(
                result.Exception,
                ExceptionFormats.ShortenPaths      |
                ExceptionFormats.ShortenTypes      |
                ExceptionFormats.ShortenMethods    |
                ExceptionFormats.ShowLinks);
        }
        else
        {
            // No exception object — render plain error panel
            AnsiConsole.Write(new Panel(
                $"[red]{Markup.Escape(result.ErrorMessage ?? "Erro desconhecido.")}[/]")
            {
                Header      = new PanelHeader(" [red bold]Detalhes do Erro[/] "),
                Border      = BoxBorder.Rounded,
                BorderStyle = Style.Parse("red"),
                Padding     = new Padding(1, 0)
            });
        }

        AnsiConsole.WriteLine();
    }

    private static HistoryEntry BuildHistory(QueryResult result, string? reportPath) => new()
    {
        Alias      = result.ConnectionAlias,
        Provider   = result.ProviderName,
        Sql        = result.Query,
        ExecutedAt = result.ExecutedAt,
        Elapsed    = result.Elapsed,
        Success    = result.IsSuccess,
        RowCount   = result.RowCount,
        ReportPath = reportPath
    };
}
