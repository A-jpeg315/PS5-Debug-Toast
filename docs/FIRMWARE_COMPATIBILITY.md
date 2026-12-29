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
| **7.00 – 7.61** | Supported | Supported | Supported | `dlopen` + fallback | BD-J (max 7.61) / Lua → `elfldr :9021`, `etaHEN` |
| **8.00 – 9.60** | Supported | Supported | Supported (200 ms pacing on 9.60+) | `dlopen` + fallback | `remote_lua_loader` → `elfldr :9021`, `etaHEN` |
| **10.00 – 13.60** | Supported | Supported | Verified (13.60 Pro) | `dlopen` + fallback | `remote_lua_loader` / Lapse → `elfldr :9021` |
| **14.00 – 14.22** | Supported | Supported | Supported | `dlopen` + fallback | [ElNino](https://github.com/BreadJS/elnino) WebKit → `elfldr :9021` (**no HEN**) |
| **14.23, 14.40, 14.42** | Supported (built-in `crt1.o` `ca939c8d`) | Supported | Supported (**14.40 tested**) | `dlopen` + fallback | [ElNino](https://github.com/BreadJS/elnino) WebKit → `elfldr :9021` (**no HEN**) |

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
