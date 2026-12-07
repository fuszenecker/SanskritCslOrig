#!/usr/bin/env bash
# Build sanskrit-dictionaries_<version>_<arch>.deb.
#
#   build-deb.sh VERSION RID OUTDIR [V02_DIR]       RID: linux-x64 | linux-arm64
#
# Layout:  /usr/lib/sanskrit-dictionaries/SanskritDictionaries   (binary)
#          /usr/share/sanskrit-dictionaries/v02/<code>/...         (data)
#          /usr/bin/ds -> ../lib/sanskrit-dictionaries/SanskritDictionaries
set -euo pipefail

version=${1:?usage: build-deb.sh VERSION RID OUTDIR [V02_DIR]}
rid=${2:?}
outdir=${3:?}
here=$(cd "$(dirname "$0")" && pwd)
v02=${4:-$here/../../v02}

case "$rid" in
    linux-x64) arch=amd64 ;;
    linux-arm64) arch=arm64 ;;
    *) echo "build-deb: unsupported RID $rid" >&2; exit 2 ;;
esac

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
root="$work/root"
pkg=sanskrit-dictionaries

# SD_PUBLISH_DIR: reuse an existing `publish.sh $rid` output instead of publishing again.
bindir=${SD_PUBLISH_DIR:-$work/bin}
[[ -n "${SD_PUBLISH_DIR:-}" ]] || "$here/publish.sh" "$rid" "$version" "$bindir"
install -Dm755 "$bindir/SanskritDictionaries" "$root/usr/lib/$pkg/SanskritDictionaries"
mkdir -p "$root/usr/bin"
ln -s "../lib/$pkg/SanskritDictionaries" "$root/usr/bin/ds"
"$here/stage-data.sh" "$v02" "$root/usr/share/$pkg/v02" "$root/usr/share/doc/$pkg"
install -Dm644 "$here/../README.md" "$root/usr/share/doc/$pkg/README.md"
install -Dm644 "$here/../CHANGELOG.md" "$root/usr/share/doc/$pkg/CHANGELOG.md"
install -Dm644 "$here/copyright" "$root/usr/share/doc/$pkg/copyright"
# normalise permissions regardless of the builder's umask: dirs 0755, files 0644 (binary 0755)
find "$root" -type d -exec chmod 0755 {} +
find "$root" -type f -exec chmod 0644 {} +
chmod 0755 "$root/usr/lib/$pkg/SanskritDictionaries"

# Debian reads '-' as the upstream/revision separator: 1.0.0-rc.1 -> 1.0.0~rc.1.
debversion=${version//-/\~}
size=$(du -sk "$root" | cut -f1)
mkdir -p "$root/DEBIAN"
sed -e "s/@VERSION@/$debversion/" -e "s/@ARCH@/$arch/" -e "s/@SIZE@/$size/" \
    "$here/deb-control.in" > "$root/DEBIAN/control"

mkdir -p "$outdir"
deb="$outdir/${pkg}_${debversion}_${arch}.deb"
dpkg-deb --root-owner-group -Zxz --build "$root" "$deb"
echo "build-deb: $deb"
