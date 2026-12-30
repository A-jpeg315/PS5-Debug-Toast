# Changelog

All notable changes to PS5 Debug Toast are documented in this file.

## [V1.0.2-pre.2] - 2026-12-30

### Added
- **Animated SVG Bread & Toaster Mascot** in **Console & Daemon** on both Windows WinUI 3 (`ToasterMascotControl`) and Linux Avalonia: smoothly animates across `Sleeping`, `Cooking`, `Popped` (with lever click & sparkles), and `Burnt` states, supports click-to-preview, and respects **Reduce Motion**.
- **Settings & Accessibility Hub (`Ctrl+5`)** on both Windows and Linux with live, no-restart switching across **9 verified languages** (`en`, `es`, `fr`, `de`, `it`, `pt`, `zh`, `ko`, `ja`) and persisted accessibility options (`ThemeMode`, `ReduceMotion`, `TextScalePercent` `100%`/`115%`/`125%`, `HighContrastFocus`, `ShowKeyboardHints`, and `AutoProbeOnStartup`).
- **Copy Diagnostics & Live Probe Timestamp:** Added one-click **Copy Diagnostics** and `Checked HH:mm:ss` timestamps to both platforms, plus richer probing/deployment diagnostic traces in `PS5DebugToast.Core`.

### Fixed
- **Fixed WinUI 3 stuck `"Deploying..."` / `"Offline"` status bug (`RPC_E_WRONG_THREAD`):** marshaled background probe and deploy callbacks back to the UI thread so status updates never silently drop.
- **Clearer Connection & Active `.elf` Status UI:** distinguishes `PS5 Online · ELF Inactive`, `Connected · ELF v1.0.1`, `Deploying...`, and `Offline` across the top header badge, Console & Daemon headline, and action cards on both Windows and Linux.
- **Navigation Pane Clipping:** widened the sidebar pane to `256 px` on WinUI 3 and Avalonia so `"Settings & Accessibility"` and localized labels fit cleanly without truncation.
- **Test & Hardware Verification:** expanded `PS5DebugToast.Tests` to **123/123 passing tests** (including 18 localization/settings tests and 8 mock daemon/router tests) and verified live end-to-end on PS5 FW `14.40`.

## [V1.0.1] - 2026-12-29

### Added
- **Native PS5 Trophy Popups (`InteractiveToastTrophy`)** with embedded `128×128` Bronze / Silver / Gold / Platinum PNG icons (`trophy_v2_<grade>.png`) and authentic PS5 trophy / platinum sound effects (`psfx_trophy_toast`, `psfx_platinum_trophy_toast`), accessible via Toast Studio, Preset Deck (**Native PS5 UI** toggle), and CLI (`--send-trophy`).
- **10 Overlay-Safe Native PS5 UI Scenarios** (`message`, `friend_request`, `friend_online`, `party`, `volume`, `mix`, `device`, `icon_only`, `custom_a`, `custom_b`) routed through crash-free `ToastTemplateA/B` with confirmed `Predefined` icons and native channels (`--send-native`).
- **Payload Manager v0.6.6 (`:8084`) Integration:**
  - New `InstallToPayloadManagerAsync()` client (`GET /manage:check` → `POST /manage:upload?mode=new|replace` → `GET /list_payloads`) and CLI command `--install-pldmgr [--pldmgr-port 8084]`.
  - New **Save to Payload Mgr** button in both WinUI 3 and Linux Avalonia **Console & Daemon** views.
  - **Deploy to PS5** now automatically stores `ps5_toastd.elf` in Payload Manager when `:8084` is reachable.
- **Linux Avalonia Desktop `--dump-ui <dir>`** offline screenshot mode for visual verification without contacting a console.

### Fixed
- **Fixed `SceShellUI` `NPXS40011` (`rnps-notification-overlay`) wedge:** removed non-DB indicator templates (`DeviceConnectionIndicator`, `VolumeIndicator`, `MixSliderIndicator`, `IconOnlyToast`) and PSN-hydration social templates from `sceNotificationSend(isLogged=true)`.
- **Matched upstream `RecompTrophy` / `ShadowMountPlus` notification metadata:** removed non-standard `updatedDateTime`, 30-second `expirationDateTime`, `iconSize`, and `pstc:browse` action fields; hardened `/user/data/ps5toast` icon staging (`0777` dir / `0666` PNG).
- **Linux Avalonia layout polish:** widened `NumericUpDown` spinners (`100%` in Toast Studio, `2.5s` in Sequence Director) and sequence preset selector to eliminate text clipping.
- Expanded `HOST_JSON_TEST` and xUnit suite (`61/61` passing) with overlay-safety regression guards and mock Payload Manager v0.6.6 `new`/`replace` byte-for-byte upload verification.

