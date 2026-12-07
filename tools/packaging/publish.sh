#!/usr/bin/env bash
# Self-contained single-file publish of SanskritDictionaries for one runtime.
#
#   publish.sh RID VERSION OUTDIR      e.g. publish.sh linux-x64 0.1.0 out/linux-x64
set -euo pipefail

rid=${1:?usage: publish.sh RID VERSION OUTDIR}
version=${2:?usage: publish.sh RID VERSION OUTDIR}
out=${3:?usage: publish.sh RID VERSION OUTDIR}
here=$(cd "$(dirname "$0")" && pwd)

dotnet publish "$here/../SanskritDictionaries/SanskritDictionaries.csproj" \
    -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:DebugType=none \
    -p:Version="$version" \
    -o "$out" --nologo
