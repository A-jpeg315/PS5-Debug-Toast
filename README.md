<h1 align="center">
  <img src="docs/artwork/banner.svg" width="100%" alt="PS5 Debug Toast V1.0">
</h1>

<p align="center">
  <strong>PS5 (FW 1.00–14.42) &nbsp;·&nbsp; Windows 11, Linux x64/ARM64 &amp; CLI &nbsp;·&nbsp; Release V1.0</strong>
</p>

<p align="center">
  <a href="#-v10-at-a-glance">At a Glance</a> &nbsp;·&nbsp;
  <a href="#whats-inside-v10">What’s Inside</a> &nbsp;·&nbsp;
  <a href="#architecture">Architecture</a> &nbsp;·&nbsp;
  <a href="#payload-compatibility">Compatibility</a> &nbsp;·&nbsp;
  <a href="#before-installing--getting-started">Getting Started</a> &nbsp;·&nbsp;
  <a href="#downloads">Downloads</a> &nbsp;·&nbsp;
  <a href="#build-from-source">Build</a> &nbsp;·&nbsp;
  <a href="#source-license-and-credits">License</a>
</p>

## ✨ V1.0 at a Glance

| Category | Highlights |
|---|---|
| 🖥️ **Desktop Command Desk** | Branded native **WinUI 3** (`MicaBackdrop` BaseAlt) for Windows 11 and **Avalonia Fluent Dark** for Linux x64/ARM64 & SteamOS — 4-tab layout with zero Chromium/Electron overhead and Workstation GC low-RAM defaults. |
| ⚡ **Custom `ps5_toastd.elf` Daemon** | Persistent TCP `:6969` JSON-line daemon (`132 KB`, `ELF64 ET_DYN PIE`) delivering `<10 ms` toasts, full `0xC30`-byte `OrbisNotificationRequest` native `cxml://` artwork, and **`InteractiveToastTemplateB`** deep-link buttons. |
| 🎯 **Dual-ABI One-Shot Fallback** | SDK-compiled **`ps5_toast_oneshot.elf`** (`103 KB`) patched in place via `Ps5ElfBuilder` so native-icon notifications work cleanly across both legacy `:9020` (`sceKernelDlsym`) and modern `:9021` (`getpid` + kernel R/W) loaders. |
| 🤖 **Headless CLI & Automation** | Trimmed single-file **`ps5debugtoast`** binary with `--json` output for OBS, Stream Deck, Home Assistant, and shell scripts — deploy, probe, discover, send interactive buttons, or run timed sequences. |
| 🧩 **Payload Coexistence** | Zero global kernel hooks, zero `SceShellCore` injection, zero port overlap with **`kstuff`**, **`ShadowMountPlus`**, **`ps5debug`**, **`elfldr`**, or **`etaHEN`**. Only `libkernel_web.sprx` and `libSceLibcInternal.sprx` in `DT_NEEDED`. |
| 🛡️ **Security & Hardening** | Depth-aware JSON parser, UTF-16 surrogate pair decoding, UTF-8 safe truncation, strict URI/path-traversal guards, `SIGPIPE`-safe sockets, monotonic frame deadlines, and verified clean leak scan (`0` private paths/IPs). |

---

## What’s Inside V1.0

### 🖥️ 4-Tab Command Desk (Windows 11 & Linux)
- **Preset Deck:** 56 curated presets across 7 categories plus **Favorites** and **Custom** presets, live category counts, instant search, click-to-send toggle, `F1`–`F8` hotkeys, randomizer, and JSON import/export.
- **Toast Studio:** Live **16:9 PS5 TV Notification Stage** showing honest transport fidelity (`ps5_toastd :6969 · Native + Interactive`, `ELF :9021 · Native Icons`, or `PS5Upload · Text-Only Fallback`), Trophy Tier quick-fill, dynamic tokens (`{time}`, `{date}`, `{console}`, `{ip}`, `{rand100}`, `{fps}`), Interactive Action-Button composer, 16-tile native icon picker, and recent-delivery re-fire list.
- **Sequence Director:** 10 built-in timed scripts + custom sequences with live two-way sync between a visual step timeline and monospace script editor, per-step delay overrides, Loop mode, `350 ms` safety floor, and `Esc` / Stop cancellation.
- **Console & Daemon Hub:** Embedded sidecar `ps5_toastd.elf` size and SHA-256 verification, 1-click **Deploy to PS5**, Ping, Stop, Export (`.elf`/`.c`/`.js`), transport routing, LAN discovery (DDP UDP `:9302` + `/24` sweep skipping virtual container/VPN NICs), and 7-service health matrix.

