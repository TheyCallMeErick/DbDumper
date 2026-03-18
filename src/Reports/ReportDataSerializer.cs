using System.Text.Json;
using System.Text.Json.Nodes;
using DbDumper.Core.Models;

namespace DbDumper.Reports;

/// <summary>
/// Serialises a <see cref="QueryResult"/> into JSON structures suitable for
/// injection into the HTML report template.
/// Uses System.Text.Json exclusively — no third-party serialisers.
/// </summary>
internal static class ReportDataSerializer
{
    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented          = false,
        Encoder                = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling         = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    /// <summary>
    /// Returns a JSON array string where every element is an object whose
    /// keys are column names and values are the raw cell data.
    /// Nulls are serialised as JSON null; all others as strings to keep
    /// client-side sorting predictable.
    /// </summary>
    public static string SerializeRows(QueryResult result)
    {
        if (!result.IsSuccess || result.RowCount == 0)
            return "[]";

        var array = new JsonArray();

        foreach (var row in result.Rows)
        {
            var dict = (IDictionary<string, object?>)row;
            var obj  = new JsonObject();

            foreach (var col in result.Columns)
            {
                var val = dict.TryGetValue(col, out var v) ? v : null;

                if (val is null || val is DBNull)
                    obj[col] = JsonValue.Create<string?>(null);
                else if (val is bool b)
                    obj[col] = JsonValue.Create(b.ToString().ToLowerInvariant());
                else if (IsNumeric(val))
                    obj[col] = JsonValue.Create(Convert.ToString(val,
                        System.Globalization.CultureInfo.InvariantCulture));
                else if (val is DateTime dt)
                    obj[col] = JsonValue.Create(dt.ToString("o"));
                else if (val is DateTimeOffset dto)
                    obj[col] = JsonValue.Create(dto.ToString("o"));
                else
                    obj[col] = JsonValue.Create(val.ToString());
            }

            array.Add(obj);
        }

        return array.ToJsonString(_opts);
    }

    /// <summary>
    /// Returns a JSON array of column-descriptor objects:
    /// [{ "field": "id", "title": "id", "numeric": false }, …]
    /// The "numeric" hint lets the client sort correctly.
    /// </summary>
    public static string SerializeColumns(QueryResult result)
    {
        if (!result.IsSuccess)
            return "[]";

        // Determine numeric hint from the first non-null value per column
        var numericFlags = DetectNumericColumns(result);

        var array = new JsonArray();
        foreach (var col in result.Columns)
        {
            var obj = new JsonObject
            {
                ["field"]   = JsonValue.Create(col),
                ["title"]   = JsonValue.Create(col),
                ["numeric"] = JsonValue.Create(numericFlags.GetValueOrDefault(col, false))
            };
            array.Add(obj);
        }

        return array.ToJsonString(_opts);
    }

    /// <summary>Serialises report metadata as a flat JSON object.</summary>
    public static string SerializeMeta(QueryResult result)
    {
        var elapsed = result.Elapsed.TotalMilliseconds < 1000
            ? $"{result.Elapsed.TotalMilliseconds:F2} ms"
            : $"{result.Elapsed.TotalSeconds:F3} s";

        var obj = new JsonObject
        {
            ["title"]      = result.ReportTitle ?? $"Query Report — {result.ConnectionAlias}",
            ["provider"]   = result.ProviderName,
            ["alias"]      = result.ConnectionAlias,
            ["rowCount"]   = result.RowCount,
            ["colCount"]   = result.Columns.Count,
            ["elapsed"]    = elapsed,
            ["executedAt"] = result.ExecutedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz"),
            ["sql"]        = result.Query,
            ["success"]    = result.IsSuccess,
            ["error"]      = result.ErrorMessage ?? ""
        };

        return obj.ToJsonString(_opts);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Dictionary<string, bool> DetectNumericColumns(QueryResult result)
    {
        var flags = result.Columns.ToDictionary(c => c, _ => false);
        var first = result.Rows.FirstOrDefault();
        if (first is null) return flags;

        var dict = (IDictionary<string, object?>)first;
        foreach (var col in result.Columns)
        {
            if (!dict.TryGetValue(col, out var v) || v is null || v is DBNull)
                continue;
            flags[col] = IsNumeric(v);
        }
        return flags;
    }

    private static bool IsNumeric(object v) => v is
        byte or sbyte or short or ushort or int or uint or
        long or ulong or float or double or decimal;
}