## [V1.0] - 2026-12-29

### Added
- **Custom PS5 persistent daemon (`elf/ps5_toastd.elf` v1.0.0, GPL-3.0-or-later)** compiled natively with LLVM 18.1.8 and `ps5-payload-dev/sdk` v0.50 + `crt1.o` (commit `ca939c8d`, PS5 FW 1.00–14.42):
  - Full `0xC30`-byte `OrbisNotificationRequest` with native `cxml://` and `file:///data/` icons.
  - Dynamic `dlopen("libSceNotification.sprx")` support for `InteractiveToastTemplateB` and `ToastTemplateB` notifications with real UTC ISO-8601 timestamps, `expirationDateTime` (+30s TTL), and unique 9-digit numeric `localNotificationId`.
  - `ping` capabilities endpoint, graceful `shutdown`, `isLogged` option, 200 ms post-Sony-call pacing, `klog_printf` diagnostics, prior-instance termination, stdio detachment for instant EOF, and Rest-Mode accept rebind recovery.
- **SDK-compiled dual-ABI one-shot ELF template (`elf/ps5_toast_oneshot.elf` v1.0.0)** fixing modern `getpid`-passing loaders (`elfldr :9021`, `etaHEN :9021`, `websrv`) where hand-assembled shellcode failed.
- **Shared cross-platform `PS5DebugToast.Core` (.NET 10)** with trim-safe source-generated JSON (`CoreJsonContext`), sidecar `PayloadLocator`, and hardened security/protocol handling.
- **Branded WinUI 3 Desktop App (`PS5DebugToast.WinUI`)** using `MicaBackdrop` BaseAlt, `Segoe UI Variable`, `Segoe Fluent Icons`, `SettingsCard`, and live 16:9 PS5 TV Notification Stage.
- **First-class Linux Desktop App (`PS5DebugToast.Desktop`, Avalonia 11.3.24)** for `linux-x64` and `linux-arm64` with ISC Lucide vector icons, Inter font, X11/XWayland + Software fallback, rootless SteamOS-friendly installer, and `.desktop` entry.
- **Cross-platform single-file CLI (`ps5debugtoast`)** with `--json` output, `--deploy-daemon`, `--ping-daemon`, `--stop-daemon`, `--send`, `--send-interactive`, `--sequence`, `--export-elf`, `--discover`, `--probe`, and `--presets`.
- **Automated xUnit test suite (`PS5DebugToast.Tests`)** including mock loopback TCP daemon & `elfldr` round-trip tests.
- Portable `elf/build_elf.sh`, `elf/Makefile`, `build_release.ps1`, `tools/LinuxPacker` (`System.Formats.Tar` POSIX-mode packer), `docs/PROTOCOL.md`, `docs/FIRMWARE_COMPATIBILITY.md`, `SECURITY.md`, dual licensing (`LICENSE` + `elf/LICENSE`), and GitHub Actions CI/Release workflow.

### Fixed (Audit & Subagent Overseer Passes)
- Fixed P0 `args->sys_dynlib_dlsym` mismatch (`getpid` vs `sceKernelDlsym`) in both `ps5_toastd.c` and one-shot ELF transport.
- Fixed P0 `PingAsync` throwing on closed `:6969`, which aborted `DeployDaemonElfAsync` before pushing the ELF.
- Fixed P0 `SIGPIPE` crash and missing `SO_SNDTIMEO` / `EINTR` handling in `ps5_toastd.c`.
- Fixed P0 Slowloris timeout reset, pipelined `\n` bleed, NUL-byte injection, nested-object JSON key hijack, and UTF-16 surrogate pair corruption in `ps5_toastd.c`.
- Fixed P0 `iconType: "Url"` and path-traversal bypasses (`../`, `%2e%2e`) across C daemon and C# `SecurityGuard`.
- Fixed P1 `HttpClient` 2 GB default buffering bypass, indefinite async `WriteAsync` hangs, fragmented TCP reply parsing, ELF `p_offset` overflow, fake `loopback` SSRF, and `[null]` JSON array wipeouts.
- Resolved GPL-3.0-or-later / WindowsAppSDK conflict by shipping PS5 ELF payloads as sidecar files instead of embedding inside `PS5DebugToast.WinUI.dll`.
- Scrubbed all hardcoded local paths, PDB debug paths, and personal LAN IPs/names.

## [3.0.0] - Legacy Standalone WinForms
- Removed hard `PS5Upload` dependency; added direct ELF, TCP `:6969`, DDP LAN discovery, and custom dark WinForms controls.
