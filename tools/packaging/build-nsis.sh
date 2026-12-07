#!/usr/bin/env bash
# Build SanskritDictionaries-<version>-win-x64-setup.exe with makensis (runs on Linux).
#
#   build-nsis.sh VERSION OUTDIR [V02_DIR]
set -euo pipefail

version=${1:?usage: build-nsis.sh VERSION OUTDIR [V02_DIR]}
outdir=${2:?}
here=$(cd "$(dirname "$0")" && pwd)
v02=${3:-$here/../../v02}

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
stage="$work/stage"

# SD_PUBLISH_DIR: reuse an existing `publish.sh win-x64` output instead of publishing again.
bindir=${SD_PUBLISH_DIR:-$work/bin}
[[ -n "${SD_PUBLISH_DIR:-}" ]] || "$here/publish.sh" win-x64 "$version" "$bindir"
mkdir -p "$stage/docs"
cp "$bindir/SanskritDictionaries.exe" "$stage/"
# `ds` on Windows: a shim next to the exe (the Linux packages use a symlink).
printf '@"%%~dp0SanskritDictionaries.exe" %%*\r\n' > "$stage/ds.cmd"
"$here/stage-data.sh" "$v02" "$stage/v02" "$stage/docs"
cp "$here/../README.md" "$here/../CHANGELOG.md" "$stage/docs/"
sed 's/$/\r/' "$here/copyright" > "$stage/docs/copyright.txt"

numversion=$(echo "$version" | sed -E 's/^([0-9]+\.[0-9]+\.[0-9]+).*/\1/')
mkdir -p "$outdir"
out="$(cd "$outdir" && pwd)/SanskritDictionaries-${version}-win-x64-setup.exe"
makensis -V2 -DVERSION="$version" -DNUMVERSION="$numversion" -DSTAGE="$stage" -DOUTFILE="$out" "$here/installer.nsi"
echo "build-nsis: $out"
