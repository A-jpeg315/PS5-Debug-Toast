# Security Policy

## Scope & Threat Model

PS5 Debug Toast is a **strictly home-network-only developer utility** intended for homebrew-enabled PlayStation 5 consoles on trusted private LANs.

- **No telemetry, no analytics, no remote cloud endpoints.**
- **Enforced Home-Network-Only Connections (App + PS5 Daemon):** Both the desktop/CLI apps and `ps5_toastd.elf` actively reject public internet addresses and non-local hostnames.
- **Do not expose TCP `:6969` or `:9021` to the public internet.** `ps5_toastd` binds `INADDR_ANY` on the PS5 for interface flexibility, but inspects every `accept()` peer IPv4 address and immediately drops non-home-LAN clients.
- **Optional `PS5Upload` bridge defaults to loopback (`127.0.0.1` / `localhost` / `::1`) only.** Non-loopback URLs require explicit opt-in (`Allow LAN engine`) and are restricted to private home-network IPs (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`, `fe80::/10`) or local hostnames (`localhost`, single-label names, `.local`, `.lan`, `.home`, `.home.arpa`).

## Built-In Protections

- **PS5 Daemon Peer Allowlist (`elf/ps5_toastd.c`):**
  - `is_home_network_ipv4()` inspects every accepted socket peer via `accept(srv, (struct sockaddr *)&peer, &peer_len)`.
  - Allows **only**: `127.0.0.0/8` (loopback), `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16` (RFC 1918), and `169.254.0.0/16` (direct Ethernet PC-to-PS5 link-local).
  - Non-`AF_INET` or public/reserved/multicast/TEST-NET peers are logged via `klog_printf` and immediately closed without reading a single byte.
- **Client Home-Network & DNS-Rebinding Guard (`PS5DebugToast.Core/SecurityGuard.cs`):**
  - `IsHomeNetworkAddress()` unmaps IPv4-mapped IPv6 (`::ffff:x.x.x.x`) and allows only loopback, RFC 1918 (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`), IPv6 ULA (`fc00::/7`), and IPv6 link-local (`fe80::/10`). Cloud metadata (`169.254.169.254`), `0.0.0.0/8`, multicast, broadcast, and all public IPv4/IPv6 ranges are always blocked.
  - `IsLocalHostname()` rejects public domains (e.g., `example.com`) and the fake `loopback` alias; only `localhost`, single-label hostnames, and `.local` / `.lan` / `.home` / `.home.arpa` are accepted.
  - `ResolveHomeNetworkAddressAsync()` runs before **every** outbound TCP/HTTP/UDP connect (`Ps5ToastDaemonClient`, `DirectElfTransport`, `Ps5UploadBridgeTransport` via `SocketsHttpHandler.ConnectCallback`, and `Ps5LanDiscovery`) and **fails closed** if *any* resolved DNS record is outside home-network ranges or is an RFC 5737 TEST-NET address — blocking DNS rebinding and split-horizon bypasses.
  - `Ps5LanDiscovery.GetLocalIpv4Slash24Prefixes()` skips any non-home-network adapter so `/24` discovery sweeps never scan public subnets.
