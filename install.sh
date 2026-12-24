#!/usr/bin/env bash
# Installs EngineeringCalculator for the current user and adds it to the desktop menu.
#   ./install.sh              publish (Release) and install / update
#   ./install.sh --uninstall  remove everything this script installed
set -euo pipefail

APP_ID="engineeringcalculator"
APP_NAME="EngineeringCalculator"
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC_DIR="$ROOT_DIR/src/$APP_NAME"
DATA_HOME="${XDG_DATA_HOME:-$HOME/.local/share}"

INSTALL_DIR="$DATA_HOME/$APP_NAME"
DESKTOP_FILE="$DATA_HOME/applications/$APP_ID.desktop"
ICON_FILE="$DATA_HOME/icons/hicolor/scalable/apps/$APP_ID.svg"
OLD_ICON_FILE="$DATA_HOME/icons/hicolor/256x256/apps/$APP_ID.png"  # from earlier versions

refresh_menu() {
    update-desktop-database "$DATA_HOME/applications" 2>/dev/null || true
    gtk-update-icon-cache -q "$DATA_HOME/icons/hicolor" 2>/dev/null || true
    kbuildsycoca6 --noincremental >/dev/null 2>&1 || kbuildsycoca5 >/dev/null 2>&1 || true
}

if [[ "${1:-}" == "--uninstall" ]]; then
    rm -rf "$INSTALL_DIR"
    rm -f "$DESKTOP_FILE" "$ICON_FILE" "$OLD_ICON_FILE"
    refresh_menu
    echo "$APP_NAME uninstalled."
    exit 0
fi

# The window icon (.ico) is generated from the SVG and built into the app,
# so refresh it before publishing whenever the SVG has changed.
ICON_SVG="$SRC_DIR/Assets/calculator.svg"
ICON_ICO="$SRC_DIR/Assets/calculator.ico"
if [[ ! -f "$ICON_ICO" || "$ICON_SVG" -nt "$ICON_ICO" ]]; then
    if command -v magick >/dev/null; then
        echo "Regenerating $(basename "$ICON_ICO") from $(basename "$ICON_SVG") ..."
        tmp=$(mktemp -d)
        trap 'rm -rf "$tmp"' EXIT
        pngs=()
        for n in 16 24 32 48 64 128 256; do
            magick -background none -density 384 "$ICON_SVG" -resize "${n}x${n}" "PNG32:$tmp/$n.png"
            pngs+=("$tmp/$n.png")
        done
        magick "${pngs[@]}" "$tmp/icon.ico"
        mv "$tmp/icon.ico" "$ICON_ICO"
    else
        echo "ImageMagick (magick) not found; keeping the existing $(basename "$ICON_ICO")."
    fi
fi

echo "Publishing $APP_NAME to $INSTALL_DIR ..."
rm -rf "$INSTALL_DIR"
dotnet publish "$SRC_DIR/$APP_NAME.csproj" -c Release -o "$INSTALL_DIR" --nologo -v quiet

echo "Installing icon ..."
rm -f "$OLD_ICON_FILE"
install -Dm644 "$SRC_DIR/Assets/calculator.svg" "$ICON_FILE"

echo "Creating menu entry ..."
mkdir -p "$(dirname "$DESKTOP_FILE")"
cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Version=1.5
Name=Engineering Calculator
GenericName=Calculator
Comment=A calculator for engineering work, with SI prefixes and scientific notation
Exec="$INSTALL_DIR/$APP_NAME"
Icon=$APP_ID
Terminal=false
Categories=Utility;Calculator;
Keywords=calculator;math;arithmetic;
StartupNotify=true
StartupWMClass=$APP_NAME
EOF

refresh_menu
echo "Done. Look for \"Engineering Calculator\" under Utilities in the application menu."
