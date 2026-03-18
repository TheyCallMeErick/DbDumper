# ─────────────────────────────────────────────────────────────────────────────
# DbDumper — Single-file publish script (PowerShell)
# Usage: .\publish.ps1 [-RID <runtime-id>]
# ─────────────────────────────────────────────────────────────────────────────
param(
    [string]$RID = "win-x64"
)

$ErrorActionPreference = "Stop"

$dest = ".\publish\$RID"

Write-Host "▶ Building DbDumper → single-file executable" -ForegroundColor Cyan
Write-Host "  Runtime : $RID"
Write-Host "  Output  : $dest"
Write-Host ""

dotnet publish DbDumper.csproj `
    --configuration Release `
    --runtime $RID `
    --output $dest `
    --self-contained true `
    /p:PublishSingleFile=true `
    /p:EnableCompressionInSingleFile=true `
    /p:IncludeNativeLibrariesForSelfExtract=true `
    /p:PublishTrimmed=false `
    /p:DebugType=none `
    /p:DebugSymbols=false

Write-Host ""
Write-Host "✓ Done! Binary: $dest\DbDumper.exe" -ForegroundColor Green
