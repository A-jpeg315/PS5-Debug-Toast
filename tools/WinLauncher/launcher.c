#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif
#define WIN32_LEAN_AND_MEAN
#include <stddef.h>
#include <windows.h>

static size_t wlen(const wchar_t *s) {
    size_t n = 0;
    while (s[n] != L'\0') {
        n++;
    }
    return n;
}

static int append_str(wchar_t *dst, size_t dstCap, size_t *pos, const wchar_t *src) {
    size_t len = wlen(src);
    if (*pos + len >= dstCap) {
        return 0;
    }
    for (size_t i = 0; i < len; i++) {
        dst[*pos + i] = src[i];
    }
    *pos += len;
    dst[*pos] = L'\0';
    return 1;
}

static int file_exists(const wchar_t *path) {
    DWORD attrs = GetFileAttributesW(path);
    return (attrs != INVALID_FILE_ATTRIBUTES) && ((attrs & FILE_ATTRIBUTE_DIRECTORY) == 0);
}

static const wchar_t *skip_argv0(const wchar_t *cmd) {
    const wchar_t *p = cmd;
    while (*p == L' ' || *p == L'\t') {
        p++;
    }
    if (*p == L'"') {
        p++;
        while (*p != L'\0' && *p != L'"') {
            p++;
        }
        if (*p == L'"') {
            p++;
        }
    } else {
        while (*p != L'\0' && *p != L' ' && *p != L'\t') {
            p++;
        }
    }
    while (*p == L' ' || *p == L'\t') {
        p++;
    }
    return p;
}

int WINAPI wWinMain(HINSTANCE hInstance, HINSTANCE hPrevInstance, PWSTR lpCmdLine, int nCmdShow) {
    (void)hInstance;
    (void)hPrevInstance;
    (void)lpCmdLine;
    (void)nCmdShow;

    wchar_t baseDir[4096];
    DWORD len = GetModuleFileNameW(NULL, baseDir, 4096);
    if (len == 0 || len >= 4096) {
        MessageBoxW(
            NULL,
            L"Could not determine the location of PS5DebugToast.exe.",
            L"PS5 Debug Toast",
            MB_OK | MB_ICONERROR);
        return 1;
    }

    size_t slash = 0;
    int foundSlash = 0;
    for (size_t i = 0; i < len; i++) {
        if (baseDir[i] == L'\\' || baseDir[i] == L'/') {
            slash = i;
            foundSlash = 1;
        }
    }
    if (foundSlash) {
        baseDir[slash + 1] = L'\0';
    } else {
        baseDir[0] = L'\0';
    }

    static const wchar_t *candidates[] = {
        L"app\\PS5DebugToast.WinUI.exe",
        L"PS5DebugToast.WinUI\\bin\\x64\\Release\\net10.0-windows10.0.26100.0\\win-x64\\PS5DebugToast.WinUI.exe",
        L"PS5DebugToast.WinUI\\bin\\x64\\Debug\\net10.0-windows10.0.26100.0\\win-x64\\PS5DebugToast.WinUI.exe"
    };

    wchar_t targetPath[4096];
    int found = 0;
    for (size_t i = 0; i < (sizeof(candidates) / sizeof(candidates[0])); i++) {
        size_t pos = 0;
        targetPath[0] = L'\0';
        if (append_str(targetPath, 4096, &pos, baseDir) &&
            append_str(targetPath, 4096, &pos, candidates[i]) &&
            file_exists(targetPath)) {
            found = 1;
            break;
        }
    }

    if (!found) {
        MessageBoxW(
            NULL,
            L"Could not find app\\PS5DebugToast.WinUI.exe.\n\n"
            L"Keep the app\\ and payloads\\ folders next to PS5DebugToast.exe, "
            L"or build PS5DebugToast.WinUI in Release | x64 if running from source.",
            L"PS5 Debug Toast",
            MB_OK | MB_ICONERROR);
        return 1;
    }

    wchar_t targetDir[4096];
    size_t targetLen = wlen(targetPath);
    size_t targetSlash = 0;
    int foundTargetSlash = 0;
    for (size_t i = 0; i < targetLen; i++) {
        targetDir[i] = targetPath[i];
        if (targetPath[i] == L'\\' || targetPath[i] == L'/') {
            targetSlash = i;
            foundTargetSlash = 1;
        }
    }
    if (foundTargetSlash) {
        targetDir[targetSlash + 1] = L'\0';
    } else {
        targetDir[0] = L'\0';
    }

    const wchar_t *args = skip_argv0(GetCommandLineW());
    int hasArgs = (*args != L'\0');

    wchar_t cmdLine[8192];
    size_t pos = 0;
    cmdLine[0] = L'\0';
    if (!append_str(cmdLine, 8192, &pos, L"\"") ||
        !append_str(cmdLine, 8192, &pos, targetPath) ||
        !append_str(cmdLine, 8192, &pos, L"\"") ||
        (hasArgs &&
         (!append_str(cmdLine, 8192, &pos, L" ") ||
          !append_str(cmdLine, 8192, &pos, args)))) {
        MessageBoxW(
            NULL,
            L"Command line is too long to launch PS5DebugToast.WinUI.exe.",
            L"PS5 Debug Toast",
            MB_OK | MB_ICONERROR);
        return 1;
    }

    STARTUPINFOW si;
    ZeroMemory(&si, sizeof(si));
    si.cb = sizeof(si);
    PROCESS_INFORMATION pi;
    ZeroMemory(&pi, sizeof(pi));

    if (!CreateProcessW(
            targetPath,
            cmdLine,
            NULL,
            NULL,
            TRUE,
            0,
            NULL,
            foundTargetSlash ? targetDir : NULL,
            &si,
            &pi)) {
        DWORD err = GetLastError();
        wchar_t msg[256];
        wsprintfW(msg, L"Failed to launch PS5DebugToast.WinUI.exe (error %lu).", (unsigned long)err);
        MessageBoxW(NULL, msg, L"PS5 Debug Toast", MB_OK | MB_ICONERROR);
        return 1;
    }

    if (hasArgs) {
        WaitForSingleObject(pi.hProcess, INFINITE);
        DWORD exitCode = 1;
        GetExitCodeProcess(pi.hProcess, &exitCode);
        CloseHandle(pi.hThread);
        CloseHandle(pi.hProcess);
        return (int)exitCode;
    }

    DWORD waitRes = WaitForSingleObject(pi.hProcess, 1500);
    if (waitRes == WAIT_OBJECT_0) {
        DWORD exitCode = 1;
        GetExitCodeProcess(pi.hProcess, &exitCode);
        CloseHandle(pi.hThread);
        CloseHandle(pi.hProcess);
        if (exitCode != 0) {
            wchar_t msg[512];
            wsprintfW(
                msg,
                L"PS5DebugToast.WinUI.exe exited immediately (code %lu / 0x%08lX).\n\n"
                L"Ensure both prerequisites are installed:\n"
                L"  - .NET 10 Desktop Runtime (x64)\n"
                L"  - Windows App Runtime 1.8 (x64)\n\n"
                L"Check %%TEMP%%\\PS5DebugToast_WinUI_crash.log for details.",
                (unsigned long)exitCode,
                (unsigned long)exitCode);
            MessageBoxW(NULL, msg, L"PS5 Debug Toast", MB_OK | MB_ICONERROR);
        }
        return (int)exitCode;
    }

    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);
    return 0;
}
