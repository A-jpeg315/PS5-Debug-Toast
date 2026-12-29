#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Uninstaller for PS5 Debug Toast on Linux (mirrors install-linux.sh XDG handling).

set -euo pipefail

MODE="user"
if [ "${1:-}" = "--system" ]; then
    MODE="system"
elif [ "${1:-}" = "--user" ] || [ -z "${1:-}" ]; then
    MODE="user"
else
    echo "Usage: ./uninstall-linux.sh [--user | --system]" >&2
    exit 2
fi

if [ "$MODE" = "system" ]; then
    BIN_DIR="/usr/local/bin"
    DATA_DIR="/usr/local/share"
else
    BIN_DIR="${HOME}/.local/bin"
    DATA_DIR="${XDG_DATA_HOME:-${HOME}/.local/share}"
fi

rm -f "${BIN_DIR}/ps5debugtoast"
rm -f "${BIN_DIR}/ps5debugtoast-desktop"
rm -f "${DATA_DIR}/applications/ps5debugtoast.desktop"
rm -f "${DATA_DIR}/icons/hicolor/scalable/apps/ps5debugtoast.svg"
rm -rf "${DATA_DIR}/ps5debugtoast"

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "${DATA_DIR}/applications" >/dev/null 2>&1 || true
fi

echo "Uninstalled PS5 Debug Toast (${MODE} mode) from ${BIN_DIR} and ${DATA_DIR}."
echo "(User config in \${XDG_CONFIG_HOME:-~/.config}/ps5debugtoast was preserved.)"
