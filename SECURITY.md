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
  - `IsHomeNetworkAddress()` unmaps IPv4-mapped IPv6 (`::ffff:x.x.x.x`) and allows only loopback, RFC 1918 (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`), direct-cable IPv4 link-local (`169.254.0.0/16` excluding metadata/reserved endpoints `169.254.169.254`, `169.254.169.253`, `169.254.169.123`, `169.254.170.2`, `169.254.0.0`, `169.254.255.255`), IPv6 ULA (`fc00::/7`), and IPv6 link-local (`fe80::/10`). `ValidateEngineUrl()` continues blocking all `169.254.0.0/16` addresses. `0.0.0.0/8`, multicast, broadcast, and all public IPv4/IPv6 ranges are always blocked.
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
  - `PS5DebugToast.exe` (`30,720 B`, native launcher) — SHA-256 `3182e19ae8268892c0ac828ffcbc7d13835ad4775573eacc00d18b049ed3f60d` — [VirusTotal lookup](https://www.virustotal.com/gui/file/3182e19ae8268892c0ac828ffcbc7d13835ad4775573eacc00d18b049ed3f60d)
  - `ps5_toastd-v1.0.1-ps5.elf` (`197,904 B`, PS5 daemon ELF) — SHA-256 `ab64c69c796de91ee856677b683e0f1d99120429776b31a1e09cbd22561e2b24` — [VirusTotal lookup](https://www.virustotal.com/gui/file/ab64c69c796de91ee856677b683e0f1d99120429776b31a1e09cbd22561e2b24)
  - `ps5_toast_oneshot-v1.0.1-ps5.elf` (`86,336 B`, PS5 one-shot ELF) — SHA-256 `234ea224d6363bcd5dfef4827f9e9f167f7c6a9ad0a3a4195f8030f0ee39f6c6` — [VirusTotal lookup](https://www.virustotal.com/gui/file/234ea224d6363bcd5dfef4827f9e9f167f7c6a9ad0a3a4195f8030f0ee39f6c6)
  - `PS5DebugToast-V1.0.1-win-x64.zip` (`18,111,065 B`) — SHA-256 `4a0318cddf2abf3242916073e7b1f1575c03c23b99ee3f0250f4702428a93d91` — [VirusTotal lookup](https://www.virustotal.com/gui/file/4a0318cddf2abf3242916073e7b1f1575c03c23b99ee3f0250f4702428a93d91)
  - `ps5debugtoast-V1.0.1-linux-x64.tar.gz` (`48,139,317 B`) — SHA-256 `48b3738cac089c70b9d6e80f1a24c025b79d2bffe8f529d2a6f31fd36b55594b` — [VirusTotal lookup](https://www.virustotal.com/gui/file/48b3738cac089c70b9d6e80f1a24c025b79d2bffe8f529d2a6f31fd36b55594b)
  - `ps5debugtoast-V1.0.1-linux-arm64.tar.gz` (`45,539,794 B`) — SHA-256 `82824aa9d0ca71fbbda8af653326c852a02ff3099fd4a518d5b6c5e960c96eca` — [VirusTotal lookup](https://www.virustotal.com/gui/file/82824aa9d0ca71fbbda8af653326c852a02ff3099fd4a518d5b6c5e960c96eca)
- **Why heuristic false positives can occur on unsigned builds:**
  - `PS5DebugToast.exe` is an unsigned `30 KB` native Win32 launcher built with `llvm-mingw` that launches `app\PS5DebugToast.WinUI.exe` — some AV heuristics flag small unsigned `mingw` launchers.
  - `ps5_toastd.elf` / `ps5_toast_oneshot.elf` are unsigned PS5 FreeBSD/Orbis `ET_DYN` ELF64 binaries that open a local TCP socket (`:6969`), use `dlopen`/`dlsym`, and call `sceKernelSendNotificationRequest` / `sceNotificationSend`.
  - All source code is publicly auditable in this repository and builds reproducibly with `build_release.ps1` and `elf/build_elf.ps1`. If you upload any artifact to VirusTotal and see a heuristic detection, please open an issue with the VT report link and exact vendor label so it can be declared transparently here and submitted as a false positive.

## Reporting a Vulnerability

Please report security issues privately through GitHub Security Advisories on the repository rather than opening a public issue containing exploit details. Include reproduction steps, affected component (`ps5_toastd.c`, `Core`, `WinUI`, `Desktop`, or `Cli`), and suggested fix if available.
