#!/bin/sh
# Installs Trout-ulator for the current user (no root needed):
#   the program in ~/.local/share/trout-ulator, the command trout-ulator in ~/.local/bin,
#   a menu entry and an icon. "./install.sh --uninstall" removes them again.
# Trout-ulator also runs without installing: ./trout-ulator
set -e

here=$(cd "$(dirname "$0")" && pwd)
data="${XDG_DATA_HOME:-$HOME/.local/share}"
appdir="$data/trout-ulator"
bindir="$HOME/.local/bin"
desktop="$data/applications/trout-ulator.desktop"
icon="$data/icons/hicolor/256x256/apps/trout-ulator.png"

refresh() {
    command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$data/applications" >/dev/null 2>&1 || true
    command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q -t "$data/icons/hicolor" >/dev/null 2>&1 || true
}

if [ "$1" = "--uninstall" ]; then
    rm -rf "$appdir"
    rm -f "$bindir/trout-ulator" "$desktop" "$icon"
    refresh
    echo "Trout-ulator removed. Settings stay in ${XDG_CONFIG_HOME:-$HOME/.config}/Trout-ulator."
    exit 0
fi

mkdir -p "$appdir" "$bindir" "$(dirname "$desktop")" "$(dirname "$icon")"
cp "$here/trout-ulator" "$appdir/trout-ulator"
cp "$here/LICENSE" "$appdir/LICENSE"
chmod 755 "$appdir/trout-ulator"
ln -sf "$appdir/trout-ulator" "$bindir/trout-ulator"
cp "$here/trout-ulator.png" "$icon"
sed "s|@EXEC@|$appdir/trout-ulator|" "$here/trout-ulator.desktop" > "$desktop"
refresh

echo "Trout-ulator installed: $appdir"
case ":$PATH:" in
    *":$bindir:"*) echo "Start it from the menu or with: trout-ulator" ;;
    *) echo "Start it from the menu, or add $bindir to PATH to run: trout-ulator" ;;
esac
