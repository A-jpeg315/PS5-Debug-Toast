#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# End-to-end Linux sandbox verification for PS5 Debug Toast release tarballs.
# Requires NO .NET SDK — validates the exact self-contained user archive.
#
# Usage:
#   ./verify-linux-sandbox.sh <path-to-tar.gz> [--test-system | --system-only]

set -euo pipefail

if [ "$#" -lt 1 ] || [ "$#" -gt 2 ]; then
    echo "Usage: $0 <path-to-tar.gz> [--test-system | --system-only]" >&2
    exit 2
fi

TARBALL="$(readlink -f "$1")"
MODE="${2:-user}"
if [ "$MODE" != "user" ] && [ "$MODE" != "--test-system" ] && [ "$MODE" != "--system-only" ]; then
    echo "Unknown mode: $MODE" >&2
    exit 2
fi
if [ ! -f "$TARBALL" ]; then
    echo "FAIL: Tarball not found: $TARBALL" >&2
    exit 1
fi

WORK="$(mktemp -d)"
MOCK_PID=""

cleanup() {
    if [ -n "$MOCK_PID" ] && kill -0 "$MOCK_PID" 2>/dev/null; then
        kill "$MOCK_PID" 2>/dev/null || true
        wait "$MOCK_PID" 2>/dev/null || true
    fi
    rm -rf "$WORK"
}
trap cleanup EXIT

echo "=== PS5 Debug Toast Linux Sandbox Verification ==="
echo "Arch:    $(uname -m)"
echo "Kernel:  $(uname -r)"
echo "Tarball: $(basename "$TARBALL")"
echo "Mode:    $MODE"

echo "=== [1/7] Extracting tarball & checking modes / line endings ==="
tar -xzf "$TARBALL" -C "$WORK"
PKG_DIR="$(find "$WORK" -mindepth 1 -maxdepth 1 -type d | head -n 1)"
if [ -z "$PKG_DIR" ] || [ ! -d "$PKG_DIR" ]; then
    echo "FAIL: No root directory found inside tarball" >&2
    exit 1
fi

for exe in bin/ps5debugtoast bin/ps5debugtoast-desktop install-linux.sh uninstall-linux.sh; do
    if [ ! -x "${PKG_DIR}/${exe}" ]; then
        echo "FAIL: Missing executable permission on ${exe}" >&2
        exit 1
    fi
done
for pf in payloads/ps5_toastd.elf payloads/ps5_toast_oneshot.elf payloads/LICENSE-GPLv3.txt; do
    if [ ! -s "${PKG_DIR}/${pf}" ]; then
        echo "FAIL: Missing or empty payload file ${pf}" >&2
        exit 1
    fi
done
for txt in install-linux.sh uninstall-linux.sh share/applications/ps5debugtoast.desktop; do
    if LC_ALL=C grep -q $'\r' "${PKG_DIR}/${txt}"; then
        echo "FAIL: CRLF line ending detected in ${txt}" >&2
        exit 1
    fi
done
echo "OK: Permissions, sidecar ELFs, and LF endings verified"

run_system_check() {
    echo "=== [SYS] Verifying --system install & uninstall ==="
    local sys_prefix=()
    if [ "$(id -u)" -ne 0 ]; then
        sys_prefix=(sudo)
    fi

    "${sys_prefix[@]}" "${PKG_DIR}/install-linux.sh" --system
    for f in /usr/local/bin/ps5debugtoast /usr/local/bin/ps5debugtoast-desktop \
             /usr/local/share/ps5debugtoast/payloads/ps5_toastd.elf \
             /usr/local/share/applications/ps5debugtoast.desktop \
             /usr/local/share/icons/hicolor/scalable/apps/ps5debugtoast.svg; do
        if [ ! -e "$f" ]; then
            echo "FAIL: Missing system-installed file $f" >&2
            exit 1
        fi
    done

    /usr/local/bin/ps5debugtoast --check >/dev/null
    /usr/local/bin/ps5debugtoast-desktop --check >/dev/null
    if command -v desktop-file-validate >/dev/null 2>&1; then
        desktop-file-validate /usr/local/share/applications/ps5debugtoast.desktop
    fi

    "${sys_prefix[@]}" "${PKG_DIR}/uninstall-linux.sh" --system
    for f in /usr/local/bin/ps5debugtoast /usr/local/bin/ps5debugtoast-desktop \
             /usr/local/share/ps5debugtoast \
             /usr/local/share/applications/ps5debugtoast.desktop; do
        if [ -e "$f" ]; then
            echo "FAIL: System uninstall left behind $f" >&2
            exit 1
        fi
    done
    echo "OK: --system install, check, and uninstall verified"
}

