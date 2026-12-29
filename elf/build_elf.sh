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
        -ffunction-sections \
        -fdata-sections \
        -Os -Wall -Wextra -Werror \
        -c "$src" \
        -o "$obj"

    echo "Linking ${base}.elf..."
    "$LLD" \
        -m elf_x86_64 \
        -pie \
        -e _start \
        --gc-sections \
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

    "$STRIP" --strip-unneeded --remove-section=.comment "$elf"
    rm -f "${SCRIPT_DIR}/${base}.o"

    local size hash hdr
    size="$(wc -c < "$elf_posix" | tr -d ' ')"
    hash="$(sha256_file "$elf_posix")"
    echo "Built ${base}.elf (${size} bytes) SHA256=${hash}"

    hdr="$("$READELF" -W -h -l -d "$elf")"
    grep -q "ELF64" <<< "$hdr" || { echo "FAIL: not ELF64" >&2; exit 1; }
    grep -q "DYN" <<< "$hdr" || { echo "FAIL: not ET_DYN" >&2; exit 1; }
    grep -q "X86-64" <<< "$hdr" || { echo "FAIL: not EM_X86_64" >&2; exit 1; }
    grep -q "0x4000" <<< "$hdr" || { echo "FAIL: missing 0x4000 alignment" >&2; exit 1; }
    grep -qE 'Entry point address:[[:space:]]+0x0([[:space:]]|$)' <<< "$hdr" || { echo "FAIL: ${base}.elf entry point is not 0x0" >&2; exit 1; }
    if grep -q "libSceNotification.sprx" <<< "$hdr"; then
        echo "FAIL: ${base}.elf must not hard-link libSceNotification.sprx" >&2
        exit 1
    fi
    if grep -q "libSceNet.sprx" <<< "$hdr"; then
        echo "FAIL: ${base}.elf has unused DT_NEEDED libSceNet.sprx" >&2
        exit 1
    fi
    local prev_end_page=-1 load_count=0 vaddr_hex memsz_hex vaddr memsz start_page end_page
    while read -r _ _ vaddr_hex _ _ memsz_hex _; do
        vaddr=$((vaddr_hex))
        memsz=$((memsz_hex))
        if (( (vaddr & 0x3FFF) != 0 )); then
            echo "FAIL: ${base}.elf PT_LOAD[${load_count}] VirtAddr ${vaddr_hex} is not 0x4000-page-aligned" >&2
            exit 1
        fi
        start_page=$((vaddr >> 14))
        if (( memsz > 0 )); then
            end_page=$(( (vaddr + memsz + 0x3FFF) >> 14 ))
        else
            end_page=$start_page
        fi
        if (( prev_end_page >= 0 && prev_end_page > start_page )); then
            echo "FAIL: ${base}.elf PT_LOAD[${load_count}] overlaps previous segment 0x4000 page range" >&2
            exit 1
        fi
        prev_end_page=$end_page
        load_count=$((load_count + 1))
    done < <(grep -E '^[[:space:]]*LOAD[[:space:]]+0x' <<< "$hdr")
    if (( load_count == 0 )); then
        echo "FAIL: ${base}.elf has no PT_LOAD segments" >&2
        exit 1
    fi
    local dis
    dis="$("$OBJDUMP" -d "$elf")"
    for fw in \
        0x7000000 0x7610000 0x8000000 0x9600000 \
        0x10000000 0x11000000 0x12000000 0x12700000 \
        0x13000000 0x13420000 0x13600000 \
        0x14000000 0x14230000 0x14400000 0x14420000
    do
        if ! grep -qF "$fw" <<< "$dis"; then
            echo "FAIL: ${base}.elf missing FW check ${fw} (rebuild crt1.o from ps5-payload-dev/sdk >= ca939c8d)" >&2
            exit 1
        fi
    done
    echo "OK: ${base}.elf verified (ELF64, ET_DYN PIE, e_entry=0x0, EM_X86_64, ${load_count} non-overlapping 0x4000 PT_LOADs, clean DT_NEEDED, Relapse FW 7.00-13.60 + ElNino 14.00-14.42)"
}

build_elf "ps5_toastd"
build_elf "ps5_toast_oneshot"

if ! grep -a -q "PS5TOAST_1SHOT!" "${SCRIPT_DIR}/ps5_toast_oneshot.elf"; then
    echo "FAIL: PS5TOAST_1SHOT! magic block not found in ps5_toast_oneshot.elf" >&2
    exit 1
fi
echo "OK: PS5TOAST_1SHOT! patch block present in ps5_toast_oneshot.elf"
