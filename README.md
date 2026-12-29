<p align="center">
  <img src="docs/artwork/hero-stage.svg" width="100%" alt="PS5 Debug Toast V1.0 — Standalone Notification Command Desk &amp; Custom PS5 Daemon">
</p>

<p align="center">
  <a href="#elnino-notice"><img alt="ElNino 14.00–14.42 · No HEN" src="https://img.shields.io/badge/ElNino-14.00--14.42%20(No%20HEN)-F59E0B?style=flat-square&amp;labelColor=0B1220"></a>
  <a href="#firmware-spectrum--coexistence"><img alt="Tested FW 14.40" src="https://img.shields.io/badge/Tested-FW%2014.40-22C55E?style=flat-square&amp;labelColor=0B1220"></a>
  <a href="https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0.2-pre.1"><img alt="Pre-Release V1.0.2-pre.1" src="https://img.shields.io/badge/Pre--Release-V1.0.2--pre.1-F59E0B?style=flat-square&amp;labelColor=0B1220"></a>
  <a href="#verified-linux-matrix"><img alt="Linux Verified" src="https://img.shields.io/badge/Linux-5%2F5%20Verified-6366F1?style=flat-square&amp;labelColor=0B1220"></a>
  <a href="#license--credits"><img alt="License MIT / GPLv3" src="https://img.shields.io/badge/License-MIT%20%2F%20GPLv3-38BDF8?style=flat-square&amp;labelColor=0B1220"></a>
</p>

<p align="center">
  <a href="#quick-start">Quick Start</a> &nbsp;&#x2022;&nbsp;
  <a href="#shortcuts--dynamic-tokens">Shortcuts</a> &nbsp;&#x2022;&nbsp;
  <a href="#transport-map">Transports</a> &nbsp;&#x2022;&nbsp;
  <a href="#firmware-spectrum--coexistence">Compatibility</a> &nbsp;&#x2022;&nbsp;
  <a href="#deep-dives">CLI &amp; Build</a> &nbsp;&#x2022;&nbsp;
  <a href="#downloads">Downloads</a>
</p>

<a id="elnino-notice"></a>

> [!IMPORTANT]
> **Download the [V1.0.2-pre.1 Pre-Release](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0.2-pre.1).**
> Earlier public releases (`V1.0` and `V1.0.1`) have been removed because they were non-functioning. Use **[V1.0.2-pre.1](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0.2-pre.1)** for the latest fixes, UI redesign, and updated PS5 ELFs.

