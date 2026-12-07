#!/usr/bin/env sh
# Install SanskritDictionaries and expose it as the `ds` command.
#
#   ./install.sh               install into ~/.local  (binary dir + ~/.local/bin/ds symlink)
#   PREFIX=/opt/x ./install.sh install elsewhere
#   ./install.sh --uninstall   remove the install and the symlink (config and index are kept)
set -eu

HERE=$(cd "$(dirname "$0")" && pwd)
PREFIX=${PREFIX:-$HOME/.local}
APP_DIR="$PREFIX/share/SanskritDictionaries"
BIN_DIR="$PREFIX/bin"
LINK="$BIN_DIR/ds"

if [ "${1:-}" = "--uninstall" ]; then
    [ -L "$LINK" ] && rm "$LINK" && echo "removed $LINK"
    [ -d "$APP_DIR" ] && rm -r "$APP_DIR" && echo "removed $APP_DIR"
    exit 0
fi

command -v dotnet >/dev/null 2>&1 || { echo "install.sh: dotnet SDK (>= 10) not found" >&2; exit 1; }

echo "Publishing to $APP_DIR …"
dotnet publish "$HERE/SanskritDictionaries/SanskritDictionaries.csproj" -c Release -o "$APP_DIR" --nologo -v quiet

mkdir -p "$BIN_DIR"
if [ -e "$LINK" ] && [ ! -L "$LINK" ]; then
    echo "install.sh: $LINK exists and is not a symlink; refusing to overwrite" >&2
    exit 1
fi
ln -sfn "$APP_DIR/SanskritDictionaries" "$LINK"
echo "Linked $LINK -> $APP_DIR/SanskritDictionaries"

# The installed binary no longer sits next to v02/, so record where the data is.
DATA_DIR=$(cd "$HERE/.." && pwd)/v02
if [ -d "$DATA_DIR" ]; then
    "$LINK" config --init --data-dir "$DATA_DIR" 2>/dev/null \
        && echo "Wrote config with data_dir = $DATA_DIR" \
        || echo "Config already exists; make sure its data_dir points at $DATA_DIR"
fi

case ":$PATH:" in
    *":$BIN_DIR:"*) ;;
    *) echo "Note: $BIN_DIR is not on your PATH." ;;
esac
echo "Done. Try:  ds kRtvA"
