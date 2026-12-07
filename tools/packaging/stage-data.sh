#!/usr/bin/env bash
# Copy the redistributable dictionary sources into DEST (DEST/<code>/<code>.txt
# plus <code>header.xml, which carries each dictionary's licence) and the
# licence survey. Dictionaries listed in bundle-exclude.txt are skipped.
#
#   stage-data.sh SRC_V02 DEST [DOCS_DIR]
set -euo pipefail

src=${1:?usage: stage-data.sh SRC_V02 DEST [DOCS_DIR]}
dest=${2:?usage: stage-data.sh SRC_V02 DEST [DOCS_DIR]}
docs=${3:-}
here=$(cd "$(dirname "$0")" && pwd)

mapfile -t exclude < <(sed -e 's/#.*//' -e 's/[[:space:]]//g' "$here/bundle-exclude.txt" | grep -v '^$')

mkdir -p "$dest"
count=0
for dir in "$src"/*/; do
    code=$(basename "$dir")
    [[ -f "$dir/$code.txt" ]] || continue
    if printf '%s\n' "${exclude[@]}" | grep -qx "$code"; then
        echo "stage-data: skipping $code (bundle-exclude.txt)" >&2
        continue
    fi
    mkdir -p "$dest/$code"
    cp "$dir/$code.txt" "$dest/$code/"
    [[ -f "$dir/${code}header.xml" ]] && cp "$dir/${code}header.xml" "$dest/$code/"
    count=$((count + 1))
done
echo "stage-data: $count dictionaries staged into $dest" >&2

if [[ -n "$docs" ]]; then
    root=$(cd "$src/.." && pwd)
    mkdir -p "$docs"
    for f in LICENSE docs/LICENSE_SURVEY.md docs/LICENSE_SURVEY.csv; do
        [[ -f "$root/$f" ]] && cp "$root/$f" "$docs/"
    done
fi
