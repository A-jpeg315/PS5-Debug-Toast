# PS5 Debug Toast V1.0

Repository: https://github.com/A-jpeg315/PS5-Debug-Toast

Standalone PlayStation 5 notification command desk for **Windows 11 (WinUI 3)**, **Linux x64 & ARM64 (Avalonia Fluent Dark)**, and **headless CLI (`ps5debugtoast`)** — featuring a custom hardened PS5 daemon (**`ps5_toastd.elf`**) with native `cxml://` artwork and **`InteractiveToastTemplateB`** action-button toasts.

Zero `PS5Upload` dependency. Low RAM (Workstation GC, no Chromium/Electron UI host).

## Features

- **4-Tab Command Desk (Windows & Linux)**
  - **Preset Deck** — 56 curated presets across 7 categories + Favorites + Custom presets, live counts, instant search, click-to-send toggle, `F1`–`F8` hotkeys, randomizer.
  - **Toast Studio** — Live **16:9 PS5 TV Notification Stage** preview with honest transport-fidelity indicator, Trophy Tier quick-fill, dynamic tokens (`{time}`, `{date}`, `{console}`, `{ip}`, `{rand100}`, `{fps}`), Interactive Action-Button composer (`InteractiveToastTemplateB`), 16-tile native icon picker, and send history re-fire.
  - **Sequence Director** — 10 built-in timed scripts + custom sequences, live-synced step timeline and monospace script editor, per-step delay overrides, Loop, `350 ms` safety floor, `Esc` / Stop cancellation.
  - **Console & Daemon Hub** — Sidecar `ps5_toastd.elf` integrity/SHA-256 display, 1-click **Deploy to PS5**, Ping, Stop, Export `.elf`/`.c`/`.js`, transport routing, LAN discovery (DDP UDP `:9302` + `/24` sweep skipping virtual container/VPN NICs), and 7-service health matrix.
- **Custom PS5 Payloads (GPL-3.0-or-later sidecar)**
  - **`ps5_toastd.elf` v1.0.0** — Persistent TCP `:6969` JSON-line daemon compiled with `ps5-payload-dev/sdk` v0.50 + `crt1.o` (commit `ca939c8d`, PS5 FW 1.00–14.42):
    - Full `0xC30`-byte `OrbisNotificationRequest` (`target_id = -1`, `use_icon_image_uri = 1`, native `cxml://` & `file:///data/` icons)
    - `InteractiveToastTemplateB` / `ToastTemplateB` button toasts via dynamic `dlopen("libSceNotification.sprx")` (no hard `DT_NEEDED`, no `dlclose()`)
    - `SIGPIPE`-safe, `SO_RCVTIMEO`/`SO_SNDTIMEO` 5 s, total monotonic frame deadline, depth-aware JSON parser, UTF-16 surrogate pair decoding, prior-instance termination, stdio detachment for instant EOF, Rest-Mode accept rebind loop
  - **`ps5_toast_oneshot.elf` v1.0.0** — Dual-ABI (`:9020` `sceKernelDlsym` + `:9021` `getpid` + kernel R/W) SDK-compiled template patched cleanly on the fly by `Ps5ElfBuilder`.
- **Standalone CLI (`ps5debugtoast`)** — Trimmed single-file binary with `--json` output for OBS, Stream Deck, Home Assistant, and shell scripts.

## Transports

1. **`Daemon :6969`** (`ps5_toastd.elf`) — Fastest (`<10 ms`), native icons + interactive deep-link buttons.
2. **`Direct ELF :9021 / :9020`** (`ps5_toast_oneshot.elf`) — One-shot fallback with full native icons.
3. **`PS5Upload Bridge`** (optional `http://127.0.0.1:19113`) — Text-only fallback (upstream discards `icon` URI).

See [docs/PROTOCOL.md](docs/PROTOCOL.md) and [docs/FIRMWARE_COMPATIBILITY.md](docs/FIRMWARE_COMPATIBILITY.md).

## Quick Start

### Windows 11 (WinUI 3 + CLI)
Extract `PS5DebugToast-V1.0-win-x64.zip` and run `PS5DebugToast.WinUI.exe` (keep the `payloads\` folder alongside the executable).
Requires `.NET 10 Desktop Runtime` and `Windows App Runtime 1.8`.

### Linux x64 / ARM64 (Ubuntu, Debian, Fedora, Arch, SteamOS)
```bash
tar -xzf ps5debugtoast-V1.0-linux-x64.tar.gz
cd ps5debugtoast-V1.0-linux-x64
./install-linux.sh          # rootless ~/.local (works on SteamOS!)
# or: sudo ./install-linux.sh --system
```

### CLI Usage
```bash
ps5debugtoast --check
ps5debugtoast --discover
ps5debugtoast --probe --ip 192.0.2.10
ps5debugtoast --deploy-daemon --ip 192.0.2.10
ps5debugtoast --send --ip 192.0.2.10 --title "You have earned a trophy!" --subtitle "Platinum" --icon trophy
ps5debugtoast --send-interactive --ip 192.0.2.10 --title "Debug Menu" --action-name "Open" --action-url "pssettings:play?function=debug_settings"
```

## Build from Source

```bash
# 1. Build PS5 ELF payloads (requires ps5-payload-dev/sdk v0.50+ with crt1.o >= ca939c8d and LLVM 18+)
export PS5_PAYLOAD_SDK=/opt/ps5-payload-sdk
./elf/build_elf.sh        # Linux / macOS / Git Bash
# or: .\elf\build_elf.ps1 # Windows PowerShell

# 2. Build & test all .NET 10 projects
dotnet build PS5DebugToast.sln -c Release
dotnet test PS5DebugToast.Tests -c Release

# 3. Full cross-platform release bundle (Windows host)
.\build_release.ps1
```

## Licensing

This repository uses a clean **dual-license aggregate boundary** (see [LICENSE](LICENSE) and [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt)):
- **MIT License:** `PS5DebugToast.Core`, `PS5DebugToast.WinUI`, `PS5DebugToast.Desktop`, `PS5DebugToast.Cli`, `PS5DebugToast.Tests`, `packaging/`, `tools/`, and legacy WinForms files.
- **GPL-3.0-or-later:** `elf/` and sidecar `payloads/` (`ps5_toastd.elf`, `ps5_toast_oneshot.elf`, and sources), because they statically link `ps5-payload-dev/sdk` (`crt1.o` / `libc.a`). Full GPLv3 text is in [elf/LICENSE](elf/LICENSE).