if [ "$MODE" = "--system-only" ]; then
    run_system_check
    exit 0
fi

echo "=== [2/7] Unpacked-tarball smoke checks (pre-install) ==="
"${PKG_DIR}/bin/ps5debugtoast" --version
"${PKG_DIR}/bin/ps5debugtoast" --check
"${PKG_DIR}/bin/ps5debugtoast-desktop" --version
"${PKG_DIR}/bin/ps5debugtoast-desktop" --check
echo "OK: Pre-install binaries execute and locate ../payloads"

echo "=== [3/7] Rootless --user install with isolated XDG paths ==="
SANDBOX_HOME="${WORK}/home"
SANDBOX_DATA="${WORK}/xdg-data"
SANDBOX_CONFIG="${WORK}/xdg-config"
mkdir -p "$SANDBOX_HOME" "$SANDBOX_DATA" "$SANDBOX_CONFIG"

env HOME="$SANDBOX_HOME" XDG_DATA_HOME="$SANDBOX_DATA" XDG_CONFIG_HOME="$SANDBOX_CONFIG" \
    "${PKG_DIR}/install-linux.sh"

CLI_BIN="${SANDBOX_HOME}/.local/bin/ps5debugtoast"
DESK_BIN="${SANDBOX_HOME}/.local/bin/ps5debugtoast-desktop"
DESKTOP_FILE="${SANDBOX_DATA}/applications/ps5debugtoast.desktop"
for f in "$CLI_BIN" "$DESK_BIN" \
         "${SANDBOX_DATA}/ps5debugtoast/payloads/ps5_toastd.elf" \
         "${SANDBOX_DATA}/ps5debugtoast/payloads/ps5_toast_oneshot.elf" \
         "$DESKTOP_FILE" \
         "${SANDBOX_DATA}/icons/hicolor/scalable/apps/ps5debugtoast.svg"; do
    if [ ! -e "$f" ]; then
        echo "FAIL: Missing user-installed file $f" >&2
        exit 1
    fi
done
if ! grep -q "^Exec=${DESK_BIN}\$" "$DESKTOP_FILE"; then
    echo "FAIL: Desktop Exec= was not rewritten to ${DESK_BIN}" >&2
    cat "$DESKTOP_FILE" >&2
    exit 1
fi
if command -v desktop-file-validate >/dev/null 2>&1; then
    desktop-file-validate "$DESKTOP_FILE"
fi
echo "OK: Rootless XDG install & .desktop validation passed"

echo "=== [4/7] Shared library (ldd) audit ==="
for b in "$CLI_BIN" "$DESK_BIN"; do
    echo "--- ldd $(basename "$b") ---"
    ldd_out="$(ldd "$b")"
    echo "$ldd_out"
    if echo "$ldd_out" | grep -q "not found"; then
        echo "FAIL: Unresolved shared library in $b" >&2
        exit 1
    fi
done
echo "OK: Zero missing shared libraries"

echo "=== [5/7] End-to-end CLI suite vs loopback mock PS5 ==="
MOCK_STATE="${WORK}/mock_ports.json"
MOCK_LOG="${WORK}/mock_events.json"

python3 - "$MOCK_STATE" "$MOCK_LOG" <<'PY' &
import json
import socket
import sys
import threading

state_path, log_path = sys.argv[1], sys.argv[2]
events = []
lock = threading.Lock()
stop_event = threading.Event()

def record(item):
    with lock:
        events.append(item)
        with open(log_path, "w", encoding="utf-8") as fh:
            json.dump(events, fh)

daemon_sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
daemon_sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
daemon_sock.bind(("127.0.0.1", 0))
daemon_sock.listen(16)
daemon_sock.settimeout(0.25)
daemon_port = daemon_sock.getsockname()[1]

elf_sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
elf_sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
elf_sock.bind(("127.0.0.1", 0))
elf_sock.listen(8)
elf_sock.settimeout(0.25)
elf_port = elf_sock.getsockname()[1]

with open(state_path, "w", encoding="utf-8") as fh:
    json.dump({"daemon_port": daemon_port, "elf_port": elf_port}, fh)