> [!WARNING]
> **Using [ElNino (`BreadJS/elnino`)](https://github.com/BreadJS/elnino) (FW 14.00–14.42)? Do NOT load a HEN.**
> At this stage, HEN payloads (e.g., `etaHEN`) are **not necessary** on ElNino jailbreak versions (`14.00`, `14.10`, `14.20`, `14.22`, `14.23`, `14.40`, `14.42`) and **can actually break payloads**. ElNino starts `elfldr.elf` (`:9021`) directly from WebKit — just push `ps5_toastd.elf` straight to `:9021`.

> [!NOTE]
> **Firmware testing status:** All PS5 firmwares **1.00–14.42** are supported by the SDK build (`ps5-payload-dev/sdk` v0.50 + `crt1.o` `ca939c8d`), but **V1.0 has only been hardware-tested on firmware 14.40**. Users on other firmwares are strongly encouraged to test and report how native icons and interactive buttons behave.

<img src="docs/artwork/feature-bento.svg" width="100%" alt="PS5 Debug Toast feature overview: 4-tab Command Desk, 132 KB ps5_toastd.elf daemon, ElNino native support without HEN, and 5/5 verified Linux sandboxes">

<p align="center"><img src="docs/artwork/section-wave.svg" width="100%" alt=""></p>

## Quick Start

<table>
  <tr>
    <th width="50%" align="left">&#x1F5A5;&#xFE0F; Windows 11 &nbsp;·&nbsp; WinUI 3 + CLI</th>
    <th width="50%" align="left">&#x1F427; Linux x64 / ARM64 &amp; SteamOS</th>
  </tr>
  <tr>
    <td valign="top">
      <ol>
        <li>Download &amp; extract <strong><code>PS5DebugToast-V1.0.1-win-x64.zip</code></strong> from the <a href="https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0.2-pre.1"><strong>V1.0.2-pre.1 pre-release</strong></a>.</li>
        <li>Double-click <strong><code>PS5DebugToast.exe</code></strong> in the root folder <em>(keep <code>app\</code> &amp; <code>payloads\</code> beside it)</em>.</li>
        <li>Requires <strong>.NET 10 Desktop Runtime</strong> &amp; <strong>Windows App Runtime 1.8</strong>.</li>
      </ol>
      <sub>Headless CLI lives cleanly at <code>cli\ps5debugtoast.exe</code>.</sub>
    </td>
    <td valign="top">
      <pre><code>tar -xzf ps5debugtoast-V1.0.1-linux-x64.tar.gz
cd ps5debugtoast-V1.0.1-linux-x64
./install-linux.sh          # rootless ~/.local
# or: sudo ./install-linux.sh --system</code></pre>
      <sub>Zero <code>.NET SDK</code> or <code>libicu</code> required. SteamOS read-only rootfs friendly.</sub>
    </td>
  </tr>
</table>

### PS5 Setup on ElNino (3 Steps)

1. Run **[ElNino](https://github.com/BreadJS/elnino)** in the PS5 browser so **`elfldr` (TCP `:9021`)** is listening — **skip HENs** (`etaHEN` is unnecessary on ElNino and can break payloads).
2. In **PS5 Debug Toast**, enter your PS5 IP (or click **Scan LAN** in **Console &amp; Daemon**).
3. Click **Deploy to PS5** (pushes `payloads/ps5_toastd.elf` to `:9021`) — or inject `ps5_toastd-v1.0.1-ps5.elf` manually with any sender — then click **Test Orbis** or **Test Interactive**.

<p align="center"><img src="docs/artwork/section-wave.svg" width="100%" alt=""></p>

## Shortcuts &amp; Dynamic Tokens

<img src="docs/artwork/shortcut-deck.svg" width="100%" alt="Keyboard shortcuts F1-F8, Esc, Enter and dynamic tokens {time}, {date}, {console}, {ip}, {rand100}, {fps}">

| Control / Key | Scope | Action |
| :--- | :--- | :--- |
| <kbd>F1</kbd> – <kbd>F8</kbd> | Preset Deck | Fire the first 8 visible presets in the active category or search filter. |
| <kbd>Enter</kbd> | Header IP Bar | Trigger immediate console re-probe (UDP `:9302` DDP + 7-service matrix). |
| <kbd>Esc</kbd> | Sequence Director | Abort a running or looped notification sequence immediately. |
| <kbd>Click</kbd> (toggleable) | Preset Deck | Single-click send mode (turn off to load presets into Toast Studio instead). |
| <kbd>Ctrl</kbd>+<kbd>C</kbd> | Headless CLI | Cleanly cancels active `--sequence --loop` runs (`exit 130`). |
| `{time}` `{date}` `{console}` `{ip}` `{rand100}` `{fps}` | Title &amp; Subtitle | Single-pass token expansion (never double-expands user text). |

> [!TIP]
> **Toast Studio** includes **Trophy Tier** quick-fill chips (`Bronze`, `Silver`, `Gold`, `Platinum`), a **16-tile native `cxml://` icon picker**, an **Interactive Action-Button** composer (`InteractiveToastTemplateB`), and an **honest 16:9 TV Preview** that clearly switches to `Text-Only (Bridge Fallback)` whenever a fallback strips icons.

<p align="center"><img src="docs/artwork/section-wave.svg" width="100%" alt=""></p>

## Transport Map

`ToastRouter` is **100% standalone** (zero `PS5Upload` dependency) and automatically routes through the fastest live line while keeping previews honest:

<a href="docs/artwork/transport-metro.svg">
  <img src="docs/artwork/transport-metro.svg" width="100%" alt="Transport metro map: Line 1 ps5_toastd.elf TCP :6969, Line 2 ps5_toast_oneshot.elf ELF :9021/:9020, Line 3 optional PS5Upload HTTP :19113 text-only fallback">
</a>

<p align="center">
  <a href="docs/artwork/transport-metro.svg">Full-size map</a> &nbsp;&#x2022;&nbsp;
  <a href="docs/PROTOCOL.md">Wire Protocol</a> &nbsp;&#x2022;&nbsp;
  <a href="docs/FIRMWARE_COMPATIBILITY.md">Firmware Compatibility</a> &nbsp;&#x2022;&nbsp;
  <a href="SECURITY.md">Security Policy</a>
</p>

## Firmware Spectrum &amp; Coexistence

<img src="docs/artwork/firmware-timeline.svg" width="100%" alt="PS5 firmware spectrum from 1.00 to 14.42 highlighting ElNino 14.00-14.42 with no HEN needed and 14.40 hardware-tested">

| Companion Payload | Conflict? | Notes |
| :--- | :---: | :--- |
| **[ElNino](https://github.com/BreadJS/elnino) (`14.00–14.42`)** | **None** | Starts `elfldr :9021` directly. **Do NOT load a HEN on ElNino** — it is not needed and can break payloads. |
| **`elfldr` (`:9021` / `:9020`)** | **None** | `ps5_toastd.elf` writes its ready JSON ACK then detaches stdio for instant EOF without stalling loaders. |
| **`kstuff` / `kstuff-NG`** | **None** | Zero global kernel hooks, zero syscall hooks, zero debug register (`DR0`–`DR3`) usage. |
| **`ShadowMount` / `ShadowMountPlus`** | **None** | Zero mounts, zero storage writes, no `:7777` usage. Calls `chdir("/")` to stay clean. |
| **`ps5debug` / `ps5debug-NG`** | **None** | No `SceShellCore` injection, no `ptrace`, no `:744`/`:755`/`:3232` usage. |
| **`ftpsrv` / `klogsrv` / `websrv`** | **None** | Zero port overlap (default daemon port TCP `:6969`, overridable via `argv[1]`). |
| **`etaHEN` *(older FW only)*** | **Skip on ElNino** | Compatible on older firmwares where etaHEN is used; **avoid on ElNino `14.00–14.42`**. |
| **`CustomPSNotify` (JS)** | Same port | Drop-in replacement on `:6969`. Run only one per port or pass a custom port arg. |

> [!NOTE]
> **Home-network-only security:** Both the Windows/Linux apps and `ps5_toastd.elf` strictly block public internet IPs/domains and DNS rebinding — see [SECURITY.md](SECURITY.md) for details, checksums, and VirusTotal status.

<p align="center"><img src="docs/artwork/section-wave.svg" width="100%" alt=""></p>

<a id="deep-dives"></a>

## Deep Dives

<details>
<summary><strong>&#x1F4C2; Clean Release Folder Layouts (Windows ZIP vs Linux Tarball)</strong></summary>

<br>

**Windows (`PS5DebugToast-V1.0.1-win-x64.zip`):**
```text
PS5DebugToast-V1.0.1-win-x64/
├── PS5DebugToast.exe          # 30 KB native Win32 launcher (only .exe in root)
├── payloads/                  # ps5_toastd.elf, ps5_toast_oneshot.elf, C sources & GPLv3
├── cli/
│   └── ps5debugtoast.exe      # Headless single-file CLI for OBS, Stream Deck & scripts
└── app/                       # WinUI 3 app & runtime DLLs (leave untouched)
```

**Linux (`ps5debugtoast-V1.0.1-linux-x64.tar.gz` / `linux-arm64.tar.gz`):**
```text
ps5debugtoast-V1.0.1-linux-x64/
├── bin/
│   ├── ps5debugtoast          # Single-file trimmed CLI
│   └── ps5debugtoast-desktop  # Single-file Avalonia Fluent Dark GUI
├── payloads/                  # ps5_toastd.elf, ps5_toast_oneshot.elf, C sources & GPLv3
├── share/                     # .desktop launcher & scalable SVG icon
├── install-linux.sh           # Rootless ~/.local (default) or --system (/usr/local)
└── uninstall-linux.sh         # Removes binaries/data, preserves ~/.config/ps5debugtoast
```

</details>

<details>
<summary><strong>&#x2328;&#xFE0F; Headless CLI &amp; Automation Recipes (<code>--json</code> supported)</strong></summary>

<br>

On Windows use `cli\ps5debugtoast.exe`; on Linux `install-linux.sh` installs `ps5debugtoast` into `~/.local/bin` (or `/usr/local/bin` with `--system`).

```bash
# Self-check, LAN discovery & 7-service probe
ps5debugtoast --check
ps5debugtoast --discover --json
ps5debugtoast --probe --ip 192.0.2.10 --json

# Deploy persistent daemon, ping, or stop cleanly
ps5debugtoast --deploy-daemon --ip 192.0.2.10
ps5debugtoast --ping-daemon --ip 192.0.2.10 --json
ps5debugtoast --stop-daemon --ip 192.0.2.10

# Native Orbis toast, Interactive button toast & sequences
ps5debugtoast --send --ip 192.0.2.10 --title "Trophy Unlocked!" --subtitle "Platinum" --icon trophy
ps5debugtoast --send-interactive --ip 192.0.2.10 --title "Debug Menu" --action-name "Open" --action-url "pssettings:play?function=debug_settings"
ps5debugtoast --sequence --ip 192.0.2.10 --preset "Trophy" --delay 2.0
```

</details>

<a id="verified-linux-matrix"></a>

<details>
<summary><strong>&#x1F9EA; Verified Linux Multi-Distro Sandbox Matrix (5/5 Green)</strong></summary>

<br>

Validated via [`packaging/linux/verify-linux-sandbox.sh`](packaging/linux/verify-linux-sandbox.sh) in GitHub Actions with **zero `.NET SDK` and zero `libicu`** installed (checks permissions, LF endings, XDG install, `ldd`, Python loopback mock PS5 E2E, `Xvfb` 4-tab Avalonia GUI launch, uninstall config preservation, and `--system` install/uninstall):

| Sandbox | Arch | `ldd` | Mock PS5 E2E | Avalonia `Xvfb` | Rootless + `--system` |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **`ubuntu:24.04`** (Docker) | `x86_64` | Pass | 6 cmds + `132,712 B` ELF | 4 tabs OK | Pass |
| **`debian:12-slim`** (Docker) | `x86_64` | Pass | 6 cmds + `132,712 B` ELF | 4 tabs OK | Pass |
| **`fedora:41`** (Docker) | `x86_64` | Pass | 6 cmds + `132,712 B` ELF | 4 tabs OK | Pass |
| **`archlinux:latest`** (Docker) | `x86_64` | Pass | 6 cmds + `132,712 B` ELF | 4 tabs OK | Pass |
| **`ubuntu-24.04-arm`** (native VM) | `aarch64` | Pass | 6 cmds + `132,712 B` ELF | 4 tabs OK | Pass |

</details>

<details>
<summary><strong>&#x1F6E0;&#xFE0F; Build from Source</strong></summary>

<br>

```bash
# 1. Build PS5 ELF payloads (ps5-payload-dev/sdk v0.50+ with crt1.o >= ca939c8d & LLVM 18+)
export PS5_PAYLOAD_SDK=/opt/ps5-payload-sdk
./elf/build_elf.sh        # Linux / macOS / Git Bash
# or: .\elf\build_elf.ps1 # Windows PowerShell

# 2. Build & run all 58 tests
dotnet build PS5DebugToast.sln -c Release
dotnet test PS5DebugToast.Tests -c Release

# 3. Full cross-platform release bundle + leak scan + SHA256SUMS.txt (Windows host)
.\build_release.ps1
```

</details>

## Downloads (Pre-Release)

> Grab the latest builds from the **[V1.0.2-pre.1 Pre-Release](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0.2-pre.1)**. Earlier public releases have been removed.

| Asset | Platform / Purpose | Size |
| :--- | :--- | :---: |
| [PS5DebugToast-V1.0.1-win-x64.zip](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0.2-pre.1/PS5DebugToast-V1.0.1-win-x64.zip) | Windows 11 root launcher (`PS5DebugToast.exe`) + WinUI 3 + CLI | `18.1 MB` |
| [ps5debugtoast-V1.0.1-linux-x64.tar.gz](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0.2-pre.1/ps5debugtoast-V1.0.1-linux-x64.tar.gz) | Linux x64 Avalonia Desktop + single-file CLI | `48.1 MB` |
| [ps5debugtoast-V1.0.1-linux-arm64.tar.gz](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0.2-pre.1/ps5debugtoast-V1.0.1-linux-arm64.tar.gz) | Linux ARM64 (`aarch64`) Avalonia Desktop + CLI | `45.5 MB` |
| [ps5_toastd-v1.0.1-ps5.elf](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0.2-pre.1/ps5_toastd-v1.0.1-ps5.elf) | Persistent TCP `:6969` PS5 daemon (GPLv3) | `198 KB` |
| [ps5_toast_oneshot-v1.0.1-ps5.elf](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0.2-pre.1/ps5_toast_oneshot-v1.0.1-ps5.elf) | Dual-ABI `:9020`/`:9021` one-shot template (GPLv3) | `86 KB` |
| [SHA256SUMS.txt](https://github.com/A-jpeg315/PS5-Debug-Toast/releases/download/V1.0.2-pre.1/SHA256SUMS.txt) | LF-normalized SHA-256 verification sums | `500 B` |

<p align="center"><img src="docs/artwork/section-wave.svg" width="100%" alt=""></p>

<a id="license--credits"></a>

## License &amp; Credits

Clean **dual-license aggregate boundary** (see [LICENSE](LICENSE) and [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt)):
- **MIT License** — `PS5DebugToast.Core`, `PS5DebugToast.WinUI`, `PS5DebugToast.Desktop`, `PS5DebugToast.Cli`, `PS5DebugToast.Tests`, `packaging/`, and `tools/`.
- **GNU GPL-3.0-or-later** — `elf/` and sidecar `payloads/` (`ps5_toastd.elf`, `ps5_toast_oneshot.elf`, and matching C sources), statically linked against `ps5-payload-dev/sdk` ([elf/LICENSE](elf/LICENSE)).

Built with [ps5-payload-dev/sdk](https://github.com/ps5-payload-dev/sdk), [ElNino](https://github.com/BreadJS/elnino), [Windows App SDK](https://github.com/microsoft/WindowsAppSDK), [Avalonia](https://github.com/AvaloniaUI/Avalonia), [CommunityToolkit](https://github.com/CommunityToolkit/dotnet), [Lucide Icons](https://github.com/lucide-icons/lucide), and [Inter](https://github.com/rsms/inter).

<p align="center">
  <strong>&#x2014; <a href="https://github.com/A-jpeg315">A-jpeg315</a></strong> &nbsp;&#x2022;&nbsp;
  <a href="https://github.com/A-jpeg315/PS5-Debug-Toast/releases/tag/V1.0.2-pre.1">Pre-Release V1.0.2-pre.1</a> &nbsp;&#x2022;&nbsp;
  <a href="CHANGELOG.md">Changelog</a> &nbsp;&#x2022;&nbsp;
  <a href="SECURITY.md">Security</a> &nbsp;&#x2022;&nbsp;
  <a href="LICENSE">MIT</a> / <a href="elf/LICENSE">GPLv3</a>
  <br>
  <sub>Independent open-source project. Not affiliated with or endorsed by Sony Interactive Entertainment.</sub>
</p>