### ⚡ Custom PS5 Daemon (`elf/ps5_toastd.elf` v1.0.0)
- **Native icons + interactive buttons:** Dispatches full `0xC30`-byte `OrbisNotificationRequest` payloads (`target_id = -1`, `use_icon_image_uri = 1`, `cxml://psnotification/...` and `file:///data/...` artwork), plus `InteractiveToastTemplateB` / `ToastTemplateB` deep-link button toasts via lazy `dlopen("libSceNotification.sprx")` (no hard `DT_NEEDED`, never `dlclose()`d).
- **Hardened lifecycle:** Ignores `SIGPIPE`/`SIGCHLD`, uses `SO_NOSIGPIPE` + `MSG_NOSIGNAL`, 5-second `SO_RCVTIMEO`/`SO_SNDTIMEO`, monotonic frame deadlines, `chdir("/")`, prior-instance cleanup scoped strictly to `ps5_toastd.elf`, stdio detachment to `/dev/null` for instant EOF on `:9021`, and Rest-Mode accept rebind recovery.
- **Protocol commands (TCP `:6969`):** `toast` (default, v3.0-compatible), `interactive`, `ping` (version + live capabilities), and graceful `shutdown`.

### 🎯 Dual-ABI One-Shot ELF (`elf/ps5_toast_oneshot.elf` v1.0.0)
- Compiled with **`ps5-payload-dev/sdk` v0.50 + `crt1.o` (commit `ca939c8d`, FW 1.00–14.42)** and patched cleanly on the fly at its magic-marked `.data` block (`PS5TOAST_1SHOT!`).
- Works on both modern `:9021` loaders (`elfldr`, `etaHEN`, `websrv`) and single-threaded legacy `:9020` loaders where hand-assembled shellcode breaks.

### 🤖 Headless CLI (`ps5debugtoast`)
- Standalone trimmed single-file binary with structured `--json` output for scripting and external triggers.
- Supports `--check`, `--discover`, `--probe`, `--deploy-daemon`, `--ping-daemon`, `--stop-daemon`, `--send`, `--send-interactive`, `--sequence`, `--export-elf`, and `--presets`.

---

## Architecture

PS5 Debug Toast is **100% standalone** — zero `PS5Upload` dependency. `ToastRouter` automatically selects the fastest available transport (`Daemon :6969` → `Direct ELF :9021 / :9020` → optional `PS5Upload :19113` text-only fallback) and never misleads the preview when a fallback strips icons.

<a href="docs/artwork/architecture.svg">
  <img src="docs/artwork/architecture.svg" width="100%" alt="PS5 Debug Toast architecture: WinUI 3, Avalonia Desktop, and CLI share PS5DebugToast.Core to route notifications via ps5_toastd.elf (:6969), ps5_toast_oneshot.elf (:9021/:9020), or optional PS5Upload (:19113).">
</a>

<p align="center">
  <a href="docs/artwork/architecture.svg">Full-size diagram</a> &nbsp;·&nbsp;
  <a href="docs/PROTOCOL.md">Wire Protocol</a> &nbsp;·&nbsp;
  <a href="docs/FIRMWARE_COMPATIBILITY.md">Firmware Compatibility</a> &nbsp;·&nbsp;
  <a href="SECURITY.md">Security Policy</a>
</p>

![](docs/artwork/divider.svg)

## Payload Compatibility

Both compiled ELFs were verified with `llvm-readelf` (`ELF64`, `ET_DYN PIE`, `EM_X86_64`, `0x4000` alignment, only `libkernel_web.sprx` and `libSceLibcInternal.sprx` in `DT_NEEDED`, and `~19 KB` static RAM footprint for `ps5_toastd.elf`).

| Companion Payload | Conflict? | Notes |
|---|---|---|
| **`kstuff` / `kstuff-NG`** | None | Neither ELF touches global kernel memory, syscall hooks, or debug registers (`DR0`–`DR3`). |
| **`ShadowMount` / `ShadowMountPlus`** | None | No filesystem mounts, storage writes, or `:7777` usage. `ps5_toastd.elf` calls `chdir("/")` so it holds no mount handles. |
| **`ps5debug` / `ps5debug-NG`** | None | No `SceShellCore` injection, no `ptrace`, no `:744`/`:755`/`:3232` usage. Thread named `ps5_toastd.elf` for clean visibility. |
| **`elfldr` (`:9021` / `:9020`)** | None | Writes its ready JSON ACK then detaches stdio so `:9021` closes cleanly without stalling subsequent payloads. |
| **`etaHEN` / `ftpsrv` / `klogsrv` / `websrv`** | None | Zero port overlap (default `ps5_toastd.elf` port is TCP `:6969`, overridable via `argv[1]`). |
| **`CustomPSNotify` (JS)** | Same port | Drop-in replacement on TCP `:6969`. Run only one per port, or pass an alternate port argument to `ps5_toastd.elf`. |

> **Recommended load order:** `elfldr` → `kstuff` (and `ShadowMount`/`ps5debug` if used) → `ps5_toastd.elf`, sent sequentially. For single-threaded `:9020` hijacked-process loaders, use `ps5_toast_oneshot.elf` instead of the persistent daemon.

## Before Installing & Getting Started

