#!/bin/bash
# Instala «Nuestro libro de cuentas» en la carpeta Aplicaciones.
# Sirve también para actualizar: sustituye la app y NO toca tus datos.
cd "$(dirname "$0")" || exit 1
APP="LibroDeCuentas.app"

if [ ! -d "$APP" ]; then
  echo "No encuentro $APP junto a este archivo."
  read -n 1 -r -p "Pulsa una tecla para cerrar…"
  exit 1
fi

echo "Preparando la app (solo hace falta una vez)…"
xattr -cr "$APP"                                  # quita la marca de «descargado de internet»
codesign --force --deep --sign - "$APP" 2>/dev/null   # firma local, necesaria en los Mac con chip Apple

DEST="/Applications/$APP"
if [ -d "$DEST" ]; then
  echo "Actualizando la versión que ya tenías (tus datos no se tocan)…"
  rm -rf "$DEST"
fi
cp -R "$APP" /Applications/
xattr -cr "$DEST"

echo "Listo. Abriendo la app…"
open "$DEST"