def handle_daemon():
    while not stop_event.is_set():
        try:
            conn, _ = daemon_sock.accept()
        except socket.timeout:
            continue
        except OSError:
            break
        with conn:
            conn.settimeout(2.0)
            data = b""
            while b"\n" not in data and len(data) < 65536:
                chunk = conn.recv(4096)
                if not chunk:
                    break
                data += chunk
            line = data.decode("utf-8", errors="replace").strip()
            if not line:
                continue
            try:
                req = json.loads(line)
            except Exception as exc:
                conn.sendall((json.dumps({"ok": False, "err": str(exc)}) + "\n").encode())
                continue
            cmd = req.get("cmd", "toast")
            record({"server": "daemon", "cmd": cmd, "req": req})
            if cmd == "ping":
                resp = {
                    "ok": True,
                    "daemon": "ps5_toastd",
                    "version": "1.0.0",
                    "capabilities": ["orbis_icon", "interactive_toast", "shutdown"],
                }
            elif cmd == "toast":
                resp = {"ok": True, "icon": bool(req.get("icon"))}
            elif cmd == "interactive":
                resp = {"ok": True, "mode": "interactive"}
            elif cmd == "shutdown":
                resp = {"ok": True}
            else:
                resp = {"ok": False, "err": f"unknown cmd: {cmd}"}
            conn.sendall((json.dumps(resp) + "\n").encode())

def handle_elf():
    while not stop_event.is_set():
        try:
            conn, _ = elf_sock.accept()
        except socket.timeout:
            continue
        except OSError:
            break
        with conn:
            conn.settimeout(5.0)
            chunks = []
            while True:
                try:
                    chunk = conn.recv(65536)
                except socket.timeout:
                    break
                if not chunk:
                    break
                chunks.append(chunk)
            payload = b"".join(chunks)
            record({
                "server": "elfldr",
                "bytes": len(payload),
                "is_elf": payload[:4] == b"\x7fELF",
            })
            conn.sendall(b'{"ok":true}\n')

t1 = threading.Thread(target=handle_daemon, daemon=True)
t2 = threading.Thread(target=handle_elf, daemon=True)
t1.start()
t2.start()
try:
    t1.join(timeout=60)
except KeyboardInterrupt:
    pass
finally:
    stop_event.set()
    daemon_sock.close()
    elf_sock.close()
PY
MOCK_PID=$!

for _ in $(seq 1 50); do
    if [ -s "$MOCK_STATE" ]; then
        break
    fi
    sleep 0.1
done
if [ ! -s "$MOCK_STATE" ]; then
    echo "FAIL: Mock PS5 server did not start" >&2
    exit 1
fi

DAEMON_PORT="$(python3 -c "import json; print(json.load(open('$MOCK_STATE'))['daemon_port'])")"
ELF_PORT="$(python3 -c "import json; print(json.load(open('$MOCK_STATE'))['elf_port'])")"

run_cli() {
    env HOME="$SANDBOX_HOME" XDG_DATA_HOME="$SANDBOX_DATA" XDG_CONFIG_HOME="$SANDBOX_CONFIG" \
        "$CLI_BIN" "$@"
}

run_cli --check >/dev/null
run_cli --presets --json | python3 -c "import json,sys; d=json.load(sys.stdin); assert len(d)>=56, f'presets={len(d)}'"
run_cli --discover --notify-port "$DAEMON_PORT" --json | python3 -c "import json,sys; d=json.load(sys.stdin); assert isinstance(d, list)"
run_cli --probe --ip 127.0.0.1 --elf-port "$ELF_PORT" --notify-port "$DAEMON_PORT" --json \
    | python3 -c "import json,sys; d=json.load(sys.stdin); assert d['daemonOnline'] is True and d['daemonInteractive'] is True, d"
run_cli --ping-daemon --ip 127.0.0.1 --notify-port "$DAEMON_PORT" --json \
    | python3 -c "import json,sys; d=json.load(sys.stdin); assert d['online'] is True and d['version']=='1.0.0', d"
run_cli --send --ip 127.0.0.1 --notify-port "$DAEMON_PORT" --mode daemon \
    --title "Linux Sandbox Test" --subtitle "Trophy Check" --icon trophy --json \
    | python3 -c "import json,sys; d=json.load(sys.stdin); assert d['ok'] is True, d"
run_cli --send-interactive --ip 127.0.0.1 --notify-port "$DAEMON_PORT" \
    --title "Debug Menu" --action-name "Open" --action-url "pssettings:play?function=debug_settings" --json \
    | python3 -c "import json,sys; d=json.load(sys.stdin); assert d['ok'] is True, d"
run_cli --deploy-daemon --ip 127.0.0.1 --elf-port "$ELF_PORT" --notify-port "$DAEMON_PORT" --json \
    | python3 -c "import json,sys; d=json.load(sys.stdin); assert d['ok'] is True, d"

