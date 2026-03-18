using System.Text;
using DbDumper.Core.Interfaces;
using DbDumper.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DbDumper.Reports;

/// <summary>
/// Generates a fully self-contained, offline HTML report from a <see cref="QueryResult"/>.
///
/// Features of the generated report:
///   • Zero external dependencies — all CSS and JS is inlined
///   • Custom JS table engine (sort, filter, paginate, CSV export)
///   • System.Text.Json data injection via <c>const tableData = [...]</c>
///   • Global search with match highlighting
///   • Per-column sorting (numeric-aware, asc/desc toggle)
///   • Multi-column sort via accordion panel
///   • Per-column value filters (=, ≠, contém, &gt;, &lt;, ≥, ≤)
///   • Column visibility toggle
///   • Row counter (showing N of M rows)
///   • Execution timestamp + elapsed time
///   • Dark / light mode via CSS custom properties
///   • Responsive layout with sticky header
/// </summary>
public sealed class HtmlReportGenerator : IReportGenerator
{
    private readonly DbDumperOptions              _options;
    private readonly ILogger<HtmlReportGenerator> _logger;

    public string FormatKey     => "html";
    public string FileExtension => ".html";

    public HtmlReportGenerator(
        IOptions<DbDumperOptions> options,
        ILogger<HtmlReportGenerator> logger)
    {
        _options = options.Value;
        _logger  = logger;
    }

    // ── IReportGenerator ─────────────────────────────────────────────────────

    public async Task<string> GenerateAsync(
        QueryResult result,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var html = BuildDocument(result);
        await File.WriteAllTextAsync(outputPath, html, Encoding.UTF8, cancellationToken);

        var absolute = Path.GetFullPath(outputPath);
        _logger.LogInformation("HTML report written → {Path} ({Rows} rows, {Kb:F1} KB)",
            absolute, result.RowCount, html.Length / 1024.0);

        return absolute;
    }

    // ── Document assembly ─────────────────────────────────────────────────────

