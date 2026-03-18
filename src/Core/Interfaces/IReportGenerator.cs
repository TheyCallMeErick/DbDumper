using DbDumper.Core.Models;

namespace DbDumper.Core.Interfaces;

/// <summary>
/// Strategy interface for report generators.
/// </summary>
public interface IReportGenerator
{
    /// <summary>Unique format key (e.g., "html", "csv").</summary>
    string FormatKey { get; }

    /// <summary>File extension including the dot (e.g., ".html", ".csv").</summary>
    string FileExtension { get; }

    /// <summary>
    /// Generates a report from <paramref name="result"/> and writes it to <paramref name="outputPath"/>.
    /// </summary>
    Task<string> GenerateAsync(QueryResult result, string outputPath, CancellationToken cancellationToken = default);
}
