#!/usr/bin/env bash
# Genera «LibroDeCuentas.app» (con su icono) y un .zip listo para pasar a otro Mac.
#
#   build/package-mac.sh              → Mac con chip Apple (M1, M2, M3…)   [por defecto]
#   build/package-mac.sh osx-x64      → Mac con chip Intel
#
# Funciona en macOS y también en Linux (el .zip resultante se firma localmente al instalar).
set -euo pipefail

export AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

RID="${1:-osx-arm64}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJECT="$ROOT/src/LibroDeCuentas.Desktop/LibroDeCuentas.Desktop.csproj"
VERSION="$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' "$PROJECT" | head -1)"
DIST="$ROOT/dist/$RID"
STAGE="$DIST/Nuestro libro de cuentas"
APP="$STAGE/LibroDeCuentas.app"
ZIP="$ROOT/dist/NuestroLibroDeCuentas-$VERSION-$RID.zip"

echo "▸ Compilando ${VERSION} para ${RID}..."
rm -rf "$DIST" "$ZIP"
mkdir -p "$DIST/publish" "$APP/Contents/MacOS" "$APP/Contents/Resources"
dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained true -o "$DIST/publish" \
  -p:DebugType=None -p:DebugSymbols=false

echo "▸ Montando la app..."
cp -R "$DIST/publish/." "$APP/Contents/MacOS/"
cp "$ROOT/assets/NuestroLibro.icns" "$APP/Contents/Resources/NuestroLibro.icns"
sed "s/@VERSION@/$VERSION/g" "$ROOT/build/Info.plist" > "$APP/Contents/Info.plist"
chmod +x "$APP/Contents/MacOS/LibroDeCuentas"

if command -v codesign >/dev/null 2>&1; then
  echo "▸ Firmando en local (ad-hoc)..."
  codesign --force --deep --sign - "$APP"
fi

cp "$ROOT/build/Instalar.command" "$ROOT/build/LEEME.txt" "$STAGE/"
chmod +x "$STAGE/Instalar.command"

echo "▸ Creando el .zip..."
mkdir -p "$ROOT/dist"
( cd "$DIST"
  if command -v ditto >/dev/null 2>&1; then
    ditto -c -k --keepParent "Nuestro libro de cuentas" "$ZIP"
  else
    zip -qry "$ZIP" "Nuestro libro de cuentas"
  fi )

echo "✔ Listo: ${ZIP}"