EXPORT_DAEMON="${WORK}/exported_daemon.elf"
EXPORT_TOAST="${WORK}/exported_toast.elf"
run_cli --export-elf --type daemon --out "$EXPORT_DAEMON" >/dev/null
run_cli --export-elf --type toast --title "Export Test" --subtitle "Sub" --icon trophy --out "$EXPORT_TOAST" >/dev/null
python3 -c 'import sys; a,b=open(sys.argv[1],"rb").read(),open(sys.argv[2],"rb").read(); assert a==b, f"mismatch {len(a)} vs {len(b)}"' \
    "$EXPORT_DAEMON" "${SANDBOX_DATA}/ps5debugtoast/payloads/ps5_toastd.elf"
if [ ! -s "$EXPORT_TOAST" ]; then
    echo "FAIL: Exported one-shot ELF is empty" >&2
    exit 1
fi

run_cli --stop-daemon --ip 127.0.0.1 --notify-port "$DAEMON_PORT" --json \
    | python3 -c "import json,sys; d=json.load(sys.stdin); assert d['ok'] is True, d"

python3 - "$MOCK_LOG" <<'PY'
import json, sys
events = json.load(open(sys.argv[1], encoding="utf-8"))
cmds = [e["cmd"] for e in events if e.get("server") == "daemon"]
assert "ping" in cmds, f"missing ping in {cmds}"
assert "toast" in cmds, f"missing toast in {cmds}"
assert "interactive" in cmds, f"missing interactive in {cmds}"
assert "shutdown" in cmds, f"missing shutdown in {cmds}"
toasts = [e["req"] for e in events if e.get("cmd") == "toast"]
assert any(t.get("icon") == "cxml://psnotification/tex_default_icon_trophy" for t in toasts), f"missing trophy icon URI in {toasts}"
uploads = [e for e in events if e.get("server") == "elfldr" and e.get("bytes", 0) > 0]
assert uploads and uploads[0]["is_elf"] is True and uploads[0]["bytes"] >= 100000, f"bad elfldr upload: {uploads}"
print(f"OK: Mock PS5 verified daemon cmds={len(cmds)} and elfldr upload={uploads[0]['bytes']}B")
PY

kill "$MOCK_PID" 2>/dev/null || true
wait "$MOCK_PID" 2>/dev/null || true
MOCK_PID=""

echo "=== [6/7] Avalonia GUI launch & 4-tab render under Xvfb ==="
GUI_OUT="${WORK}/gui_smoke.out"
env HOME="$SANDBOX_HOME" XDG_DATA_HOME="$SANDBOX_DATA" XDG_CONFIG_HOME="$SANDBOX_CONFIG" \
    timeout 45s xvfb-run -a -s "-screen 0 1280x820x24" "$DESK_BIN" --smoke-ui | tee "$GUI_OUT"
if ! grep -q "OK: Avalonia GUI smoke test passed" "$GUI_OUT"; then
    echo "FAIL: Avalonia GUI smoke test did not report OK" >&2
    exit 1
fi
if [ ! -s "${SANDBOX_CONFIG}/ps5debugtoast/settings.json" ]; then
    echo "FAIL: settings.json was not created in XDG_CONFIG_HOME" >&2
    exit 1
fi
echo "OK: Avalonia GUI rendered all 4 tabs and persisted XDG config"

echo "=== [7/7] Rootless uninstall & config preservation ==="
env HOME="$SANDBOX_HOME" XDG_DATA_HOME="$SANDBOX_DATA" XDG_CONFIG_HOME="$SANDBOX_CONFIG" \
    "${PKG_DIR}/uninstall-linux.sh"
for f in "$CLI_BIN" "$DESK_BIN" "$DESKTOP_FILE" \
         "${SANDBOX_DATA}/ps5debugtoast" \
         "${SANDBOX_DATA}/icons/hicolor/scalable/apps/ps5debugtoast.svg"; do
    if [ -e "$f" ]; then
        echo "FAIL: Uninstall left behind $f" >&2
        exit 1
    fi
done
if [ ! -s "${SANDBOX_CONFIG}/ps5debugtoast/settings.json" ]; then
    echo "FAIL: Uninstall deleted user config in XDG_CONFIG_HOME" >&2
    exit 1
fi
echo "OK: Rootless uninstall cleaned binaries/data and preserved user config"

if [ "$MODE" = "--test-system" ]; then
    run_system_check
fi

echo "=== ALL LINUX SANDBOX CHECKS PASSED ==="