- **Input & Framing Hardening (`ps5_toastd.c`):** Total 5s monotonic read deadline, `SO_RCVTIMEO` / `SO_SNDTIMEO`, `SIGPIPE` suppression, embedded NUL rejection, strict single-line `\n` framing, 8 KiB max frame size, depth-aware top-level JSON parsing, UTF-16 surrogate pair handling, and UTF-8 boundary-safe truncation.
- **URI Allowlists (C & C#):**
  - Icon URIs: strictly `cxml://psnotification/[A-Za-z0-9_.-]+`, `file:///data/...`, or credential-free `http(s)://` (rejects `..`, `%2e`, `%2f`, `%5c`, `\`, `"`, `<`, `>`, whitespace, and control chars).
  - Action deep links: strictly non-empty `pssettings:`, `psgamehub:`, `psgm:`, `psapp:`, or credential-free `http(s)://`.
- **Payload Manager CSRF/Origin Header Compatibility:** Sends `X-PLDMGR-Request: 1` and same-origin `Origin` only to the validated home-network IP.
- **ELF Header Integrity:** `PayloadLocator` validates ELF64 little-endian `ET_DYN` `EM_X86_64`, `0x4000` `PT_LOAD` alignment, bounds (`p_offset + p_filesz <= len`), and `p_offset % align == p_vaddr % align` before pushing any ELF payload.
- **Bounded HTTP Bridge Reads:** `MaxResponseContentBufferSize = 1 MiB` with `HttpCompletionOption.ResponseHeadersRead`.
- **Dual-License Isolation:** GPLv3+ PS5 ELFs live strictly as sidecar files in `payloads/`.

## VirusTotal & False-Positive Notice (`V1.0.1`)

- **Current automated scan status:** Upload via VirusTotal web UI was blocked by **VirusTotal's reCAPTCHA / HTTP 429 rate-limit gate** (`GET /ui/files/upload_url`), and no VirusTotal API key was configured. Automated scanning stopped without bypassing the challenge.
- **Hash check & direct VirusTotal links (rebuilt hardened `V1.0.1` artifacts):**
  - `PS5DebugToast.exe` (`29,696 B`, native launcher) — SHA-256 `f6d6f2f0b52acb2bf74882a8ad7e07d34756306ec177f04617758f90430a2c98` — [VirusTotal lookup](https://www.virustotal.com/gui/file/f6d6f2f0b52acb2bf74882a8ad7e07d34756306ec177f04617758f90430a2c98) *(not yet indexed on VT at check time)*
  - `ps5_toastd-v1.0.1-ps5.elf` (`214,520 B`, PS5 daemon ELF) — SHA-256 `809347988b2239d46407d7fcd031cc3b60044fc905f0c586cf2cbdbcbdf04216` — [VirusTotal lookup](https://www.virustotal.com/gui/file/809347988b2239d46407d7fcd031cc3b60044fc905f0c586cf2cbdbcbdf04216)
  - `ps5_toast_oneshot-v1.0.1-ps5.elf` (`102,920 B`, PS5 one-shot ELF) — SHA-256 `7a7e9177e388febc64a564b9e7c7e1713bb89ab92c50960bcd900d59adf4510d` — [VirusTotal lookup](https://www.virustotal.com/gui/file/7a7e9177e388febc64a564b9e7c7e1713bb89ab92c50960bcd900d59adf4510d)
  - `PS5DebugToast-V1.0.1-win-x64.zip` (`18,059,435 B`) — SHA-256 `a17627008342bcaa06ced0a9aa48fa0369adf0ed336c892c14486e25cff1384b` — [VirusTotal lookup](https://www.virustotal.com/gui/file/a17627008342bcaa06ced0a9aa48fa0369adf0ed336c892c14486e25cff1384b)
  - `ps5debugtoast-V1.0.1-linux-x64.tar.gz` (`48,114,161 B`) — SHA-256 `044f43c96e7908b332d1b14de0978e286ededb6323e1d584a439e4c8b3038fb8` — [VirusTotal lookup](https://www.virustotal.com/gui/file/044f43c96e7908b332d1b14de0978e286ededb6323e1d584a439e4c8b3038fb8)
  - `ps5debugtoast-V1.0.1-linux-arm64.tar.gz` (`45,524,581 B`) — SHA-256 `3abb7c8c948ae499bc31540eba58f583b0d7fa49b2fe669d6dd5a9f8dff59849` — [VirusTotal lookup](https://www.virustotal.com/gui/file/3abb7c8c948ae499bc31540eba58f583b0d7fa49b2fe669d6dd5a9f8dff59849)
- **Why heuristic false positives can occur on unsigned builds:**
  - `PS5DebugToast.exe` is an unsigned `29 KB` native Win32 launcher built with `llvm-mingw` that launches `app\PS5DebugToast.WinUI.exe` — some AV heuristics flag small unsigned `mingw` launchers.
  - `ps5_toastd.elf` / `ps5_toast_oneshot.elf` are unsigned PS5 FreeBSD/Orbis `ET_DYN` ELF64 binaries that open a local TCP socket (`:6969`), use `dlopen`/`dlsym`, and call `sceKernelSendNotificationRequest` / `sceNotificationSend`.
  - All source code is publicly auditable in this repository and builds reproducibly with `build_release.ps1` and `elf/build_elf.ps1`. If you upload any artifact to VirusTotal and see a heuristic detection, please open an issue with the VT report link and exact vendor label so it can be declared transparently here and submitted as a false positive.

## Reporting a Vulnerability

Please report security issues privately through GitHub Security Advisories on the repository rather than opening a public issue containing exploit details. Include reproduction steps, affected component (`ps5_toastd.c`, `Core`, `WinUI`, `Desktop`, or `Cli`), and suggested fix if available.
