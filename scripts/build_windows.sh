#!/usr/bin/env bash
# Construye el ZIP autocontenido de Windows x64.
# Uso: scripts/build_windows.sh [VERSION]   (por defecto, la etiqueta de git)
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${1:-$(git -C "$ROOT" describe --tags --always 2>/dev/null || echo dev)}"
DIST="${DIST_DIR:-$ROOT/dist}"
NAME="wp-posts-export-${VERSION}-win-x64"
OUT="$DIST/$NAME"
ZIP="$DIST/${NAME}.zip"

command -v dotnet >/dev/null 2>&1 || {
    echo "Falta el SDK de .NET 10 (dotnet)." >&2
    exit 1
}
command -v zip >/dev/null 2>&1 || {
    echo "Falta 'zip'." >&2
    exit 1
}

rm -rf "$OUT" "$ZIP"
mkdir -p "$DIST"

dotnet publish "$ROOT/dotnet/WpPostsExport/WpPostsExport.csproj" \
    -c Release -r win-x64 --self-contained true \
    -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false \
    -o "$OUT"

cp "$ROOT"/README.md "$ROOT"/README.en.md "$ROOT"/README.ast.md \
   "$ROOT"/CHANGELOG.md "$ROOT"/LICENSE "$OUT"/
mkdir -p "$OUT/docs"
cp "$ROOT"/docs/WINDOWS.es.md "$ROOT"/docs/WINDOWS.en.md \
   "$ROOT"/docs/WINDOWS.ast.md "$OUT/docs/"

(cd "$DIST" && zip -qr "${NAME}.zip" "$NAME")
echo "Creado: $ZIP"
