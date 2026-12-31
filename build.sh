#!/bin/bash
# Makes the four downloads in out/. Usage: build.sh [all|h84|h77|infantry]...   (none = all four)
cd "$(dirname "$0")" || exit 1; . ./versions.sh; mkdir -p out; F="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
for f in "$H84_DLL" "$H84_PACK" "$H77_DLL" "$H77_PACK" "$INF_DLL" "$BLUEPRINTER" "$BEPINEX"; do [ -s "$f" ] || { echo "missing: $f"; exit 1; }; done
CSC=$(ls -d "/c/Program Files/dotnet/sdk/"*/Roslyn/bincore/csc.exe | tail -1)
make(){ # file name, window title, version, mods...
  local name=$1 title=$2 ver=$3; shift 3; local w=out/work_$name; rm -rf "$w"; mkdir -p "$w"; echo "$title" > "$w/title.txt"; : > "$w/mods.txt"; local r=() m
  for m in "$@"; do case $m in
    h84) echo "h84|H-84 Black Knight|$H84_V|BlackKnight|BlackKnight.dll|Black Knight_$H84_V.nobp|Black Knight_|$(stat -c %s "$H84_PACK")"; r+=("$H84_PACK,h84.nobp" "$H84_DLL,h84.dll");;
    h77) echo "h77|H-77 Rook|$H77_V|Rook|Rook.dll|Rook_${H77_PACK_V:-$H77_V}.nobp|Rook_|$(stat -c %s "$H77_PACK")"; r+=("$H77_PACK,h77.nobp" "$H77_DLL,h77.dll");;
    infantry) echo "infantry|Matt's Lightweight Infantry Mod|$INF_V|Infantry|Infantry.dll|||$(stat -c %s "$INF_DLL")"; r+=("$INF_DLL,infantry.dll");; esac >> "$w/mods.txt"; r+=("notes/$m.txt,$m.txt"); done
  echo "using System.Reflection; [assembly: AssemblyTitle(\"$title\")] [assembly: AssemblyProduct(\"$title\")] [assembly: AssemblyVersion(\"$ver.0\")] [assembly: AssemblyFileVersion(\"$ver.0\")]" > "$w/Info.cs"
  { echo "-nologo -noconfig -nostdlib -target:winexe -platform:x64 -optimize -langversion:7.3 -out:$w/new.exe"
    for x in mscorlib System System.Core System.Drawing System.Windows.Forms System.IO.Compression System.IO.Compression.FileSystem; do echo "-r:\"$F/$x.dll\""; done
    for x in "${r[@]}" "$w/title.txt,title.txt" "$w/mods.txt,mods.txt" "installer/licences.txt,licences.txt" "installer/notice.txt,notice.txt" "$BLUEPRINTER,blueprinter.dll" "$BEPINEX,bepinex.zip"; do echo "-res:\"${x%,*}\",${x##*,}"; done
    echo installer/Setup.cs; echo "$w/Info.cs"; } > "$w/a.rsp"
  "$CSC" "@$w/a.rsp" && mv -f "$w/new.exe" "out/$name.exe" && rm -rf "$w" && echo "built $name.exe $(stat -c %s "out/$name.exe")" || { echo "FAILED $name"; return 1; }
}
bad=0; [ $# = 0 ] && set -- all h84 h77 infantry
for t; do case $t in
  all) make Matts-Mod-Installer "Matt's Nuclear Option Mods" "$(date +%Y.%-m.%-d)" h84 h77 infantry || bad=1;;
  h84) make H-84-Black-Knight-Setup "H-84 Black Knight $H84_V" $H84_V h84 || bad=1;;
  h77) make H-77-Rook-Setup "H-77 Rook $H77_V" $H77_V h77 || bad=1;;
  infantry) make Infantry-Mod-Setup "Matt's Lightweight Infantry Mod $INF_V" $INF_V infantry || bad=1;;
  *) echo "unknown: $t"; bad=1;; esac; done
(cd out && sha256sum *.exe > SHA256SUMS.txt); exit $bad
