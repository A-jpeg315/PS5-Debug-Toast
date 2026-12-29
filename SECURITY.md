# Security Policy

## Scope & Threat Model

PS5 Debug Toast is a **LAN-only developer utility** intended for homebrew-enabled PlayStation 5 consoles on trusted private home networks.

- **No telemetry, no analytics, no remote cloud endpoints.**
- **Do not expose TCP `:6969` or `:9021` to the public internet.** `ps5_toastd` binds `INADDR_ANY` without authentication because it runs on a local console behind a home router NAT.
- **Optional `PS5Upload` bridge defaults to loopback (`127.0.0.1` / `localhost` / `::1`) only.** Non-loopback URLs require explicit opt-in and are restricted to private RFC1918 / RFC4193 / TEST-NET addresses (cloud metadata `169.254.169.254` and fake `loopback` hostname are always blocked).

## Built-In Protections

- **Input & Framing Hardening (`ps5_toastd.c`):** Total 5s monotonic read deadline, `SO_RCVTIMEO` / `SO_SNDTIMEO`, `SIGPIPE` suppression, embedded NUL rejection, strict single-line `\n` framing, 8 KiB max frame size, depth-aware top-level JSON parsing, UTF-16 surrogate pair handling, and UTF-8 boundary-safe truncation.
- **URI Allowlists (C & C#):**
  - Icon URIs: strictly `cxml://psnotification/[A-Za-z0-9_.-]+`, `file:///data/...`, or credential-free `http(s)://` (rejects `..`, `%2e`, `%2f`, `%5c`, `\`, `"`, `<`, `>`, whitespace, and control chars).
  - Action deep links: strictly non-empty `pssettings:`, `psgamehub:`, `psgm:`, `psapp:`, or credential-free `http(s)://`.
- **ELF Header Integrity:** `PayloadLocator` validates ELF64 little-endian `ET_DYN` `EM_X86_64`, `0x4000` `PT_LOAD` alignment, bounds (`p_offset + p_filesz <= len`), and `p_offset % align == p_vaddr % align` before pushing any ELF payload.
- **Bounded HTTP Bridge Reads:** `MaxResponseContentBufferSize = 1 MiB` with `HttpCompletionOption.ResponseHeadersRead`.
- **Dual-License Isolation:** GPLv3+ PS5 ELFs live strictly as sidecar files in `payloads/`.

## Reporting a Vulnerability

Please report security issues privately through GitHub Security Advisories on the repository rather than opening a public issue containing exploit details. Include reproduction steps, affected component (`ps5_toastd.c`, `Core`, `WinUI`, `Desktop`, or `Cli`), and suggested fix if available.
