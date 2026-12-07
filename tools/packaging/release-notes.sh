#!/usr/bin/env bash
# Print the CHANGELOG.md section of one version (without its heading), for use
# as GitHub release notes. Fails if the version has no section or it is empty.
#
#   release-notes.sh VERSION [CHANGELOG]
set -euo pipefail

version=${1:?usage: release-notes.sh VERSION [CHANGELOG]}
here=$(cd "$(dirname "$0")" && pwd)
changelog=${2:-$here/../CHANGELOG.md}

notes=$(awk -v v="$version" '
    /^## \[/ {
        if (found) exit
        if (index($0, "## [" v "]") == 1) { found = 1; next }
    }
    found { print }
    END { if (!found) exit 3 }
' "$changelog") || { echo "release-notes: no '## [$version]' section in $changelog" >&2; exit 1; }

# trim leading/trailing blank lines
notes=$(printf '%s\n' "$notes" | sed -e '/./,$!d' | sed -e ':a' -e '/^\n*$/{$d;N;ba' -e '}')
if [[ -z "${notes//[[:space:]]/}" ]]; then
    echo "release-notes: section [$version] is empty" >&2
    exit 1
fi
printf '%s\n' "$notes"
