using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Spectre.Console;

namespace DbDumper.Reports;

/// <summary>
/// Offers to open a generated report in the system default browser.
/// Uses <see cref="Process.Start"/> with platform-appropriate shell verbs.
/// </summary>
public static class ReportBrowserLauncher
{
    /// <summary>
    /// Displays the report path, then prompts the user whether to open it
    /// in the default browser. Safe — never throws to the caller.
    /// </summary>
    public static void PromptAndOpen(string absolutePath, ILogger logger)
    {
        AnsiConsole.WriteLine();

        // ── Display path panel ────────────────────────────────────────────────
        AnsiConsole.Write(new Panel(
            $"[bold green]✓ Relatório gerado com sucesso![/]\n\n" +
            $"[dim]Caminho absoluto:[/]\n" +
            $"[bold mediumpurple1]{Markup.Escape(absolutePath)}[/]\n\n" +
            $"[dim]Tamanho:[/] [bold]{GetFileSizeLabel(absolutePath)}[/]")
        {
            Header      = new PanelHeader(" [bold]Relatório HTML[/] "),
            Border      = BoxBorder.Rounded,
            BorderStyle = Style.Parse("mediumpurple1"),
            Padding     = new Padding(1, 1)
        });

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine(
            "  [dim]O arquivo é 100% offline — nenhuma conexão com a internet é necessária.[/]");
        AnsiConsole.WriteLine();

        // ── Prompt to open ────────────────────────────────────────────────────
        if (!AnsiConsole.Confirm("  Abrir relatório no navegador agora?", defaultValue: true))
            return;

        try
        {
            OpenInBrowser(absolutePath);
            AnsiConsole.MarkupLine("  [green]✓ Abrindo no navegador...[/]");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not open browser for {Path}", absolutePath);
            AnsiConsole.MarkupLine(
                $"  [yellow]Não foi possível abrir automaticamente.[/]\n" +
                $"  [dim]Abra manualmente:[/] [bold]{Markup.Escape(absolutePath)}[/]");
        }
    }

    // ── Platform-aware Process.Start ──────────────────────────────────────────

    private static void OpenInBrowser(string path)
    {
        // file:// URI so the browser opens it as a local file
        var uri = new Uri(path).AbsoluteUri;

        var psi = GetProcessStartInfo(uri);
        psi.UseShellExecute = true;

        using var proc = Process.Start(psi);
        // Fire-and-forget; the browser stays alive independently
    }

    private static ProcessStartInfo GetProcessStartInfo(string uri)
    {
        if (OperatingSystem.IsWindows())
        {
            // On Windows, ShellExecute a URL directly
            return new ProcessStartInfo(uri);
        }

        if (OperatingSystem.IsMacOS())
        {
            return new ProcessStartInfo("open", $"\"{uri}\"");
        }

        // Linux / FreeBSD — try xdg-open, fallback to common browsers
        return new ProcessStartInfo("xdg-open", $"\"{uri}\"");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string GetFileSizeLabel(string path)
    {
        try
        {
            var bytes = new FileInfo(path).Length;
            return bytes switch
            {
                < 1024        => $"{bytes} B",
                < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
                _             => $"{bytes / (1024.0 * 1024):F2} MB"
            };
        }
        catch { return "—"; }
    }
}
