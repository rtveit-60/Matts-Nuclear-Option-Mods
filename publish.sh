#!/bin/bash
# Uploads out/ as one release on the public repo. Usage: publish.sh <tag> "<title>"   Creates a DRAFT: check it on GitHub, then press Publish there.
cd "$(dirname "$0")" || exit 1; [ $# = 2 ] || { sed -n 2p "$0"; exit 1; }
(cd out && sha256sum -c SHA256SUMS.txt) || exit 1
. ./versions.sh; for f in Matts-Mod-Installer H-84-Black-Knight-Setup H-77-Rook-Setup Infantry-Overhaul-Setup; do [ -s "out/$f.exe" ] || { echo "missing $f.exe"; exit 1; }; done
gh release create "$1" out/*.exe out/SHA256SUMS.txt --draft --title "$2" --notes "H-84 Black Knight $H84_V, H-77 Rook $H77_V, Matt's Lightweight Infantry Overhaul $INF_V

$(cat installer/notice.txt)"
