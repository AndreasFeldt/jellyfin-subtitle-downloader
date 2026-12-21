#!/usr/bin/env bash
# Builds the plugin and puts a zip in dist/.
#
#   ./build.sh                       build and package
#   JELLYFIN_PLUGINS_DIR=/path/to/jellyfin/data/plugins ./build.sh
#                                    also copy the plugin into that Jellyfin (restart Jellyfin afterwards)
#
# Uses the local .NET 10 SDK if there is one, otherwise Docker.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="Jellyfin.Plugin.SubtitleDownloader"
OUT="${SCRIPT_DIR}/dist/${PROJECT}"

cd "${SCRIPT_DIR}"
rm -rf "${OUT}"
mkdir -p "${OUT}"

if command -v dotnet >/dev/null 2>&1; then
  dotnet publish "${PROJECT}" -c Release -o "${SCRIPT_DIR}/dist/publish"
else
  docker run --rm -v "${SCRIPT_DIR}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 \
    dotnet publish "${PROJECT}" -c Release -o /src/dist/publish
fi

cp "dist/publish/${PROJECT}.dll" "${PROJECT}/meta.json" "${PROJECT}/icon.png" "${OUT}/"
(cd "${OUT}" && zip -qr "../${PROJECT}.zip" .)
echo "Package: dist/${PROJECT}.zip"

if [ -n "${JELLYFIN_PLUGINS_DIR:-}" ]; then
  TARGET="${JELLYFIN_PLUGINS_DIR}/SubtitleDownloaderPlus_dev"
  mkdir -p "${TARGET}"
  cp "${OUT}"/* "${TARGET}/"
  echo "Installed to ${TARGET} (restart Jellyfin)"
fi
