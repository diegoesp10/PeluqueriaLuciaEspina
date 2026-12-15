#!/usr/bin/env bash
# Versión de la aplicación y sus notas, para la release de GitHub.
#   bash .github/scripts/notas-de-version.sh notas.md
# Lee <Version> de Directory.Build.props, deja en el fichero indicado su sección de CHANGELOG.md («## [X.Y.Z] - fecha»,
# hasta la siguiente «## [») y, en GitHub Actions, la versión como salida «version» del paso. Falla si la versión no es
# X.Y.Z o si el CHANGELOG no tiene notas para ella: sin notas no se publica nada.
set -euo pipefail

salida="${1:?Indica el fichero donde dejar las notas}"

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -n 1 | tr -d '[:space:]')
if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "::error file=Directory.Build.props::La versión «${version}» no tiene la forma X.Y.Z (por ejemplo 1.0.0)."
  exit 1
fi

# La sección de la versión, sin los enlaces de referencia del pie ni las líneas en blanco del principio y del final
awk -v cabecera="## [$version]" '
  index($0, cabecera) == 1 { dentro = 1; next }
  dentro && /^## \[/ { exit }
  dentro && /^\[[^]]+\]: / { next }
  dentro { lineas[++n] = $0 }
  END {
    inicio = 1; while (inicio <= n && lineas[inicio] ~ /^[[:space:]]*$/) inicio++
    while (n >= inicio && lineas[n] ~ /^[[:space:]]*$/) n--
    for (i = inicio; i <= n; i++) print lineas[i]
  }
' CHANGELOG.md > "$salida"

if ! grep -q '[^[:space:]]' "$salida"; then
  echo "::error file=CHANGELOG.md::No hay notas para la versión $version: añade la sección «## [$version] - AAAA-MM-DD» con sus cambios."
  exit 1
fi

echo "Versión $version ($(wc -l < "$salida") líneas de notas)"
if [[ -n "${GITHUB_OUTPUT:-}" ]]; then echo "version=$version" >> "$GITHUB_OUTPUT"; fi
