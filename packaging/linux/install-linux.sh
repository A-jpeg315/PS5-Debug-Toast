#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Rootless-friendly installer for PS5 Debug Toast on Linux (Ubuntu/Debian, Fedora, Arch, SteamOS).
# Default: ~/.local/bin + ${XDG_DATA_HOME:-~/.local/share} (no sudo required).
# Pass --system for /usr/local/bin + /usr/local/share.

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
MODE="user"

if [ "${1:-}" = "--system" ]; then
    MODE="system"
elif [ "${1:-}" = "--user" ] || [ -z "${1:-}" ]; then
    MODE="user"
else
    echo "Usage: ./install-linux.sh [--user | --system]" >&2
    exit 2
fi

if [ "$MODE" = "system" ]; then
    BIN_DIR="/usr/local/bin"
    DATA_DIR="/usr/local/share"
else
    BIN_DIR="${HOME}/.local/bin"
    DATA_DIR="${XDG_DATA_HOME:-${HOME}/.local/share}"
fi

SHARE_DIR="${DATA_DIR}/ps5debugtoast"
PAYLOAD_DIR="${SHARE_DIR}/payloads"
APP_DIR="${DATA_DIR}/applications"
ICON_SVG_DIR="${DATA_DIR}/icons/hicolor/scalable/apps"

echo "Installing PS5 Debug Toast (${MODE} mode)..."
mkdir -p "$BIN_DIR" "$PAYLOAD_DIR" "$APP_DIR" "$ICON_SVG_DIR"

install -m 0755 "${SCRIPT_DIR}/bin/ps5debugtoast" "${BIN_DIR}/ps5debugtoast"
install -m 0755 "${SCRIPT_DIR}/bin/ps5debugtoast-desktop" "${BIN_DIR}/ps5debugtoast-desktop"
install -m 0644 "${SCRIPT_DIR}/payloads/"* "${PAYLOAD_DIR}/"
install -m 0644 "${SCRIPT_DIR}/share/icons/hicolor/scalable/apps/ps5debugtoast.svg" "${ICON_SVG_DIR}/ps5debugtoast.svg"

# Rewrite Exec= safely without sed delimiter/replacement hazards (handles &, |, \, spaces)
EXEC_BIN="${BIN_DIR}/ps5debugtoast-desktop"
if [[ "$EXEC_BIN" =~ [[:space:]] ]]; then
    ESCAPED_BIN="${EXEC_BIN//\\/\\\\}"
    ESCAPED_BIN="${ESCAPED_BIN//\"/\\\"}"
    EXEC_LINE="Exec=\"${ESCAPED_BIN}\""
else
    EXEC_LINE="Exec=${EXEC_BIN}"
fi

{
    while IFS= read -r line || [ -n "$line" ]; do
        case "$line" in
            Exec=*) printf '%s\n' "$EXEC_LINE" ;;
            *)      printf '%s\n' "$line" ;;
        esac
    done < "${SCRIPT_DIR}/share/applications/ps5debugtoast.desktop"
} > "${APP_DIR}/ps5debugtoast.desktop"
chmod 0644 "${APP_DIR}/ps5debugtoast.desktop"

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$APP_DIR" >/dev/null 2>&1 || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
    gtk-update-icon-cache -f -t "${DATA_DIR}/icons/hicolor" >/dev/null 2>&1 || true
fi

echo "Installed:"
echo "  CLI:      ${BIN_DIR}/ps5debugtoast"
echo "  Desktop:  ${BIN_DIR}/ps5debugtoast-desktop"
echo "  Payloads: ${PAYLOAD_DIR}"
echo "  Launcher: ${APP_DIR}/ps5debugtoast.desktop"

case ":${PATH}:" in
    *":${BIN_DIR}:"*) ;;
    *) echo "NOTE: Add '${BIN_DIR}' to your PATH to invoke 'ps5debugtoast' directly." ;;
esac
