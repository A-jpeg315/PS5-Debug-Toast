using System.Security.Cryptography;

namespace PS5DebugToast.Core;

public sealed class PayloadFileInfo
{
    public string FileName { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public byte[] Bytes { get; init; } = [];
    public string Sha256 { get; init; } = string.Empty;
    public string ShortSha256 => Sha256.Length >= 16 ? Sha256[..16] : Sha256;
    public int SizeBytes => Bytes.Length;
    public string SizeFormatted => $"{Bytes.Length / 1024.0:0.0} KB ({Bytes.Length:N0} B)";
}

/// <summary>
/// Locates GPL-3.0-or-later PS5 ELF sidecar payloads kept strictly separate from
/// MIT-licensed desktop/CLI assemblies (GPLv3 Section 5 aggregate boundary).
/// </summary>
public static class PayloadLocator
{
    public const string DaemonElfName = "ps5_toastd.elf";
    public const string OneShotElfName = "ps5_toast_oneshot.elf";
    public const string DaemonSourceName = "ps5_toastd.c";
    public const string OneShotSourceName = "ps5_toast_oneshot.c";
    public const string GplLicenseName = "LICENSE-GPLv3.txt";

    private static readonly Lock CacheLock = new();
    private static PayloadFileInfo? _cachedDaemon;
    private static PayloadFileInfo? _cachedOneShot;

    public static IEnumerable<string> GetSearchDirectories()
    {
        string? envDir = Environment.GetEnvironmentVariable("PS5DEBUGTOAST_PAYLOAD_DIR");
        if (!string.IsNullOrWhiteSpace(envDir))
        {
            yield return envDir.Trim();
        }

        string baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "payloads");
        yield return Path.Combine(baseDir, "elf");

        // Clean Windows/cross-platform layout where app\PS5DebugToast.WinUI.exe or cli\ps5debugtoast.exe
        // sit next to a single root payloads\ folder
        yield return Path.GetFullPath(Path.Combine(baseDir, "..", "payloads"));

        // Linux FHS / XDG / user-local install layout
        if (!OperatingSystem.IsWindows())
        {
            string? xdgData = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (!string.IsNullOrWhiteSpace(xdgData))
            {
                yield return Path.Combine(xdgData.Trim(), "ps5debugtoast", "payloads");
            }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                yield return Path.Combine(home, ".local", "share", "ps5debugtoast", "payloads");
            }
            yield return Path.GetFullPath(Path.Combine(baseDir, "..", "share", "ps5debugtoast", "payloads"));
            yield return "/usr/local/share/ps5debugtoast/payloads";
            yield return "/usr/share/ps5debugtoast/payloads";
        }

        // Dev checkout fallback (walk up up to 5 parents looking for elf/)
        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 6 && dir != null; i++)
        {
            yield return Path.Combine(dir.FullName, "elf");
            dir = dir.Parent;
        }
    }

    public static string? FindFile(string fileName)
    {
        foreach (string dir in GetSearchDirectories())
        {
            string candidate = Path.Combine(dir, fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            // Also check elf/LICENSE when looking for LICENSE-GPLv3.txt in dev tree
            if (fileName == GplLicenseName)
            {
                string devLicense = Path.Combine(dir, "LICENSE");
                if (File.Exists(devLicense))
                {
                    return devLicense;
                }
            }
        }
        return null;
    }

    public static PayloadFileInfo LoadDaemonElf()
    {
        lock (CacheLock)
        {
            if (_cachedDaemon != null && File.Exists(_cachedDaemon.FullPath))
            {
                return _cachedDaemon;
            }
            _cachedDaemon = LoadValidatedElf(DaemonElfName);
            return _cachedDaemon;
        }
    }

    public static PayloadFileInfo LoadOneShotElf()
    {
        lock (CacheLock)
        {
            if (_cachedOneShot != null && File.Exists(_cachedOneShot.FullPath))
            {
                return _cachedOneShot;
            }
            _cachedOneShot = LoadValidatedElf(OneShotElfName);
            return _cachedOneShot;
        }
    }

    public static string? LoadSourceText(string fileName)
    {
        string? path = FindFile(fileName);
        return path != null ? File.ReadAllText(path) : null;
    }

    public static PayloadFileInfo? TryLoadDaemonElf()
    {
        try
        {
            return LoadDaemonElf();
        }
        catch
        {
            return null;
        }
    }

    public static PayloadFileInfo? TryLoadOneShotElf()
    {
        try
        {
            return LoadOneShotElf();
        }
        catch
        {
            return null;
        }
    }

    private static PayloadFileInfo LoadValidatedElf(string fileName)
    {
        string? path = FindFile(fileName);
        if (path == null)
        {
            throw new FileNotFoundException(
                $"PS5 payload sidecar '{fileName}' was not found. Keep the 'payloads' folder next to the app, or set PS5DEBUGTOAST_PAYLOAD_DIR.");
        }

        byte[] bytes = File.ReadAllBytes(path);
        Ps5ElfBuilder.ValidatePs5ElfHeader(bytes, fileName);
        string sha = Convert.ToHexString(SHA256.HashData(bytes));
        return new PayloadFileInfo
        {
            FileName = fileName,
            FullPath = path,
            Bytes = bytes,
            Sha256 = sha
        };
    }
}
