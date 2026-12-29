# PS5 Debug Toast V1.0.1 — Linux Guide

This archive contains the standalone **PS5 Debug Toast** desktop GUI (`ps5debugtoast-desktop`, Avalonia Fluent Dark) and single-file CLI (`ps5debugtoast`), plus the GPL-3.0-or-later PS5 ELF sidecar payloads (`payloads/ps5_toastd.elf` and `payloads/ps5_toast_oneshot.elf`).

## Quick Install (Rootless — SteamOS / Immutable Distros / Standard Linux)

```bash
./install-linux.sh
```

Installs to `~/.local/bin`, `~/.local/share/ps5debugtoast/payloads`, `~/.local/share/applications/ps5debugtoast.desktop`, and `~/.local/share/icons/hicolor/scalable/apps/ps5debugtoast.svg` without requiring `sudo`.

For a system-wide install (`/usr/local`):
```bash
sudo ./install-linux.sh --system
```

To uninstall (preserves your config in `~/.config/ps5debugtoast`):
```bash
./uninstall-linux.sh
```

## Runtime Notes by Distribution

- **Ubuntu 22.04/24.04 & Debian 12 (x64 & ARM64):** Works out of the box on desktop installs. Minimal headless/server systems only need `fontconfig` and `libx11-6` for the GUI (`ps5debugtoast` CLI has zero GUI dependencies).
- **Fedora 40/41 (Wayland):** Runs natively via XWayland with proper dock icon association (`StartupWMClass=ps5debugtoast`).
- **Arch Linux (KDE Plasma / Hyprland):** Runs cleanly under X11/XWayland; falls back automatically GLX -> EGL -> Software rendering.
- **SteamOS (Steam Deck Desktop Mode):** Fully compatible with read-only rootfs via rootless `./install-linux.sh`.

## CLI Examples

```bash
ps5debugtoast --check
ps5debugtoast --discover
ps5debugtoast --probe --ip 192.0.2.10
ps5debugtoast --deploy-daemon --ip 192.0.2.10
ps5debugtoast --send --ip 192.0.2.10 --title "You have earned a trophy!" --subtitle "Platinum" --icon trophy
ps5debugtoast --send-interactive --ip 192.0.2.10 --title "Debug Menu" --action-name "Open" --action-url "pssettings:play?function=debug_settings"
```

## Environment Variables

- `PS5DEBUGTOAST_CONFIG_DIR` — Override config directory (defaults to `$XDG_CONFIG_HOME/ps5debugtoast` or `~/.config/ps5debugtoast`).
- `PS5DEBUGTOAST_PAYLOAD_DIR` — Override sidecar `payloads/` directory.
