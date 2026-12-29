# PS5 Firmware & Loader Compatibility Matrix

Grounded in upstream `ps5-payload-dev/sdk` (`v0.50` + `crt1.o` from commit `ca939c8d`), `ps5-payload-dev/elfldr`, `ps5-payload-dev/ftpsrv`, `ps5-payload-dev/klogsrv`, `etaHEN`, `remote_lua_loader`, and `phantomptr/ps5upload`.

## Firmware Compatibility (1.00 – 14.42)

| PS5 Firmware Range | Bundled ELFs (`v0.50` + `crt1.o` `ca939c8d`) | Upstream `master` SDK | `OrbisNotificationRequest` (`0xC30`, icons) | `sceNotificationSend` (`InteractiveToastTemplateB`) | Primary Entrypoints / Loaders |
| :--- | :---: | :---: | :---: | :---: | :--- |
| **1.00 – 1.14** | Supported | Supported | Supported | Graceful fallback via `dlopen` | WebKit / UMTX → `elfldr :9021` |
| **2.00 – 2.70** | Supported | Supported | Supported | Graceful fallback via `dlopen` | WebKit / UMTX / BD-J → `elfldr :9021`, `etaHEN` |
| **3.00 – 3.21** | Supported | Supported | Supported | Graceful fallback via `dlopen` | WebKit IPv6 (`:9020`) / UMTX / BD-J → `elfldr :9021` |
| **4.00 – 4.51** | Supported | Supported | Verified (4.03 hardware) | `dlopen` + fallback | WebKit IPv6 / UMTX / BD-J (`ps5-jar-loader`) → `elfldr :9021` |
| **5.00 – 6.50** | Supported | Supported | Supported | `dlopen` + fallback | UMTX / BD-J / Lua → `elfldr :9021`, `etaHEN` |
| **7.00 – 7.61** | Supported (Relapse-ready) | Supported | Supported | `dlopen` + fallback | Relapse (WebKit / Y2JB) / BD-J / Lua → `elfldr :9021`, `etaHEN` |
| **8.00 – 9.60** | Supported (Relapse-ready) | Supported | Supported (200 ms pacing on 9.60+) | `dlopen` + fallback | Relapse (WebKit / Y2JB) / `remote_lua_loader` → `elfldr :9021`, `etaHEN` |
| **10.00 – 13.60** | Supported (Relapse-ready) | Supported | Verified (13.60 Pro) | `dlopen` + fallback | Relapse (WebKit / Y2JB) / `remote_lua_loader` → `elfldr :9021`, `etaHEN` |
| **14.00 – 14.22** | Supported | Supported | Supported | `dlopen` + fallback | [ElNino](https://github.com/BreadJS/elnino) WebKit → `elfldr :9021` (**no HEN**) |
| **14.23, 14.40, 14.42** | Supported (built-in `crt1.o` `ca939c8d`) | Supported | Supported (**14.40 tested**) | `dlopen` + fallback | [ElNino](https://github.com/BreadJS/elnino) WebKit → `elfldr :9021` (**no HEN**) |

## Relapse (FW 7.00–13.60) Testing & Coexistence

Both `ps5_toastd.elf` and `ps5_toast_oneshot.elf` are compiled with `-Os -ffunction-sections -fdata-sections -e _start --gc-sections` and stripped (`--strip-unneeded --remove-section=.comment`), keeping non-overlapping `0x4000`-aligned `PT_LOAD` segments and verifying Relapse (`7.00`–`13.60`) and ElNino (`14.00`–`14.42`) firmware checks in `crt1.o`.

- **Loader coexistence (`elfldr :9021`, `etaHEN`, `Y2JB`, `kstuff`, Payload Manager):**
  - Startup writes the ready JSON ACK (`{"ok":true,"daemon":"ps5_toastd",...,"fw":"<x.xx>"}\n`) with POSIX `write()` rather than `send()`, so pipe/file-backed loaders do not hit `ENOTSOCK`.
  - Trophy grade PNGs (`trophy_v2_*.png`) are staged lazily on the first `trophy` command (with size-match skip and atomic `.tmp` rename), so startup performs zero flash I/O before binding and detaching stdio for instant loader EOF.
  - Re-deploy cleanly replaces prior instances via a non-blocking loopback `{"cmd":"shutdown"}\n` probe followed by `sysctl` matching both `ki_tdname` and `ki_comm` (using `offsetof(struct kinfo_proc, ...)`) and `EADDRINUSE` bind retry (~1.5 s).
- **Diagnostics for multi-firmware testing:**
  - `ping` returns detected `"fw"` and `"pid"` alongside live `"capabilities"`; startup Orbis toast displays `TCP :<port> - FW <x.xx>`.
  - `ps5_toast_oneshot.elf` includes `"fw":"<x.xx>"` in its JSON ACK.
  - `resolve_sce_notification_send()` checks `RTLD_DEFAULT` and falls back across `libSceNotification.sprx` paths with `RTLD_LAZY`/`RTLD_NOW` (rate-limited 10 s retry, never calling `dlclose()`), logging firmware and hex return codes to `klog`.
  - Optional `"userId"` integer override is accepted in `native`, `trophy`, and `interactive` JSON requests (defaults to `0xFE`).
  - Client sockets are closed before the 200 ms post-Sony-API pacing sleep so RPC latency stays snappy.

## `Kstuff-ng-p2k v1.06.3` + `ShadowMount+` + Rest Mode

Verified against upstream [`Pharaoh2k/kstuff-ng-p2k`](https://github.com/Pharaoh2k/kstuff-ng-p2k) (`v1.06-p2k.3`, FW `1.00–14.42`), [`drakmor/shadowMountPlus`](https://github.com/drakmor/shadowMountPlus), and [`itsPLK/ps5-payload-manager`](https://github.com/itsPLK/ps5-payload-manager) contracts:

- **Recommended autoload order:** `elfldr` (`:9021`) → `kstuff-ng-p2k v1.06.3` → `ShadowMount+` → `ps5_toastd.elf` (with optional `ps5upload` / `ftpsrv` / `klogsrv` / `pldmgr`).
- **Zero-interference coexistence:**
  - `ps5_toastd.elf` registers both `sceKernelSetProcessName("ps5_toastd.elf")` and `SYS_thr_set_name("ps5_toastd.elf")`, ignores `SIGPIPE`/`SIGCHLD`/`SIGHUP`, never touches `kstuff`'s `KEKCALL` (`0xffffffff00000027`) directly, never writes or clears `SceSystemStateMgrInfo` or `KstuffFpkgResume`, and avoids `klog_printf` on the per-toast happy path (since `klog_printf` can block while a foreground game is running under `kstuff-ng-p2k v1.06.3`).
- **Rest Mode suspend / resume lifecycle:**
  - Uses a `poll()` loop with read-only `SceSystemStateMgrInfo` polling (`SYSTEM_STATE_WORKING = 1000`, `SYSTEM_STATE_MAIN_ON_STANDBY = 500`, `SUSPEND_ON_GOING = 300`), `SIGCONT` handling, and monotonic clock-jump detection (`>= 10 s`).
  - Releases the listening socket immediately when leaving awake states so zero open sockets are held across S3 suspend.
  - On wake, waits `1.5 s` for network stack settle plus a read-only poll on `KstuffFpkgResume` (up to `5 s` while `FPKG_RESUME_REQUEST` / `FPKG_SUSPEND_PREPARE` bits are active), re-scans companions, and cleanly rebinds `:6969` with **no noisy wake toast**.
- **Non-blocking companion & conflict detection (and clean exit):**
  - Startup runs a safe loopback `ping` probe before any shutdown (never killing or signaling a foreign listener on `:6969`). If a foreign payload already occupies `:6969`, `ps5_toastd.elf` logs the conflict, writes `{"ok":false,"err":"bind_failed_port_conflict",...}\n`, detaches stdio immediately, and exits `-2` so autoloaders move right along.
  - `ping` returns live `restMode` (`"event_flag+sigcont"` or `"sigcont"`), `resumes`, `kstuff`, `kstuffResumeGate`, `shadowmount`, `companions`, and `conflicts` (e.g., `port_conflict`, `custompsnotify`, `hen_on_elnino`, `multiple_hens`).

## ElNino (FW 14.00–14.42) — Do Not Load a HEN

> **Important:** On **[ElNino (`BreadJS/elnino`)](https://github.com/BreadJS/elnino)** (`14.00`, `14.10`, `14.20`, `14.22`, `14.23`, `14.40`, `14.42`), **HEN payloads (such as `etaHEN`) are not necessary at this stage and can actually break payloads.**

ElNino launches `elfldr.elf` (`:9021`) directly from its WebKit chain. Send `ps5_toastd.elf` straight to **`<PS5_IP>:9021`** with no HEN loaded. Other standalone payloads (`kstuff`, `ShadowMountPlus`, `ps5debug`) can be sent sequentially to `:9021` alongside it.

*Note on testing:* All firmwares `1.00–14.42` are supported by the SDK build, but **V1.0 has only been hardware-tested on firmware 14.40**. Users on other firmwares are encouraged to test and share results.

## Loader Compatibility

| Loader | Port / Channel | `args + 0x00` ABI | `ps5_toastd.elf` v1.0.0 | `ps5_toast_oneshot.elf` v1.0.0 |
| :--- | :--- | :--- | :---: | :---: |
| **`ps5-payload-dev/elfldr`** | TCP `:9021` | `getpid` (`HoLVWNanBBc`) | Full (Orbis + Interactive + instant EOF) | Full |
| **`etaHEN` (`libelfldr`)** *(older FW only)* | TCP `:9021` | `getpid` (`HoLVWNanBBc`) | Full *(skip HENs on ElNino 14.00–14.42)* | Full |
| **`ps5-payload-dev/websrv`** | HTTP `:8080` | `getpid` (`HoLVWNanBBc`) | Full | Full |
| **`remote_lua_loader`** | Lua → `elfldr :9021` | `syscall_wrapper` | Deploy via `elfldr :9021` | Full |
| **Legacy `:9020` WebKit/BD-J** | TCP `:9020` (hijacked thread) | `sceKernelDlsym` or `getpid` | Prefer `elfldr :9021` first | Full (dual-ABI `crt1.o`) |

## Why `ps5_toastd.elf` Does NOT Hard-Link `libSceNotification.sprx`

Linking `-lSceNotification` adds a hard `DT_NEEDED` entry that:
1. Prevents startup on firmwares where the SPRX path differs or is absent.
2. Triggers `crt.c` unload destructor crashes documented in `ps5-payload-dev/sdk#37`.

Instead, `ps5_toastd.elf` resolves `libSceNotification.sprx` lazily via POSIX `dlopen(..., RTLD_NOW)` + `dlsym(..., "sceNotificationSend")` through `libc.a` → `crt1.o`, and never calls `dlclose()`.