    private static string BuildDocument(QueryResult result)
    {
        var rowsJson   = ReportDataSerializer.SerializeRows(result);
        var colsJson   = ReportDataSerializer.SerializeColumns(result);
        var metaJson   = ReportDataSerializer.SerializeMeta(result);
        var sqlEscaped = HtmlEncode(result.Query);

        return $$"""
<!DOCTYPE html>
<html lang="pt-BR" data-theme="dark">
<head>
<meta charset="UTF-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<meta name="generator" content="DbDumper v1.0.0"/>
<title>DbDumper Report</title>
<style>
/* ── Reset ── */
*,*::before,*::after{box-sizing:border-box;margin:0;padding:0}
html{font-size:15px;scroll-behavior:smooth}

/* ── Tokens ── */
:root{
  --bg0:#0c0e16;--bg1:#13161f;--bg2:#1c2030;--bg3:#242840;
  --bd:#2a2e48;--bd2:#363b58;
  --tx0:#e4e7f5;--tx1:#9da4c0;--tx2:#636880;
  --ac:#7c6af7;--ac2:#4ecdc4;--ac3:#f7c96a;
  --ok:#4ade80;--er:#f87171;--warn:#fbbf24;
  --shadow:0 4px 24px rgba(0,0,0,.5);
  --r:8px;--r2:12px;
  --font-ui:"Segoe UI",system-ui,-apple-system,sans-serif;
  --font-mono:"JetBrains Mono","Fira Code","Cascadia Code",ui-monospace,monospace;
  --th:46px;
}
[data-theme="light"]{
  --bg0:#f0f2fa;--bg1:#ffffff;--bg2:#f5f6fb;--bg3:#eaecf5;
  --bd:#d0d4e8;--bd2:#b8bdd6;
  --tx0:#1a1d2e;--tx1:#4a4f6a;--tx2:#8890aa;
  --ac:#5b4fd4;--ac2:#2ba89e;--ac3:#c4900a;
  --ok:#16a34a;--er:#dc2626;--warn:#d97706;
}

/* ── Base ── */
body{font-family:var(--font-ui);background:var(--bg0);color:var(--tx0);
  min-height:100vh;padding:0 0 4rem}

a{color:var(--ac);text-decoration:none}
a:hover{text-decoration:underline}

/* ── Layout ── */
.page{max-width:1600px;margin:0 auto;padding:0 1.5rem}

/* ── Top bar ── */
.topbar{
  position:sticky;top:0;z-index:100;
  background:var(--bg1);border-bottom:1px solid var(--bd);
  padding:.6rem 1.5rem;
  display:flex;align-items:center;justify-content:space-between;gap:1rem;
  box-shadow:0 2px 16px rgba(0,0,0,.35);
}
.topbar-brand{display:flex;align-items:center;gap:.5rem;
  font-family:var(--font-mono);font-size:.75rem;color:var(--tx1);
  letter-spacing:.05em;white-space:nowrap}
.topbar-brand svg{width:22px;height:22px;flex-shrink:0}
.topbar-title{font-size:.95rem;font-weight:700;color:var(--tx0);
  overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.topbar-actions{display:flex;align-items:center;gap:.5rem;flex-shrink:0}

/* ── Buttons ── */
.btn{
  display:inline-flex;align-items:center;gap:.35rem;
  padding:.35rem .8rem;border-radius:6px;font-size:.78rem;font-weight:600;
  border:1px solid transparent;cursor:pointer;transition:all .15s;
  white-space:nowrap;
}
.btn-ghost{background:transparent;border-color:var(--bd);color:var(--tx1)}
.btn-ghost:hover{border-color:var(--ac);color:var(--ac);background:rgba(124,106,247,.08)}
.btn-primary{background:var(--ac);color:#fff;border-color:var(--ac)}
.btn-primary:hover{background:#6b5ce6}
.btn-sm{padding:.25rem .6rem;font-size:.72rem}

/* ── Theme toggle ── */
.theme-toggle{
  background:var(--bg2);border:1px solid var(--bd);
  border-radius:99px;padding:.25rem .6rem;
  font-size:.72rem;color:var(--tx1);cursor:pointer;
  transition:border-color .15s;
}
.theme-toggle:hover{border-color:var(--ac);color:var(--ac)}

/* ── Hero / meta section ── */
.hero{padding:1.75rem 0 1rem}
.hero-title{font-size:1.5rem;font-weight:800;letter-spacing:-.025em;
  color:var(--tx0);margin-bottom:.35rem}
.hero-sub{font-size:.8rem;color:var(--tx2);font-family:var(--font-mono)}

/* ── Meta grid ── */
.meta-grid{
  display:grid;
  grid-template-columns:repeat(auto-fill,minmax(190px,1fr));
  gap:.85rem;margin:1.25rem 0;
}
.meta-card{
  background:var(--bg1);border:1px solid var(--bd);border-radius:var(--r2);
  padding:.9rem 1.1rem;box-shadow:var(--shadow);
}
.meta-label{font-size:.65rem;font-weight:700;text-transform:uppercase;
  letter-spacing:.1em;color:var(--tx2);margin-bottom:.3rem}
.meta-val{font-family:var(--font-mono);font-size:.88rem;color:var(--tx0);
  word-break:break-all}
.meta-val.ok{color:var(--ok)}
.meta-val.er{color:var(--er)}

/* ── Badge ── */
.badge{display:inline-flex;align-items:center;gap:.3rem;
  padding:.2rem .6rem;border-radius:99px;font-size:.7rem;font-weight:700}
.badge-ok{background:rgba(74,222,128,.12);color:var(--ok);
  border:1px solid rgba(74,222,128,.25)}
.badge-er{background:rgba(248,113,113,.12);color:var(--er);
  border:1px solid rgba(248,113,113,.25)}

/* ── SQL accordion ── */
.sql-block{
  background:var(--bg1);border:1px solid var(--bd);
  border-left:3px solid var(--ac);border-radius:var(--r2);
  margin:1rem 0;overflow:hidden;
}
.sql-header{
  display:flex;align-items:center;justify-content:space-between;
  padding:.7rem 1.1rem;cursor:pointer;user-select:none;
  font-size:.7rem;font-weight:700;text-transform:uppercase;
  letter-spacing:.09em;color:var(--ac);
}
.sql-header:hover{background:rgba(124,106,247,.05)}
.sql-chevron{transition:transform .2s}
.sql-body{display:none;padding:.75rem 1.1rem 1rem;border-top:1px solid var(--bd)}
.sql-body.open{display:block}
.sql-body pre{
  font-family:var(--font-mono);font-size:.8rem;line-height:1.7;
  color:var(--tx0);white-space:pre-wrap;word-break:break-word;
}

/* ── Accordion blocks (Filtros / Ordenação / Colunas) ── */
.acc-block{
  background:var(--bg1);border:1px solid var(--bd);
  border-left:3px solid var(--bd2);border-radius:var(--r2);
  margin:.5rem 0;overflow:hidden;
}
.acc-block.acc-filters{border-left-color:var(--ac2)}
.acc-block.acc-sorts  {border-left-color:var(--ac)}
.acc-block.acc-cols   {border-left-color:var(--ok)}
.acc-header{
  display:flex;align-items:center;justify-content:space-between;
  padding:.65rem 1.1rem;cursor:pointer;user-select:none;
  font-size:.7rem;font-weight:700;text-transform:uppercase;letter-spacing:.09em;
}
.acc-block.acc-filters .acc-header{color:var(--ac2)}
.acc-block.acc-sorts   .acc-header{color:var(--ac)}
.acc-block.acc-cols    .acc-header{color:var(--ok)}
.acc-header:hover{background:rgba(124,106,247,.05)}
.acc-header-left{display:flex;align-items:center;gap:.5rem}
.acc-chevron{font-size:.65rem;transition:transform .2s}
.acc-body{display:none;padding:.75rem 1.1rem 1rem;border-top:1px solid var(--bd)}
.acc-body.open{display:block}
.acc-empty{color:var(--tx2);font-size:.78rem;font-style:italic;padding:.3rem 0}

/* ── Count badge inside accordion header ── */
.acc-badge{
  display:inline-flex;align-items:center;justify-content:center;
  min-width:18px;height:18px;padding:0 5px;
  border-radius:99px;font-size:.65rem;font-weight:700;
}
.acc-filters .acc-badge{background:rgba(78,205,196,.2);color:var(--ac2);border:1px solid rgba(78,205,196,.3)}
.acc-sorts   .acc-badge{background:rgba(124,106,247,.2);color:var(--ac);border:1px solid rgba(124,106,247,.3)}
.acc-cols    .acc-badge{background:rgba(74,222,128,.2);color:var(--ok);border:1px solid rgba(74,222,128,.3)}

/* ── Filter chips ── */
.filter-list{display:flex;flex-wrap:wrap;gap:.4rem;margin-bottom:.65rem}
.filter-chip{
  display:inline-flex;align-items:center;gap:.3rem;
  background:rgba(78,205,196,.08);border:1px solid rgba(78,205,196,.22);
  border-radius:99px;padding:.2rem .65rem .2rem .5rem;font-size:.75rem;
}
.chip-col{color:var(--ac2);font-weight:700;font-family:var(--font-mono)}
.chip-op{color:var(--tx2);font-size:.7rem;margin:0 .1rem}
.chip-val{color:var(--ac3);font-family:var(--font-mono)}
.chip-rm{
  background:none;border:none;color:var(--tx2);cursor:pointer;
  padding:0 0 0 .25rem;font-size:.9rem;line-height:1;transition:color .13s;
}
.chip-rm:hover{color:var(--er)}

/* ── Sort items ── */
.sort-list{display:flex;flex-direction:column;gap:.3rem;margin-bottom:.65rem}
.sort-item{
  display:flex;align-items:center;gap:.5rem;
  background:rgba(124,106,247,.07);border:1px solid rgba(124,106,247,.15);
  border-radius:6px;padding:.35rem .65rem;font-size:.78rem;
}
.sort-priority{
  background:var(--bg3);color:var(--tx2);border-radius:4px;
  padding:.1rem .35rem;font-family:var(--font-mono);font-size:.68rem;
  min-width:22px;text-align:center;
}
.sort-col{color:var(--ac);font-family:var(--font-mono);font-weight:600;flex:1}
.sort-dir{font-size:.7rem;font-weight:700;padding:.1rem .4rem;border-radius:4px}
.sort-dir.asc {color:var(--ok);background:rgba(74,222,128,.12)}
.sort-dir.desc{color:var(--ac3);background:rgba(247,201,106,.12)}
.sort-btns{display:flex;gap:.2rem;margin-left:auto}
.sort-btns button{
  background:var(--bg2);border:1px solid var(--bd);color:var(--tx1);
  border-radius:4px;padding:.1rem .35rem;font-size:.75rem;
  cursor:pointer;transition:all .13s;
}
.sort-btns button:hover:not(:disabled){border-color:var(--ac);color:var(--ac)}
.sort-btns button.rm:hover:not(:disabled){border-color:var(--er);color:var(--er)}
.sort-btns button:disabled{opacity:.3;cursor:default}

/* ── Column toggle grid ── */
.col-toggle-grid{display:flex;flex-wrap:wrap;gap:.35rem .9rem;margin-bottom:.65rem}
.col-toggle{
  display:flex;align-items:center;gap:.35rem;
  font-family:var(--font-mono);font-size:.78rem;color:var(--tx0);
  cursor:pointer;user-select:none;
}
.col-toggle input[type=checkbox]{accent-color:var(--ok);cursor:pointer;width:14px;height:14px}
.col-toggle:hover span{color:var(--ok)}

/* ── Accordion inline form ── */
.acc-form{
  display:flex;flex-wrap:wrap;align-items:flex-end;gap:.5rem;
  padding:.65rem .8rem;background:var(--bg2);
  border-radius:var(--r);border:1px solid var(--bd);margin-top:.6rem;
}
.acc-form-field{display:flex;flex-direction:column;gap:.2rem;min-width:110px}
.acc-form-field label{
  font-size:.63rem;color:var(--tx2);font-weight:700;
  text-transform:uppercase;letter-spacing:.07em;
}
.acc-form-field select,.acc-form-field input[type=text]{
  background:var(--bg1);border:1px solid var(--bd);border-radius:5px;
  color:var(--tx0);font-size:.8rem;padding:.32rem .55rem;outline:none;
  font-family:var(--font-mono);
}
.acc-form-field input[type=text]{flex:1}
.acc-form-field select:focus,.acc-form-field input[type=text]:focus{border-color:var(--ac)}
.acc-form-field input[type=text]::placeholder{color:var(--tx2)}
.acc-form-actions{display:flex;gap:.4rem;align-items:flex-end;margin-left:auto}

/* ── Sort priority indicator on th ── */
th[data-sort-pri]::after{
  content:attr(data-sort-pri);
  font-size:.6em;vertical-align:super;color:var(--ac);margin-left:.1em;
}

/* ── Toolbar ── */
.toolbar{
  display:flex;align-items:center;flex-wrap:wrap;gap:.65rem;
  background:var(--bg1);border:1px solid var(--bd);
  border-radius:var(--r2) var(--r2) 0 0;
  padding:.75rem 1rem;
  border-bottom:none;
}
.search-wrap{position:relative;flex:1;min-width:200px;max-width:380px}
.search-wrap svg{
  position:absolute;left:.7rem;top:50%;transform:translateY(-50%);
  width:14px;height:14px;stroke:var(--tx2);pointer-events:none;
}
#searchInput{
  width:100%;padding:.45rem .75rem .45rem 2.1rem;
  background:var(--bg2);border:1px solid var(--bd);border-radius:6px;
  color:var(--tx0);font-size:.83rem;outline:none;
  transition:border-color .2s;
}
#searchInput:focus{border-color:var(--ac)}
#searchInput::placeholder{color:var(--tx2)}
.row-counter{
  font-family:var(--font-mono);font-size:.75rem;
  color:var(--tx1);white-space:nowrap;margin-left:auto;
}
.row-counter strong{color:var(--ac2)}

/* ── Table wrapper ── */
.table-wrap{
  background:var(--bg1);border:1px solid var(--bd);
  border-top:none;border-radius:0 0 var(--r2) var(--r2);
  overflow:hidden;box-shadow:var(--shadow);
}
.table-scroll{overflow-x:auto;max-height:68vh;overflow-y:auto}

/* ── Table ── */
table{width:100%;border-collapse:collapse;font-size:.82rem}
thead{position:sticky;top:0;z-index:10}
thead tr{background:var(--bg3)}

th{
  padding:.65rem 1rem;text-align:left;white-space:nowrap;
  font-family:var(--font-mono);font-size:.68rem;font-weight:700;
  text-transform:uppercase;letter-spacing:.07em;color:var(--tx2);
  border-bottom:1px solid var(--bd2);border-right:1px solid var(--bd);
  cursor:pointer;user-select:none;position:relative;
  transition:color .15s,background .15s;
}
th:last-child{border-right:none}
th:hover{color:var(--ac);background:rgba(124,106,247,.07)}
th.sort-asc .sort-icon::after{content:" ↑";color:var(--ac)}
th.sort-desc .sort-icon::after{content:" ↓";color:var(--ac)}
th .sort-icon::after{content:" ⇅";color:var(--tx2);font-size:.7em}
th.sort-asc,.th.sort-desc{color:var(--ac)}

.th-inner{display:flex;align-items:center;gap:.25rem}

/* ── Row num gutter ── */
th.gutter,td.gutter{
  width:52px;min-width:52px;max-width:52px;
  text-align:right;padding-right:.75rem;
  color:var(--tx2);font-size:.72rem;
  background:var(--bg2) !important;
  border-right:1px solid var(--bd2) !important;
  cursor:default;
  font-family:var(--font-mono);
}
th.gutter{cursor:default}
th.gutter:hover{color:var(--tx2);background:var(--bg2) !important}

tbody tr{border-bottom:1px solid var(--bd);transition:background .12s}
tbody tr:last-child{border-bottom:none}
tbody tr:hover{background:rgba(124,106,247,.06)}
tbody tr:hover td.gutter{background:rgba(124,106,247,.06) !important}

td{
  padding:.6rem 1rem;color:var(--tx0);
  font-family:var(--font-mono);font-size:.8rem;
  white-space:nowrap;max-width:420px;
  overflow:hidden;text-overflow:ellipsis;
  border-right:1px solid var(--bd);
}
td:last-child{border-right:none}
td.null-cell{color:var(--tx2);font-style:italic}
td.num-cell{text-align:right;color:var(--ac3)}

/* ── Highlight match ── */
mark{
  background:rgba(247,201,106,.28);color:var(--ac3);
  border-radius:2px;padding:0 1px;
}

/* ── Empty state ── */
.empty-state{
  padding:4rem 2rem;text-align:center;color:var(--tx2);
  font-size:.9rem;
}
.empty-state svg{width:48px;height:48px;margin:0 auto 1rem;display:block;
  stroke:var(--tx2);opacity:.4}

/* ── Error panel ── */
.error-panel{
  background:rgba(248,113,113,.07);border:1px solid rgba(248,113,113,.22);
  border-radius:var(--r2);padding:1.5rem;margin:1.25rem 0;
}
.error-panel h3{color:var(--er);margin-bottom:.65rem;font-size:1rem}
.error-panel pre{font-family:var(--font-mono);font-size:.82rem;
  white-space:pre-wrap;word-break:break-word}

/* ── Pagination ── */
.pager{
  display:flex;align-items:center;justify-content:space-between;
  flex-wrap:wrap;gap:.5rem;
  background:var(--bg1);border:1px solid var(--bd);
  border-top:none;border-radius:0 0 var(--r2) var(--r2);
  padding:.6rem 1rem;
}
.pager-info{font-size:.75rem;color:var(--tx2);font-family:var(--font-mono)}
.pager-btns{display:flex;gap:.3rem;flex-wrap:wrap}
.pager-btn{
  background:var(--bg2);border:1px solid var(--bd);
  color:var(--tx1);padding:.25rem .6rem;border-radius:5px;
  font-size:.75rem;cursor:pointer;transition:all .13s;min-width:32px;
  text-align:center;
}
.pager-btn:hover{border-color:var(--ac);color:var(--ac)}
.pager-btn.active{background:var(--ac);border-color:var(--ac);color:#fff}
.pager-btn:disabled{opacity:.35;cursor:default}
.pager-size{
  background:var(--bg2);border:1px solid var(--bd);
  color:var(--tx1);border-radius:5px;font-size:.75rem;
  padding:.25rem .4rem;cursor:pointer;outline:none;
}
.pager-size:focus{border-color:var(--ac)}

/* ── Footer ── */
.footer{
  margin-top:2.5rem;padding-top:1.25rem;
  border-top:1px solid var(--bd);
  text-align:center;font-size:.72rem;color:var(--tx2);
}

/* ── Scrollbars ── */
::-webkit-scrollbar{width:7px;height:7px}
::-webkit-scrollbar-track{background:var(--bg0)}
::-webkit-scrollbar-thumb{background:var(--bd2);border-radius:99px}
::-webkit-scrollbar-thumb:hover{background:var(--ac)}

/* ── Responsive ── */
@media(max-width:640px){
  .meta-grid{grid-template-columns:repeat(2,1fr)}
  .topbar-title{display:none}
  .acc-form{flex-direction:column}
  .acc-form-actions{margin-left:0}
}
</style>
</head>
<body>

<!-- ── TOP BAR ─────────────────────────────────────────────────────────────── -->
<div class="topbar">
  <div style="display:flex;align-items:center;gap:.75rem;min-width:0">
    <div class="topbar-brand">
      <svg viewBox="0 0 32 32" fill="none" xmlns="http://www.w3.org/2000/svg">
        <ellipse cx="16" cy="8" rx="12" ry="5" fill="#7c6af7" opacity=".9"/>
        <path d="M4 8v8c0 2.76 5.37 5 12 5s12-2.24 12-5V8" fill="#7c6af7" opacity=".45"/>
        <path d="M4 16v8c0 2.76 5.37 5 12 5s12-2.24 12-5v-8" fill="#7c6af7" opacity=".2"/>
      </svg>
      DbDumper
    </div>
    <div id="topTitle" class="topbar-title"></div>
  </div>
  <div class="topbar-actions">
    <button class="btn btn-ghost btn-sm" onclick="exportCSV()">
      <svg xmlns="http://www.w3.org/2000/svg" width="13" height="13" viewBox="0 0 24 24"
           fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
        <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
        <polyline points="7 10 12 15 17 10"/>
        <line x1="12" y1="15" x2="12" y2="3"/>
      </svg>
      Exportar CSV
    </button>
    <button class="theme-toggle" onclick="toggleTheme()" title="Alternar tema">☀ / ☽</button>
  </div>
</div>

<!-- ── PAGE ────────────────────────────────────────────────────────────────── -->
<div class="page">

  <!-- HERO -->
  <div class="hero">
    <div id="heroTitle" class="hero-title"></div>
    <div id="heroSub"   class="hero-sub"></div>
  </div>

  <!-- META GRID -->
  <div class="meta-grid" id="metaGrid"></div>

  <!-- SQL ACCORDION -->
  <div class="sql-block" id="sqlBlock">
    <div class="sql-header" onclick="toggleSql()">
      <span>SQL Executado</span>
      <span class="sql-chevron" id="sqlChevron">▼</span>
    </div>
    <div class="sql-body" id="sqlBody">
      <pre>{{sqlEscaped}}</pre>
    </div>
  </div>

  <!-- ── FILTROS ACCORDION ───────────────────────────────────────────────── -->
  <div class="acc-block acc-filters">
    <div class="acc-header" onclick="toggleAcc('filters')">
      <div class="acc-header-left">
        <span>Filtros</span>
        <span class="acc-badge" id="badge-filters" style="display:none"></span>
      </div>
      <span class="acc-chevron" id="chev-filters">▼</span>
    </div>
    <div class="acc-body" id="acc-filters">
      <div class="filter-list" id="filter-list">
        <div class="acc-empty">Nenhum filtro ativo — exibindo todos os resultados.</div>
      </div>
      <div class="acc-form">
        <div class="acc-form-field">
          <label>Coluna</label>
          <select id="filter-col-sel"></select>
        </div>
        <div class="acc-form-field">
          <label>Operador</label>
          <select id="filter-op-sel">
            <option value="=">=  Igual</option>
            <option value="!=">≠  Diferente</option>
            <option value="contains">⊃  Contém</option>
            <option value=">">&gt;  Maior que</option>
            <option value="<">&lt;  Menor que</option>
            <option value=">=">&ge;  Maior ou igual</option>
            <option value="<=">&le;  Menor ou igual</option>
          </select>
        </div>
        <div class="acc-form-field" style="flex:1;min-width:140px">
          <label>Valor</label>
          <input id="filter-val-inp" type="text" placeholder="Valor do filtro…"/>
        </div>
        <div class="acc-form-actions">
          <button class="btn btn-primary btn-sm" onclick="addFilter()">+ Adicionar</button>
          <button class="btn btn-ghost btn-sm"   onclick="clearFilters()">Limpar todos</button>
        </div>
      </div>
    </div>
  </div>

  <!-- ── ORDENAÇÃO ACCORDION ────────────────────────────────────────────── -->
  <div class="acc-block acc-sorts">
    <div class="acc-header" onclick="toggleAcc('sorts')">
      <div class="acc-header-left">
        <span>Ordenação</span>
        <span class="acc-badge" id="badge-sorts" style="display:none"></span>
      </div>
      <span class="acc-chevron" id="chev-sorts">▼</span>
    </div>
    <div class="acc-body" id="acc-sorts">
      <div class="sort-list" id="sort-list">
        <div class="acc-empty">Nenhuma ordenação ativa — ordem original do banco.</div>
      </div>
      <div class="acc-form">
        <div class="acc-form-field">
          <label>Coluna</label>
          <select id="sort-col-sel"></select>
        </div>
        <div class="acc-form-field">
          <label>Direção</label>
          <select id="sort-dir-sel">
            <option value="asc">↑ ASC (crescente)</option>
            <option value="desc">↓ DESC (decrescente)</option>
          </select>
        </div>
        <div class="acc-form-actions">
          <button class="btn btn-primary btn-sm" onclick="addSort()">+ Adicionar</button>
          <button class="btn btn-ghost btn-sm"   onclick="clearSorts()">Limpar todas</button>
        </div>
      </div>
    </div>
  </div>

  <!-- ── COLUNAS ACCORDION ──────────────────────────────────────────────── -->
  <div class="acc-block acc-cols">
    <div class="acc-header" onclick="toggleAcc('cols')">
      <div class="acc-header-left">
        <span>Colunas</span>
        <span class="acc-badge" id="badge-cols" style="display:none"></span>
      </div>
      <span class="acc-chevron" id="chev-cols">▼</span>
    </div>
    <div class="acc-body" id="acc-cols">
      <div class="col-toggle-grid" id="col-toggle-grid"></div>
      <div style="display:flex;gap:.4rem;margin-top:.35rem">
        <button class="btn btn-ghost btn-sm" onclick="selectAllCols()">✓ Todas</button>
        <button class="btn btn-ghost btn-sm" onclick="selectNoCols()">✗ Nenhuma</button>
      </div>
    </div>
  </div>

  <!-- ERROR (hidden if success) -->
  <div class="error-panel" id="errorPanel" style="display:none">
    <h3>Erro na Execução</h3>
    <pre id="errorMsg"></pre>
  </div>

  <!-- TOOLBAR -->
  <div class="toolbar" id="toolbar">
    <div class="search-wrap">
      <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none"
           stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
        <circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/>
      </svg>
      <input id="searchInput" type="search" placeholder="Buscar em todas as colunas…"
             autocomplete="off" spellcheck="false"/>
    </div>
    <div class="row-counter" id="rowCounter">
      <strong id="rcFiltered">—</strong> / <span id="rcTotal">—</span> linhas
    </div>
    <label style="font-size:.73rem;color:var(--tx2);display:flex;align-items:center;gap:.35rem">
      Linhas por página
      <select class="pager-size" id="pageSize" onchange="onPageSizeChange()">
        <option value="25">25</option>
        <option value="50">50</option>
        <option value="100" selected>100</option>
        <option value="250">250</option>
        <option value="0">Todas</option>
      </select>
    </label>
  </div>

  <!-- TABLE -->
  <div class="table-wrap">
    <div class="table-scroll">
      <table id="dataTable">
        <thead id="thead"></thead>
        <tbody id="tbody"></tbody>
      </table>
      <div class="empty-state" id="emptyState" style="display:none">
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none"
             stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
          <circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/>
          <line x1="8" y1="11" x2="14" y2="11"/>
        </svg>
        Nenhum resultado encontrado para os filtros ativos.
      </div>
    </div>
  </div>

  <!-- PAGINATION -->
  <div class="pager" id="pager">
    <div class="pager-info" id="pagerInfo"></div>
    <div class="pager-btns" id="pagerBtns"></div>
  </div>

  <!-- FOOTER -->
  <div class="footer">
    Gerado por <strong>DbDumper v1.0.0</strong> &mdash;
    Relatório 100% offline &mdash; Nenhuma dependência externa.
  </div>
</div>

<!-- ── DATA INJECTION ───────────────────────────────────────────────────────── -->
<script>
/* injected by DbDumper — System.Text.Json serialisation */
const tableData = {{rowsJson}};
const tableCols = {{colsJson}};
const tableMeta = {{metaJson}};
</script>

<!-- ── TABLE ENGINE ─────────────────────────────────────────────────────────── -->
<script>
(function () {
  'use strict';

  // ── State ─────────────────────────────────────────────────────────────────
  var filteredRows    = [];
  var activeFilters   = [];   // [{col, op, val}]
  var activeSorts     = [];   // [{col, dir:'asc'|'desc'}]
  var visibleColFields = null; // null = all; Set<string> = specific subset
  var currentPage     = 1;
  var pageSize        = 100;
  var searchQuery     = '';

  // ── Init ──────────────────────────────────────────────────────────────────
  document.addEventListener('DOMContentLoaded', function () {
    applyMeta();
    if (!tableMeta.success) { showError(); return; }
    initAccordions();
    applyAll();
    wireSearch();
  });

  // ── Visible-columns helper ─────────────────────────────────────────────────
  function getVisibleCols() {
    if (!visibleColFields) return tableCols;
    return tableCols.filter(function (c) { return visibleColFields.has(c.field); });
  }

  // ── Core pipeline: col-filters → search → multi-sort → render ─────────────
  function applyAll() {
    var rows = tableData.slice();

    // 1. Column filters
    if (activeFilters.length > 0) {
      rows = rows.filter(function (row) {
        return activeFilters.every(function (f) {
          return matchFilter(row[f.col], f.op, f.val);
        });
      });
    }

    // 2. Global search (only across visible columns)
    if (searchQuery) {
      var fields = getVisibleCols().map(function (c) { return c.field; });
      rows = rows.filter(function (row) {
        return fields.some(function (field) {
          var v = row[field];
          return v !== null && v !== undefined &&
            String(v).toLowerCase().indexOf(searchQuery) !== -1;
        });
      });
    }

    // 3. Multi-column sort
    if (activeSorts.length > 0) {
      rows.sort(function (a, b) {
        for (var i = 0; i < activeSorts.length; i++) {
          var s   = activeSorts[i];
          var col = null;
          for (var j = 0; j < tableCols.length; j++) {
            if (tableCols[j].field === s.col) { col = tableCols[j]; break; }
          }
          var va = a[s.col], vb = b[s.col];
          if (va === vb) continue;
          if (va === null || va === undefined) return s.dir === 'asc' ? 1  : -1;
          if (vb === null || vb === undefined) return s.dir === 'asc' ? -1 :  1;
          var cmp;
          if (col && col.numeric) {
            cmp = parseFloat(va) - parseFloat(vb);
            if (isNaN(cmp)) cmp = String(va).localeCompare(String(vb));
          } else {
            cmp = String(va).localeCompare(String(vb), undefined, { numeric: true, sensitivity: 'base' });
          }
          if (cmp !== 0) return s.dir === 'asc' ? cmp : -cmp;
        }
        return 0;
      });
    }

    filteredRows = rows;
    currentPage  = 1;
    document.getElementById('rcFiltered').textContent = fmt(filteredRows.length);
    rebuildHeader();
    renderBody();
    renderPager();
    updateBadges();
  }

  function matchFilter(val, op, fv) {
    if (val === null || val === undefined) {
      return op === '!=' ? true : false;
    }
    var cell = String(val).toLowerCase();
    var f    = fv.toLowerCase();
    switch (op) {
      case '=':        return cell === f;
      case '!=':       return cell !== f;
      case 'contains': return cell.indexOf(f) !== -1;
      case '>':        return cmpNumStr(val, fv) > 0;
      case '<':        return cmpNumStr(val, fv) < 0;
      case '>=':       return cmpNumStr(val, fv) >= 0;
      case '<=':       return cmpNumStr(val, fv) <= 0;
      default:         return true;
    }
  }

  function cmpNumStr(a, b) {
    var na = parseFloat(a), nb = parseFloat(b);
    if (!isNaN(na) && !isNaN(nb)) return na < nb ? -1 : na > nb ? 1 : 0;
    return String(a).localeCompare(String(b), undefined, { sensitivity: 'base' });
  }

  // ── Meta ──────────────────────────────────────────────────────────────────
  function applyMeta() {
    document.title = 'DbDumper — ' + tableMeta.title;
    document.getElementById('topTitle').textContent  = tableMeta.title;
    document.getElementById('heroTitle').textContent = tableMeta.title;
    document.getElementById('heroSub').textContent   =
      tableMeta.executedAt + '  ·  ' + tableMeta.provider + ' / ' + tableMeta.alias;

    var statusBadge = tableMeta.success
      ? '<span class="badge badge-ok">✓ Sucesso</span>'
      : '<span class="badge badge-er">✗ Falhou</span>';

    var cards = [
      { label: 'Status',       val: statusBadge,        raw: true },
      { label: 'Provider',     val: tableMeta.provider            },
      { label: 'Conexão',      val: tableMeta.alias               },
      { label: 'Linhas',       val: fmt(tableMeta.rowCount)       },
      { label: 'Colunas',      val: fmt(tableMeta.colCount)       },
      { label: 'Executado em', val: tableMeta.executedAt          },
      { label: 'Tempo',        val: tableMeta.elapsed             },
    ];

    var grid = document.getElementById('metaGrid');
    cards.forEach(function (c) {
      var card = document.createElement('div');
      card.className = 'meta-card';
      var lbl = document.createElement('div');
      lbl.className = 'meta-label';
      lbl.textContent = c.label;
      var val = document.createElement('div');
      val.className = 'meta-val';
      if (c.raw) val.innerHTML = c.val; else val.textContent = c.val;
      card.appendChild(lbl);
      card.appendChild(val);
      grid.appendChild(card);
    });

    document.getElementById('rcTotal').textContent    = fmt(tableMeta.rowCount);
    document.getElementById('rcFiltered').textContent = fmt(0);
  }

  function showError() {
    document.getElementById('toolbar').style.display   = 'none';
    document.getElementById('dataTable').style.display = 'none';
    document.getElementById('pager').style.display     = 'none';
    var ep = document.getElementById('errorPanel');
    ep.style.display = '';
    document.getElementById('errorMsg').textContent = tableMeta.error || 'Erro desconhecido.';
  }

  // ── Header (rebuilt on every applyAll, respects visibleColFields) ──────────
  function rebuildHeader() {
    var thead = document.getElementById('thead');
    thead.innerHTML = '';
    var tr = thead.insertRow();

    var gth = document.createElement('th');
    gth.className   = 'gutter';
    gth.textContent = '#';
    tr.appendChild(gth);

    getVisibleCols().forEach(function (col) {
      var th      = document.createElement('th');
      var sortIdx = -1;
      for (var i = 0; i < activeSorts.length; i++) {
        if (activeSorts[i].col === col.field) { sortIdx = i; break; }
      }
      if (sortIdx >= 0) {
        th.classList.add(activeSorts[sortIdx].dir === 'asc' ? 'sort-asc' : 'sort-desc');
        if (activeSorts.length > 1)
          th.setAttribute('data-sort-pri', sortIdx + 1);
      }
      th.innerHTML = '<div class="th-inner"><span class="sort-icon">' + esc(col.title) + '</span></div>';
      (function (field) {
        th.onclick = function () { clickSort(field); };
      })(col.field);
      tr.appendChild(th);
    });
  }

  // ── Sort (header click sets a single sort; accordion manages multi-sort) ───
  function clickSort(field) {
    var idx = -1;
    for (var i = 0; i < activeSorts.length; i++) {
      if (activeSorts[i].col === field) { idx = i; break; }
    }
    if (idx >= 0) {
      if (activeSorts[idx].dir === 'asc') {
        activeSorts[idx] = { col: field, dir: 'desc' };
      } else {
        activeSorts.splice(idx, 1);
      }
    } else {
      // Header click replaces all sorts with a single one
      activeSorts = [{ col: field, dir: 'asc' }];
    }
    applyAll();
    renderSortList();
  }

  // ── Search ────────────────────────────────────────────────────────────────
  function wireSearch() {
    var inp = document.getElementById('searchInput');
    var timer;
    inp.addEventListener('input', function () {
      clearTimeout(timer);
      timer = setTimeout(function () {
        searchQuery = inp.value.trim().toLowerCase();
        applyAll();
      }, 120);
    });
  }

  // ── Page size ─────────────────────────────────────────────────────────────
  function onPageSizeChange() {
    pageSize    = parseInt(document.getElementById('pageSize').value);
    currentPage = 1;
    renderBody();
    renderPager();
  }
  window.onPageSizeChange = onPageSizeChange;

  // ── Render body (respects visible columns) ────────────────────────────────
  function renderBody() {
    var tbody   = document.getElementById('tbody');
    tbody.innerHTML = '';

    var showAll = pageSize === 0;
    var total   = filteredRows.length;
    var start   = showAll ? 0 : (currentPage - 1) * pageSize;
    var end     = showAll ? total : Math.min(start + pageSize, total);
    var slice   = filteredRows.slice(start, end);

    var empty   = document.getElementById('emptyState');
    var tbl     = document.getElementById('dataTable');

    if (total === 0) {
      empty.style.display = '';
      tbl.style.display   = 'none';
      return;
    }
    empty.style.display = 'none';
    tbl.style.display   = '';

    var visCols = getVisibleCols();
    var frag    = document.createDocumentFragment();

    slice.forEach(function (row, relIdx) {
      var tr  = document.createElement('tr');
      var td0 = document.createElement('td');
      td0.className   = 'gutter';
      td0.textContent = String(start + relIdx + 1);
      tr.appendChild(td0);

      visCols.forEach(function (col) {
        var td  = document.createElement('td');
        var raw = row[col.field];
        if (raw === null || raw === undefined) {
          td.className   = 'null-cell';
          td.textContent = 'NULL';
        } else {
          var text = String(raw);
          if (col.numeric) td.classList.add('num-cell');
          if (searchQuery && text.toLowerCase().indexOf(searchQuery) !== -1) {
            td.innerHTML = highlightMatch(text, searchQuery);
          } else {
            td.textContent = text.length > 120 ? text.slice(0, 117) + '…' : text;
            td.title       = text.length > 120 ? text : '';
          }
        }
        tr.appendChild(td);
      });

      frag.appendChild(tr);
    });

    tbody.appendChild(frag);
  }

  function highlightMatch(text, q) {
    var safe  = esc(text.length > 120 ? text.slice(0, 117) + '…' : text);
    var safeQ = q.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    return safe.replace(new RegExp('(' + safeQ + ')', 'gi'), '<mark>$1</mark>');
  }

  // ── Pagination ────────────────────────────────────────────────────────────
  function renderPager() {
    var total   = filteredRows.length;
    var showAll = pageSize === 0;
    var pages   = showAll ? 1 : Math.max(1, Math.ceil(total / pageSize));
    currentPage = Math.min(currentPage, pages);

    var start = showAll ? 1 : (currentPage - 1) * pageSize + 1;
    var end   = showAll ? total : Math.min(currentPage * pageSize, total);

    document.getElementById('pagerInfo').textContent =
      total === 0
        ? 'Nenhum resultado'
        : 'Exibindo ' + fmt(start) + ' – ' + fmt(end) + ' de ' + fmt(total) + ' linhas';

    var btns = document.getElementById('pagerBtns');
    btns.innerHTML = '';
    if (pages <= 1) return;

    var W = 2;

    function mkBtn(label, page, active, disabled) {
      var b = document.createElement('button');
      b.className   = 'pager-btn' + (active ? ' active' : '');
      b.textContent = label;
      b.disabled    = disabled;
      b.onclick     = function () { currentPage = page; renderBody(); renderPager(); };
      btns.appendChild(b);
    }
    function mkEllipsis() {
      var s = document.createElement('span');
      s.textContent   = '…';
      s.style.cssText = 'color:var(--tx2);padding:0 .2rem;align-self:center';
      btns.appendChild(s);
    }

    mkBtn('«', 1, false, currentPage === 1);
    mkBtn('‹', currentPage - 1, false, currentPage === 1);

    var shown = {};
    for (var p = 1; p <= pages; p++) {
      if (p === 1 || p === pages || Math.abs(p - currentPage) <= W)
        shown[p] = true;
    }
    var prev = 0;
    Object.keys(shown).map(Number).sort(function (a, b) { return a - b; }).forEach(function (p) {
      if (prev && p - prev > 1) mkEllipsis();
      mkBtn(String(p), p, p === currentPage, false);
      prev = p;
    });

    mkBtn('›', currentPage + 1, false, currentPage === pages);
    mkBtn('»', pages, false, currentPage === pages);
  }

  // ── Accordion toggle ──────────────────────────────────────────────────────
  function toggleAcc(key) {
    var body = document.getElementById('acc-'  + key);
    var chev = document.getElementById('chev-' + key);
    var open = body.classList.toggle('open');
    chev.textContent = open ? '▲' : '▼';
  }
  window.toggleAcc = toggleAcc;

  function updateBadges() {
    // Filters badge
    var bf = document.getElementById('badge-filters');
    bf.textContent   = activeFilters.length;
    bf.style.display = activeFilters.length > 0 ? '' : 'none';

    // Sorts badge
    var bs = document.getElementById('badge-sorts');
    bs.textContent   = activeSorts.length;
    bs.style.display = activeSorts.length > 0 ? '' : 'none';

    // Columns badge
    var bc  = document.getElementById('badge-cols');
    var vis = visibleColFields ? visibleColFields.size : tableCols.length;
    if (visibleColFields) {
      bc.textContent   = vis + '/' + tableCols.length;
      bc.style.display = '';
    } else {
      bc.textContent   = '';
      bc.style.display = 'none';
    }
  }

  // ── Accordion init (populate selects + column checkboxes) ─────────────────
  function initAccordions() {
    // Populate column selects for filter and sort forms
    tableCols.forEach(function (col) {
      document.getElementById('filter-col-sel').add(new Option(col.title, col.field));
      document.getElementById('sort-col-sel').add(new Option(col.title, col.field));
    });

    // Build column visibility checkboxes
    var grid = document.getElementById('col-toggle-grid');
    tableCols.forEach(function (col) {
      var lbl = document.createElement('label');
      lbl.className = 'col-toggle';
      var cb  = document.createElement('input');
      cb.type    = 'checkbox';
      cb.checked = true;
      (function (field) {
        cb.onchange = function () { onToggleCol(field, cb.checked); };
      })(col.field);
      var sp = document.createElement('span');
      sp.textContent = col.title;
      lbl.appendChild(cb);
      lbl.appendChild(sp);
      grid.appendChild(lbl);
    });

    // Enter key on filter value input
    document.getElementById('filter-val-inp').addEventListener('keydown', function (e) {
      if (e.key === 'Enter') { e.preventDefault(); addFilter(); }
    });
  }

  // ── Filter CRUD ───────────────────────────────────────────────────────────
  function addFilter() {
    var col = document.getElementById('filter-col-sel').value;
    var op  = document.getElementById('filter-op-sel').value;
    var val = document.getElementById('filter-val-inp').value;
    activeFilters.push({ col: col, op: op, val: val });
    document.getElementById('filter-val-inp').value = '';
    renderFilterList();
    applyAll();
  }
  window.addFilter = addFilter;

  function removeFilter(idx) {
    activeFilters.splice(idx, 1);
    renderFilterList();
    applyAll();
  }
  window.removeFilter = removeFilter;

  function clearFilters() {
    activeFilters = [];
    renderFilterList();
    applyAll();
  }
  window.clearFilters = clearFilters;

  function renderFilterList() {
    var list = document.getElementById('filter-list');
    list.innerHTML = '';
    if (activeFilters.length === 0) {
      list.innerHTML = '<div class="acc-empty">Nenhum filtro ativo — exibindo todos os resultados.</div>';
      return;
    }
    activeFilters.forEach(function (f, i) {
      var chip = document.createElement('div');
      chip.className = 'filter-chip';
      chip.innerHTML =
        '<span class="chip-col">'  + esc(f.col)            + '</span>' +
        '<span class="chip-op">'   + opLabel(f.op)          + '</span>' +
        '<span class="chip-val">"' + esc(f.val)             + '"</span>' +
        '<button class="chip-rm" onclick="removeFilter(' + i + ')" title="Remover">×</button>';
      list.appendChild(chip);
    });
  }

  function opLabel(op) {
    var m = { '=': '=', '!=': '≠', 'contains': '⊃', '>': '>', '<': '<', '>=': '≥', '<=': '≤' };
    return m[op] || op;
  }

  // ── Sort CRUD ─────────────────────────────────────────────────────────────
  function addSort() {
    var col = document.getElementById('sort-col-sel').value;
    var dir = document.getElementById('sort-dir-sel').value;
    // Remove existing entry for this column (re-add at end = lowest priority)
    for (var i = 0; i < activeSorts.length; i++) {
      if (activeSorts[i].col === col) { activeSorts.splice(i, 1); break; }
    }
    activeSorts.push({ col: col, dir: dir });
    renderSortList();
    applyAll();
  }
  window.addSort = addSort;

  function removeSort(idx) {
    activeSorts.splice(idx, 1);
    renderSortList();
    applyAll();
  }
  window.removeSort = removeSort;

  function moveSortUp(idx) {
    if (idx <= 0) return;
    var tmp = activeSorts[idx - 1];
    activeSorts[idx - 1] = activeSorts[idx];
    activeSorts[idx]     = tmp;
    renderSortList();
    applyAll();
  }
  window.moveSortUp = moveSortUp;

  function moveSortDown(idx) {
    if (idx >= activeSorts.length - 1) return;
    var tmp = activeSorts[idx + 1];
    activeSorts[idx + 1] = activeSorts[idx];
    activeSorts[idx]     = tmp;
    renderSortList();
    applyAll();
  }
  window.moveSortDown = moveSortDown;

  function clearSorts() {
    activeSorts = [];
    renderSortList();
    applyAll();
  }
  window.clearSorts = clearSorts;

  function renderSortList() {
    var list = document.getElementById('sort-list');
    list.innerHTML = '';
    if (activeSorts.length === 0) {
      list.innerHTML = '<div class="acc-empty">Nenhuma ordenação ativa — ordem original do banco.</div>';
      return;
    }
    var last = activeSorts.length - 1;
    activeSorts.forEach(function (s, i) {
      var item = document.createElement('div');
      item.className = 'sort-item';
      item.innerHTML =
        '<span class="sort-priority">' + (i + 1) + '</span>' +
        '<span class="sort-col">' + esc(s.col) + '</span>' +
        '<span class="sort-dir ' + s.dir + '">' + (s.dir === 'asc' ? '↑ ASC' : '↓ DESC') + '</span>' +
        '<div class="sort-btns">' +
          '<button onclick="moveSortUp(' + i + ')"'   + (i === 0    ? ' disabled' : '') + ' title="Subir prioridade">↑</button>' +
          '<button onclick="moveSortDown(' + i + ')"' + (i === last ? ' disabled' : '') + ' title="Descer prioridade">↓</button>' +
          '<button class="rm" onclick="removeSort(' + i + ')" title="Remover">×</button>' +
        '</div>';
      list.appendChild(item);
    });
  }

  // ── Column visibility ─────────────────────────────────────────────────────
  function onToggleCol(field, checked) {
    if (!visibleColFields) {
      visibleColFields = new Set(tableCols.map(function (c) { return c.field; }));
    }
    if (checked) visibleColFields.add(field);
    else         visibleColFields.delete(field);
    if (visibleColFields.size === tableCols.length) visibleColFields = null;
    applyAll();
  }
  window.onToggleCol = onToggleCol;

  function selectAllCols() {
    visibleColFields = null;
    document.querySelectorAll('#col-toggle-grid input[type=checkbox]').forEach(function (cb) {
      cb.checked = true;
    });
    applyAll();
  }
  window.selectAllCols = selectAllCols;

  function selectNoCols() {
    visibleColFields = new Set();
    document.querySelectorAll('#col-toggle-grid input[type=checkbox]').forEach(function (cb) {
      cb.checked = false;
    });
    applyAll();
  }
  window.selectNoCols = selectNoCols;

  // ── SQL toggle ────────────────────────────────────────────────────────────
  function toggleSql() {
    var body = document.getElementById('sqlBody');
    var chev = document.getElementById('sqlChevron');
    var open = body.classList.toggle('open');
    chev.textContent = open ? '▲' : '▼';
  }
  window.toggleSql = toggleSql;

  // ── Theme ─────────────────────────────────────────────────────────────────
  function toggleTheme() {
    var cur = document.documentElement.getAttribute('data-theme');
    document.documentElement.setAttribute('data-theme', cur === 'dark' ? 'light' : 'dark');
  }
  window.toggleTheme = toggleTheme;

  // ── CSV Export (respects visible columns and active filters) ──────────────
  function exportCSV() {
    if (filteredRows.length === 0) { alert('Nenhum dado para exportar.'); return; }
    var visCols = getVisibleCols();
    var lines   = [visCols.map(function (c) { return csvCell(c.title); }).join(',')];
    filteredRows.forEach(function (row) {
      lines.push(visCols.map(function (col) {
        var v = row[col.field];
        return v === null || v === undefined ? '' : csvCell(String(v));
      }).join(','));
    });
    var blob = new Blob(['\uFEFF' + lines.join('\r\n')], { type: 'text/csv;charset=utf-8;' });
    var url  = URL.createObjectURL(blob);
    var a    = document.createElement('a');
    a.href     = url;
    a.download = 'dbdumper-export.csv';
    a.click();
    URL.revokeObjectURL(url);
  }
  window.exportCSV = exportCSV;

  // ── Utils ─────────────────────────────────────────────────────────────────
  function esc(s) {
    return String(s)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function fmt(n) { return Number(n).toLocaleString('pt-BR'); }

  function csvCell(v) {
    if (/[",\r\n]/.test(v)) return '"' + v.replace(/"/g, '""') + '"';
    return v;
  }

})();
</script>
</body>
</html>
""";
    }

    private static string HtmlEncode(string s) =>
        s.Replace("&", "&amp;")
         .Replace("<", "&lt;")
         .Replace(">", "&gt;")
         .Replace("\"", "&quot;")
         .Replace("'", "&#39;");
}
