using Spectre.Console;

namespace DbDumper.TUI.Widgets;

/// <summary>
/// Renders the top-of-screen banner with optional breadcrumb trail.
/// Encapsulates all Spectre.Console styling so screens stay clean.
/// </summary>
public static class HeaderWidget
{
    private const string Version = "v1.0.0";

    /// <summary>
    /// Clears the screen and renders the banner.
    /// Without a breadcrumb → full FigletText logo (main menu).
    /// With a breadcrumb    → compact single-line header (inner screens, saves ~7 lines).
    /// </summary>
    public static void Render(string? breadcrumb = null)
    {
        AnsiConsole.Clear();

        if (breadcrumb is null)
        {
            // Full logo — main menu only
            AnsiConsole.Write(
                new FigletText("DbDumper")
                    .LeftJustified()
                    .Color(Color.MediumPurple1));

            AnsiConsole.MarkupLine(
                $"  [dim]SQL query runner & offline HTML report generator[/]  " +
                $"[bold mediumpurple1]{Version}[/]");

            AnsiConsole.WriteLine();
            AnsiConsole.Write(new Rule { Style = Style.Parse("dim mediumpurple1") });
        }
        else
        {
            // Compact — one rule line carrying brand + breadcrumb
            AnsiConsole.Write(
                new Rule(
                    $"[dim]DbDumper[/] [bold mediumpurple1]{Version}[/]" +
                    $"  [grey]›[/]  [bold]{Markup.Escape(breadcrumb)}[/]")
                .LeftJustified()
                .RuleStyle(Style.Parse("dim mediumpurple1")));
        }

        AnsiConsole.WriteLine();
    }

    /// <summary>
    /// Renders a subtle section heading rule inside a screen.
    /// </summary>
    public static void Section(string title)
    {
        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Rule($"[bold dim]{Markup.Escape(title)}[/]")
            .RuleStyle(Style.Parse("dim grey23"))
            .LeftJustified());
    }

    /// <summary>
    /// Renders a compact step indicator: "Step 2 / 4 — Enter SQL".
    /// </summary>
    public static void Step(int current, int total, string label)
    {
        AnsiConsole.MarkupLine(
            $"  [dim]Passo [bold]{current}[/] de {total}[/]  [grey]›[/]  [bold]{Markup.Escape(label)}[/]");
        AnsiConsole.WriteLine();
    }

    /// <summary>Prints a blank line then a ← Back hint.</summary>
    public static void BackHint()
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[dim]  Pressione [grey]Ctrl+C[/] para cancelar a qualquer momento.[/]");
    }
}
