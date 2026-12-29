#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Portable PS5 ELF builder for Linux, macOS, and Windows Git Bash.
# Builds ps5_toastd.elf (persistent daemon) and ps5_toast_oneshot.elf (dual-ABI one-shot template).

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Handle Windows Git Bash / MSYS2 path conversion cleanly
IS_MSYS=0
case "$(uname -s)" in
    MSYS*|MINGW*|CYGWIN*)
        IS_MSYS=1
        export MSYS2_ARG_CONV_EXCL="*"
        ;;
esac

norm_path() {
    if [ "$IS_MSYS" -eq 1 ] && command -v cygpath >/dev/null 2>&1; then
        cygpath -m "$1"
    else
        printf '%s' "$1"
    fi
}

# 1. Discover PS5_PAYLOAD_SDK
SDK_ROOT="${PS5_PAYLOAD_SDK:-}"
if [ -z "$SDK_ROOT" ]; then
    for candidate in \
        "/opt/ps5-payload-sdk" \
        "/usr/local/ps5-payload-sdk" \
        "${HOME}/.local/tools/ps5-payload-sdk/ps5-payload-sdk" \
        "${HOME}/.local/tools/ps5-payload-sdk"
    do
        if [ -f "${candidate}/ldscripts/elf_x86_64.x" ]; then
            SDK_ROOT="$candidate"
            break
        fi
    done
fi

if [ -z "$SDK_ROOT" ] || [ ! -f "${SDK_ROOT}/ldscripts/elf_x86_64.x" ]; then
    echo "ERROR: PS5_PAYLOAD_SDK not found. Set PS5_PAYLOAD_SDK=/path/to/ps5-payload-sdk" >&2
    exit 1
fi

# 2. Discover LLVM 18+ toolchain (no llvm-config required)
pick_tool() {
    local env_dir="${LLVM_BIN:-}"
    local shift_name="$1"
    shift
    if [ -n "$env_dir" ]; then
        if [ -x "${env_dir}/${shift_name}" ]; then printf '%s' "${env_dir}/${shift_name}"; return 0; fi
        if [ -x "${env_dir}/${shift_name}.exe" ]; then printf '%s' "${env_dir}/${shift_name}.exe"; return 0; fi
    fi
    for name in "$shift_name" "$@"; do
        if command -v "$name" >/dev/null 2>&1; then
            command -v "$name"
            return 0
        fi
    done
    if [ -d "/opt/homebrew/opt/llvm/bin" ] && [ -x "/opt/homebrew/opt/llvm/bin/${shift_name}" ]; then
        printf '%s' "/opt/homebrew/opt/llvm/bin/${shift_name}"
        return 0
    fi
    return 1
}

CLANG="$(pick_tool clang clang-21 clang-20 clang-19 clang-18)" || { echo "ERROR: clang (18+) not found." >&2; exit 1; }
LLD="$(pick_tool ld.lld ld.lld-21 ld.lld-20 ld.lld-19 ld.lld-18)" || { echo "ERROR: ld.lld (18+) not found." >&2; exit 1; }
STRIP="$(pick_tool llvm-strip llvm-strip-21 llvm-strip-20 llvm-strip-19 llvm-strip-18 strip)" || { echo "ERROR: llvm-strip not found." >&2; exit 1; }
READELF="$(pick_tool llvm-readelf llvm-readelf-21 llvm-readelf-20 llvm-readelf-19 llvm-readelf-18 readelf)" || { echo "ERROR: llvm-readelf/readelf not found." >&2; exit 1; }
OBJDUMP="$(pick_tool llvm-objdump llvm-objdump-21 llvm-objdump-20 llvm-objdump-19 llvm-objdump-18 objdump)" || { echo "ERROR: llvm-objdump/objdump not found." >&2; exit 1; }

SDK_ARG="$(norm_path "$SDK_ROOT")"
DIR_ARG="$(norm_path "$SCRIPT_DIR")"

echo "Using SDK:   ${SDK_ARG}"
echo "Using clang: ${CLANG}"

