# PS5 Debug Toast V1.0 — Product Brief

## Purpose
Standalone Windows desktop command desk for PlayStation 5 homebrew developers, streamers, and testers to send native PS5 system notifications (`cxml://` artwork), interactive deep-link button toasts (`InteractiveToastTemplateB`), and timed multi-step notification sequences — with zero external `PS5Upload` dependency.

## Primary Users & Use Scene
- PS5 developers running `elfldr` (`:9021` / `:9020`) or the bundled persistent `ps5_toastd.elf` daemon (`:6969`) on a local LAN.
- Often used beside a game monitor, OBS Studio, or a dimly lit living-room TV setup — dark-first tonal slate with high legibility and low visual glare.
- Users care about low RAM usage, instant dispatch latency, honest transport feedback (never faking an icon when a transport only sends text), and clean keyboard control.

## Core Capabilities
1. **Preset Deck** — 56 curated presets across 7 categories + Favorites + Custom presets, live category counts, instant search, click-to-send toggle, `F1`–`F8` quick-fire shortcuts, randomizer, and JSON import/export.
2. **Toast Studio** — Live **PS5 TV Notification Stage** preview showing exact transport fidelity (`Daemon :6969 · Native + Interactive` / `ELF :9021 · Native Icons` / `PS5Upload · Text-Only`), Trophy Tier quick-fill, dynamic token chips (`{time}`, `{date}`, `{console}`, `{ip}`, `{rand100}`, `{fps}`), Interactive Action-Button mode (`InteractiveToastTemplateB`), 16-tile native `cxml://` icon picker, and send history re-fire list.
3. **Sequence Director** — 10 built-in timed scripts + custom sequences with live two-way sync between a visual step timeline and a monospace script editor, per-step delay overrides, active-step playback highlight, Test Step, and cancellation via `Esc` or Stop.
4. **Console & Daemon Hub** — Embedded custom **`ps5_toastd.elf`** (compiled natively with LLVM 18 + `ps5-payload-dev/sdk` v0.50 + `crt1.o` commit `ca939c8d`, PS5 FW 1.00–14.42) with SHA-256 fingerprint, 1-click deploy to `:9021`/`:9020`, live ping/capabilities check, graceful shutdown, export of `.elf`/`.c`/`.js`, transport routing, LAN discovery (DDP UDP `:9302` + `/24` TCP sweep), and 7-service health diagnostics.

## Non-Functional Constraints
- **Stack:** Track 2 Branded Native **WinUI 3** (`.NET 10`, Unpackaged, `x64`, `MicaBackdrop` BaseAlt).
- **Memory:** Workstation GC, `RetainVMGarbageCollection=false`, zero WebView2/Chromium, zero background polling daemons.
- **Safety:** Input sanitization, UTF-8 byte-boundary truncation, strict URI validation (`cxml://psnotification/`, `http://`, `https://`, `file:///data/`), loopback-only bridge by default with explicit LAN opt-in.
- **Accessibility:** Full `AutomationProperties.Name` + `AutomationId`, keyboard navigation, `ThemeResource` colors compatible with Light, Dark, and High Contrast modes.