Keep the **`payloads\`** folder alongside the desktop/CLI executable so 1-click deployment and integrity checks find `ps5_toastd.elf` and `ps5_toast_oneshot.elf`. Verify downloads against `SHA256SUMS.txt` before running. No copyrighted Sony firmware, SDK libraries, or games are included.

### Windows 11 (WinUI 3 + CLI)
Extract **`PS5DebugToast-V1.0-win-x64.zip`** and double-click **`PS5DebugToast.exe`** in the root folder. Requires **.NET 10 Desktop Runtime** and **Windows App Runtime 1.8**.

```text
PS5DebugToast-V1.0-win-x64/
├── PS5DebugToast.exe          # Double-click to launch (only .exe in root)
├── payloads/                  # ps5_toastd.elf, ps5_toast_oneshot.elf, C sources & GPLv3 license
├── cli/
│   └── ps5debugtoast.exe      # Headless single-file CLI for scripts, OBS & Stream Deck
└── app/                       # WinUI 3 app & runtime dependencies (leave untouched)
```

### Linux x64 / ARM64 (Ubuntu, Debian, Fedora, Arch, SteamOS)
```bash
tar -xzf ps5debugtoast-V1.0-linux-x64.tar.gz
cd ps5debugtoast-V1.0-linux-x64
./install-linux.sh          # rootless ~/.local (SteamOS-friendly)
# or: sudo ./install-linux.sh --system
```

### CLI Quick Examples
On Windows, run `cli\ps5debugtoast.exe` (or add `cli\` to `PATH`). On Linux, `install-linux.sh` puts `ps5debugtoast` on your `PATH`.
```bash
ps5debugtoast --check
ps5debugtoast --discover
ps5debugtoast --probe --ip 192.0.2.10
ps5debugtoast --deploy-daemon --ip 192.0.2.10
ps5debugtoast --send --ip 192.0.2.10 --title "You have earned a trophy!" --subtitle "Platinum" --icon trophy
ps5debugtoast --send-interactive --ip 192.0.2.10 --title "Debug Menu" --action-name "Open" --action-url "pssettings:play?function=debug_settings"
```

## Downloads

- [PS5DebugToast-V1.0-win-x64.zip](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0/PS5DebugToast-V1.0-win-x64.zip) · Windows 11 WinUI 3 + CLI (`17.9 MB`)
- [ps5debugtoast-V1.0-linux-x64.tar.gz](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0/ps5debugtoast-V1.0-linux-x64.tar.gz) · Linux x64 Avalonia Desktop + CLI (`47.9 MB`)
- [ps5debugtoast-V1.0-linux-arm64.tar.gz](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0/ps5debugtoast-V1.0-linux-arm64.tar.gz) · Linux ARM64 Avalonia Desktop + CLI (`45.3 MB`)
- [ps5_toastd-v1.0.0-ps5.elf](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0/ps5_toastd-v1.0.0-ps5.elf) · Persistent TCP `:6969` PS5 daemon (`132 KB`, GPLv3)
- [ps5_toast_oneshot-v1.0.0-ps5.elf](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0/ps5_toast_oneshot-v1.0.0-ps5.elf) · Dual-ABI `:9020`/`:9021` one-shot template (`103 KB`, GPLv3)
- [SHA256SUMS.txt](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0/SHA256SUMS.txt) · SHA-256 checksums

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

## Source, License and Credits

This repository uses a clean **dual-license aggregate boundary** (see [LICENSE](LICENSE) and [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt)):

- **MIT License:** `PS5DebugToast.Core`, `PS5DebugToast.WinUI`, `PS5DebugToast.Desktop`, `PS5DebugToast.Cli`, `PS5DebugToast.Tests`, `packaging/`, and `tools/`.
- **GNU GPL-3.0-or-later:** `elf/` and sidecar `payloads/` (`ps5_toastd.elf`, `ps5_toast_oneshot.elf`, and matching C sources), because they statically link `ps5-payload-dev/sdk` (`crt1.o` / `libc.a`). The full GPLv3 text is in [elf/LICENSE](elf/LICENSE).

Built with [ps5-payload-dev/sdk](https://github.com/ps5-payload-dev/sdk), [Windows App SDK](https://github.com/microsoft/WindowsAppSDK), [Avalonia](https://github.com/AvaloniaUI/Avalonia), [CommunityToolkit](https://github.com/CommunityToolkit/dotnet), [Lucide Icons](https://github.com/lucide-icons/lucide), and [Inter](https://github.com/rsms/inter).

All trademarks belong to their respective owners. PS5 Debug Toast is an independent open-source project and is not affiliated with or endorsed by Sony Interactive Entertainment.

<p align="center"><img src="docs/artwork/divider.svg" width="100%" alt=""></p>

<p align="center">
  <strong>— <a href="https://github.com/A-jpeg315">A-jpeg315</a></strong> &nbsp;·&nbsp;
  <a href="https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0">Release V1.0</a> &nbsp;·&nbsp;
  <a href="CHANGELOG.md">Changelog</a> &nbsp;·&nbsp;
  <a href="SECURITY.md">Security</a> &nbsp;·&nbsp;
  <a href="LICENSE">MIT</a> / <a href="elf/LICENSE">GPLv3</a>
</p>
