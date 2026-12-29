# PS5 Debug Toast — Wire Protocol & Timing Specification

## 1. Persistent Daemon Protocol (`ps5_toastd.elf`, TCP `:6969`)

UTF-8 JSON lines terminated by `\n` (max frame size: `8,191` bytes; embedded `\0` rejected; pipelined trailing lines ignored).

### `ping` — Health & Capabilities
Request:
```json
{"cmd":"ping"}
```
Response:
```json
{
  "ok": true,
  "daemon": "ps5_toastd",
  "version": "1.0.1",
  "port": 6969,
  "fw": "13.60",
  "pid": 1842,
  "restMode": "event_flag+sigcont",
  "resumes": 0,
  "kstuff": true,
  "kstuffResumeGate": true,
  "shadowmount": false,
  "companions": ["kstuff"],
  "conflicts": [],
  "capabilities": ["orbis_icon", "interactive_toast", "native_trophy", "native_templates", "shutdown"]
}
```

### `toast` (default) — `OrbisNotificationRequest` (`0xC30` bytes)
Request:
```json
{"cmd":"toast","message":"You have earned a trophy!","subMessage":"Platinum","icon":"cxml://psnotification/tex_default_icon_trophy"}
```
Response:
```json
{"ok":true,"mode":"orbis","icon":true,"ret":0}
```

### `interactive` — `InteractiveToastTemplateB` / `ToastTemplateB`
When `actionUrl` is valid, emits `InteractiveToastTemplateB` with a deep-link action button. Without `actionUrl`, emits `ToastTemplateB`. Both include real UTC ISO-8601 `createdDateTime`, `platformViews.previewDisabled`, and a unique 9-digit numeric `localNotificationId`. (`updatedDateTime` and `expirationDateTime` are intentionally omitted so ShellUI's overlay renders reliably.) Optional `"userId"` overrides the default `0xFE` system user ID.

Request:
```json
{
  "cmd": "interactive",
  "message": "Debug Menu",
  "subMessage": "Press button to open Debug Settings",
  "icon": "system",
  "iconType": "Predefined",
  "actionName": "Open Debug Settings",
  "actionUrl": "pssettings:play?function=debug_settings",
  "channelType": "Downloads",
  "userId": 254,
  "isLogged": true
}
```
Response:
```json
{"ok":true,"mode":"interactive","id":"482910384","ret":0}
```

### `trophy` — `InteractiveToastTrophy`
Renders the native PS5 trophy pop-up (`bronze`, `silver`, `gold`, or `platinum`) with bundled 128×128 grade PNGs staged lazily to `/user/data/ps5toast` and optional `"progress"` (0–100), `"iconUrl"`, and `"userId"` (default `0xFE`).

Request:
```json
{
  "cmd": "trophy",
  "message": "Touch Grass",
  "subMessage": "PS5 Debug Toast",
  "grade": "platinum",
  "progress": 100,
  "isLogged": true
}
```
Response:
```json
{"ok":true,"mode":"native_trophy","grade":"platinum","iconDir":"/user/data/ps5toast","id":"482910385","ret":0}
```

### `native` — Overlay-Safe Native PS5 Scenarios
Renders `ToastTemplateA` / `ToastTemplateB` styled for PS5 system scenarios (`message`, `friend_request`, `friend_online`, `party`, `volume`, `mix`, `device`, `icon_only`, `custom_a`, `custom_b`) with optional `"extraMessage"`, `"icon"`, `"channelType"`, `"soundEffect"`, `"value"`, `"device"`, `"battery"`, and `"userId"` (default `0xFE`).

Request:
```json
{
  "cmd": "native",
  "template": "volume",
  "message": "Audio Volume",
  "soundEffect": "default",
  "value": 75,
  "isLogged": true
}
```
Response:
```json
{"ok":true,"mode":"native","template":"volume","id":"482910386","ret":0}
```

### `shutdown` — Graceful Exit
Request:
```json
{"cmd":"shutdown"}
```
Response:
```json
{"ok":true,"status":"stopping"}
```

## 2. One-Shot ELF Template (`ps5_toast_oneshot.elf`, TCP `:9021` / `:9020`)

Host apps locate the 16-byte magic `"PS5TOAST_1SHOT!\0"` in `.data`:
- `+0x00`: `char magic[16]`
- `+0x10`: `uint32_t version` (`1`)
- `+0x14`: `uint32_t reserved` (`0`)
- `+0x18`: `OrbisNotificationRequest req` (`0xC30` bytes)
  - `req + 0x10`: `target_id = -1`
  - `req + 0x2C`: `use_icon_image_uri` (`1` or `0`)
  - `req + 0x2D`: `message[1024]` (UTF-8, NUL-terminated)
  - `req + 0x42D`: `uri[1024]` (UTF-8, NUL-terminated)

## 3. PS5 DDP Discovery (UDP `:9302`)

Broadcast + directed subnet broadcast of:
```http
SRCH * HTTP/1.1\r\ndevice-discovery-protocol-version:00030010\r\n\r\n
```
Responses start with `HTTP/1.1 200` (Awake) or `HTTP/1.1 620` (Standby).

## 4. Recommended Timing Specification

| Parameter | Value | Rationale |
| :--- | :--- | :--- |
| Daemon `SO_RCVTIMEO` / `SO_SNDTIMEO` | `5 s` (total monotonic budget) | Prevents Slowloris and zero-window stalls |
| Daemon accept-error rebind sleep | `2 s` | Recovers cleanly after Rest Mode / NIC reset |
| Prior-instance teardown | `200 ms × 15` (`SIGTERM` → `SIGKILL` at 1.5 s) | Avoids `:6969` split-brain |
| Post-Sony-call pacing | `200 ms` | Matches `ps5upload` stability grace on FW 9.60+ |
| Client connect timeout | `1.5 s` (toast/ping), `3.0 s` (deploy) | Absorbs Wi-Fi jitter & ARP wake |
| Client read timeout | `1.2 s` ping, `3.0 s` Orbis, `4.0 s` Interactive | Covers cold `dlopen("libSceNotification.sprx")` |
| Deploy-to-ping backoff | `150, 250, 400, 600, 800, 1000, 1200 ms` | Covers `elfldr` spawn + prior-instance kill |
| Rest Mode resume settle | `1.5 s` + read-only `KstuffFpkgResume` poll (up to `5 s`) | Waits for NIC + `kstuff-ng-p2k v1.06.3` cleanly |
| Min sequence interval | `350 ms` hard floor (`2.5–3.5 s` default) | Prevents ShellUI queue drops |
