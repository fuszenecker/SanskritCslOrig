#!/usr/bin/env bash
# Refresh SanskritDictionaries/Abbreviations/ from csl-pywork (the tables
# behind the Cologne web display's tooltips):
#   v02/distinctfiles/<d>/pywork/<d>ab/<d>ab_input.txt   -> <d>ab.txt   (abbreviations)
#   v02/distinctfiles/<d>/pywork/<d>auth/tooltip.txt     -> <d>auth.txt (literary sources)
# Files are stored as UTF-8 without BOM, LF line ends. Needs `gh` (or set CSL_PYWORK
# to a local csl-pywork checkout).
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
dest="$here/../SanskritDictionaries/Abbreviations"
repo=sanskrit-lexicon/csl-pywork
mkdir -p "$dest"

if [[ -n "${CSL_PYWORK:-}" ]]; then
    paths=$(cd "$CSL_PYWORK" && find v02/distinctfiles -path '*ab/*ab_input.txt' -o -path '*auth/tooltip.txt' | sort)
else
    paths=$(gh api "repos/$repo/git/trees/HEAD?recursive=1" --jq '.tree[].path' \
        | grep -E '^v02/distinctfiles/[^/]+/pywork/([^/]+ab/[^/]+ab_input|[^/]+auth/tooltip)\.txt$')
fi

for p in $paths; do
    name=$(basename "$(dirname "$p")").txt          # mwab.txt, mwauth.txt
    code=$(echo "$p" | cut -d/ -f3)
    # same rule as the bundled data: never embed tables of a non-redistributable dictionary
    if sed -e 's/#.*//' -e 's/[[:space:]]//g' "$here/bundle-exclude.txt" | grep -qx "$code"; then
        echo "skipping $name (bundle-exclude.txt)"; continue
    fi
    if [[ -n "${CSL_PYWORK:-}" ]]; then
        cat "$CSL_PYWORK/$p"
    else
        gh api -H "Accept: application/vnd.github.raw" "repos/$repo/contents/$p"
    fi | sed -e '1s/^\xEF\xBB\xBF//' -e 's/\r$//' > "$dest/$name"
    echo "updated $name"
done
