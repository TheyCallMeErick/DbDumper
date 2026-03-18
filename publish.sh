#!/usr/bin/env bash
# ─────────────────────────────────────────────────────────────────────────────
# DbDumper — Single-file publish script
# Usage: ./publish.sh [rid]
#   rid: linux-x64 | linux-arm64 | win-x64 | win-arm64 | osx-x64 | osx-arm64
# If no RID is supplied, the current platform is detected automatically.
# ─────────────────────────────────────────────────────────────────────────────
set -euo pipefail

PROJ="DbDumper.csproj"
OUT="./publish"

detect_rid() {
  local os arch
  case "$(uname -s)" in
    Linux)  os="linux"  ;;
    Darwin) os="osx"    ;;
    MINGW*|MSYS*|CYGWIN*) os="win" ;;
    *) echo "Unknown OS"; exit 1 ;;
  esac
  case "$(uname -m)" in
    x86_64|amd64) arch="x64"   ;;
    aarch64|arm64)arch="arm64"  ;;
    *)            arch="x64"    ;;
  esac
  echo "${os}-${arch}"
}

RID="${1:-$(detect_rid)}"
DEST="${OUT}/${RID}"

echo "▶ Building DbDumper → single-file executable"
echo "  Runtime : ${RID}"
echo "  Output  : ${DEST}"
echo ""

dotnet publish "${PROJ}" \
  --configuration Release \
  --runtime "${RID}" \
  --output "${DEST}" \
  --self-contained true \
  /p:PublishSingleFile=true \
  /p:EnableCompressionInSingleFile=true \
  /p:IncludeNativeLibrariesForSelfExtract=true \
  /p:PublishTrimmed=false \
  /p:DebugType=none \
  /p:DebugSymbols=false

echo ""
echo "✓ Done!"
echo "  Binary: ${DEST}/DbDumper$([ '${RID%%"-"*}' = 'win' ] && echo '.exe' || true)"