# 3. Host unit test
TEST_BIN="${SCRIPT_DIR}/ps5_toastd_host_test"
if [ "$IS_MSYS" -eq 1 ]; then TEST_BIN="${TEST_BIN}.exe"; fi
TEST_ARG="$(norm_path "$TEST_BIN")"

echo "Running ps5_toastd HOST_JSON_TEST..."
"$CLANG" -DHOST_JSON_TEST -O2 -Wall -Wextra -Werror "${DIR_ARG}/ps5_toastd.c" -o "$TEST_ARG"
"$TEST_BIN"
rm -f "$TEST_BIN"

sha256_file() {
    if command -v sha256sum >/dev/null 2>&1; then
        sha256sum "$1" | awk '{print $1}'
    elif command -v shasum >/dev/null 2>&1; then
        shasum -a 256 "$1" | awk '{print $1}'
    else
        echo "unavailable"
    fi
}

build_elf() {
    local base="$1"
    local src="${DIR_ARG}/${base}.c"
    local obj="${DIR_ARG}/${base}.o"
    local elf="${DIR_ARG}/${base}.elf"
    local elf_posix="${SCRIPT_DIR}/${base}.elf"

    echo "Cross-compiling ${base}.c for x86_64-sie-ps5..."
    "$CLANG" \
        -target x86_64-sie-ps5 \
        -fvisibility-nodllstorageclass=default \
        -isysroot "$SDK_ARG" \
        -isystem "${SDK_ARG}/target/include" \
        -fno-stack-protector \
        -fno-plt \
        -femulated-tls \
        -O2 -Wall -Wextra -Werror \
        -c "$src" \
        -o "$obj"

    echo "Linking ${base}.elf..."
    "$LLD" \
        -m elf_x86_64 \
        -pie \
        --eh-frame-hdr \
        --as-needed \
        -z max-page-size=0x4000 \
        --hash-style=gnu \
        -mllvm -emulated-tls \
        -T "${SDK_ARG}/ldscripts/elf_x86_64.x" \
        -L "${SDK_ARG}/target/lib" \
        "${SDK_ARG}/target/lib/crt1.o" \
        "$obj" \
        -lc -lkernel_web -lSceLibcInternal \
        -o "$elf"

    "$STRIP" --strip-unneeded "$elf"
    rm -f "${SCRIPT_DIR}/${base}.o"

    local size hash hdr
    size="$(wc -c < "$elf_posix" | tr -d ' ')"
    hash="$(sha256_file "$elf_posix")"
    echo "Built ${base}.elf (${size} bytes) SHA256=${hash}"

    hdr="$("$READELF" -h -l -d "$elf")"
    grep -q "ELF64" <<< "$hdr" || { echo "FAIL: not ELF64" >&2; exit 1; }
    grep -q "DYN" <<< "$hdr" || { echo "FAIL: not ET_DYN" >&2; exit 1; }
    grep -q "X86-64" <<< "$hdr" || { echo "FAIL: not EM_X86_64" >&2; exit 1; }
    grep -q "0x4000" <<< "$hdr" || { echo "FAIL: missing 0x4000 alignment" >&2; exit 1; }
    if grep -q "libSceNotification.sprx" <<< "$hdr"; then
        echo "FAIL: ${base}.elf must not hard-link libSceNotification.sprx" >&2
        exit 1
    fi
    if grep -q "libSceNet.sprx" <<< "$hdr"; then
        echo "FAIL: ${base}.elf has unused DT_NEEDED libSceNet.sprx" >&2
        exit 1
    fi
    local dis
    dis="$("$OBJDUMP" -d "$elf")"
    for fw in 0x14230000 0x14400000 0x14420000; do
        if ! grep -qF "$fw" <<< "$dis"; then
            echo "FAIL: ${base}.elf missing FW check ${fw} (rebuild crt1.o from ps5-payload-dev/sdk >= ca939c8d)" >&2
            exit 1
        fi
    done
    echo "OK: ${base}.elf verified (ELF64, ET_DYN PIE, EM_X86_64, 0x4000 align, clean DT_NEEDED, FW 14.23/14.40/14.42)"
}

build_elf "ps5_toastd"
build_elf "ps5_toast_oneshot"
