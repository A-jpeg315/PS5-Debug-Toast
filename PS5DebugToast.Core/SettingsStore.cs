using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PS5DebugToast.Core;

public sealed class SavedConsoleEntry
{
    public string Host { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Source { get; set; } = "manual";
    public string PowerState { get; set; } = string.Empty;
    public string SystemVersion { get; set; } = string.Empty;

    [JsonIgnore]
    public string DisplayText =>
        !string.IsNullOrEmpty(Name) && !string.Equals(Name, Host, StringComparison.OrdinalIgnoreCase)
            ? $"{Name} ({Host})"
            : Host;
}

public sealed class AppSettings
{
    public string SelectedConsoleHost { get; set; } = string.Empty;
    public string SelectedConsoleName { get; set; } = string.Empty;
    public string TransportMode { get; set; } = "auto";
    public int ElfLoaderPort { get; set; } = 9021;
    public int TcpNotifyPort { get; set; } = 6969;
    public string EngineUrl { get; set; } = "http://127.0.0.1:19113";
    public bool AllowLanEngine { get; set; }
    public bool ClickToSend { get; set; } = true;
    public bool UseNativeTrophyForPresets { get; set; }
    public string Language { get; set; } = "en";
    public string ThemeMode { get; set; } = "dark";
    public bool ReduceMotion { get; set; }
    public int TextScalePercent { get; set; } = 100;
    public bool HighContrastFocus { get; set; }
    public bool ShowKeyboardHints { get; set; } = true;
    public bool AutoProbeOnStartup { get; set; } = true;
    public List<SavedConsoleEntry> SavedConsoles { get; set; } = [];
    public List<string> FavoriteKeys { get; set; } = [];
}

public sealed class SendHistoryEntry
{
    public string Timestamp { get; set; } = string.Empty;
    public string ConsoleHost { get; set; } = string.Empty;
    public string Transport { get; set; } = string.Empty;
    public int LatencyMs { get; set; }
    public bool Ok { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconKey { get; set; } = "default";
    public string IconUri { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public bool IsInteractive { get; set; }
    public string InteractiveIconType { get; set; } = string.Empty;
    public bool IsNativeTrophy { get; set; }
    public string TrophyGrade { get; set; } = string.Empty;
    public bool IsNativeTemplate { get; set; }
    public string NativeTemplate { get; set; } = string.Empty;
    public string NativeIcon { get; set; } = string.Empty;
    public int IndicatorValue { get; set; } = 75;
    public string DeviceType { get; set; } = string.Empty;
    public string BatteryState { get; set; } = string.Empty;
    public string ChannelType { get; set; } = string.Empty;
    public string SoundEffect { get; set; } = string.Empty;
    public string ExtraMessage { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string ActionUrl { get; set; } = string.Empty;
}

public static class SettingsStore
{
    private static readonly Lock FileLock = new();

    public static string DataDir
    {
        get
        {
            string? overrideDir = Environment.GetEnvironmentVariable("PS5DEBUGTOAST_CONFIG_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir))
            {
                return overrideDir.Trim();
            }
            if (!OperatingSystem.IsWindows())
            {
                string? xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                if (!string.IsNullOrWhiteSpace(xdg))
                {
                    return Path.Combine(xdg.Trim(), "ps5debugtoast");
                }
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrWhiteSpace(home))
                {
                    return Path.Combine(home, ".config", "ps5debugtoast");
                }
            }
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PS5DebugToast");
        }
    }

    public static string SettingsPath => Path.Combine(DataDir, "settings.json");
    public static string CustomPresetsPath => Path.Combine(DataDir, "custom_presets.json");
    public static string CustomSequencesPath => Path.Combine(DataDir, "custom_sequences.json");
    public static string HistoryPath => Path.Combine(DataDir, "send_history.json");

    private static void WriteAtomic(string targetPath, string content)
    {
        lock (FileLock)
        {
            string? dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string tmp = $"{targetPath}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes);
                    fs.Flush(flushToDisk: true);
                }
                File.Move(tmp, targetPath, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }
    }

    private static string? ReadIfSmall(string path, int maxBytes)
    {
        lock (FileLock)
        {
            if (!File.Exists(path))
            {
                return null;
            }
            var fi = new FileInfo(path);
            if (fi.Length > maxBytes)
            {
                return null;
            }
            return File.ReadAllText(path, Encoding.UTF8);
        }
    }

    public static AppSettings LoadSettings(string? explicitPath = null)
    {
        var fallback = new AppSettings();
        try
        {
            string targetPath = explicitPath ?? SettingsPath;
            bool isSeededFromBaseDir = false;
            if (explicitPath == null && !File.Exists(targetPath))
            {
                string seed = Path.Combine(AppContext.BaseDirectory, "settings.json");
                if (File.Exists(seed))
                {
                    targetPath = seed;
                    isSeededFromBaseDir = true;
                }
            }

            string? json = ReadIfSmall(targetPath, 256 * 1024);
            if (string.IsNullOrWhiteSpace(json))
            {
                return fallback;
            }

            AppSettings? parsed = JsonSerializer.Deserialize(json, CoreJsonContext.Pretty.AppSettings);
            if (parsed == null)
            {
                return fallback;
            }

            if (SecurityGuard.ValidateConsoleHost(parsed.SelectedConsoleHost, out string cleanHost, out _))
            {
                fallback.SelectedConsoleHost = cleanHost;
            }
            fallback.SelectedConsoleName = SecurityGuard.SanitizeText(parsed.SelectedConsoleName, 64);

            string mode = (parsed.TransportMode ?? "auto").ToLowerInvariant();
            fallback.TransportMode = mode is "auto" or "daemon" or "tcp_notify" or "elfldr" or "ps5upload"
                ? (mode == "tcp_notify" ? "daemon" : mode)
                : "auto";

            if (parsed.ElfLoaderPort is >= 1 and <= 65535) fallback.ElfLoaderPort = parsed.ElfLoaderPort;
            if (parsed.TcpNotifyPort is >= 1 and <= 65535) fallback.TcpNotifyPort = parsed.TcpNotifyPort;

            // Untrusted seed beside EXE must NEVER silently enable LAN engine redirects
            fallback.AllowLanEngine = !isSeededFromBaseDir && parsed.AllowLanEngine;
            if (SecurityGuard.ValidateEngineUrl(parsed.EngineUrl, fallback.AllowLanEngine, out string normEngine, out _))
            {
                fallback.EngineUrl = normEngine;
            }
            fallback.ClickToSend = parsed.ClickToSend;
            fallback.UseNativeTrophyForPresets = parsed.UseNativeTrophyForPresets;
            fallback.Language = AppLocalization.NormalizeLanguage(parsed.Language);
            string theme = (parsed.ThemeMode ?? "dark").Trim().ToLowerInvariant();
            fallback.ThemeMode = theme is "dark" or "light" or "system" ? theme : "dark";
            fallback.ReduceMotion = parsed.ReduceMotion;
            fallback.TextScalePercent = parsed.TextScalePercent switch
            {
                >= 123 => 130,
                >= 108 => 115,
                _ => 100
            };
            fallback.HighContrastFocus = parsed.HighContrastFocus;
            fallback.ShowKeyboardHints = parsed.ShowKeyboardHints;
            fallback.AutoProbeOnStartup = parsed.AutoProbeOnStartup;

            if (parsed.SavedConsoles != null)
            {
                foreach (SavedConsoleEntry? sc in parsed.SavedConsoles.Take(32))
                {
                    if (sc == null) continue;
                    if (SecurityGuard.ValidateConsoleHost(sc.Host, out string ch, out _))
                    {
                        fallback.SavedConsoles.Add(new SavedConsoleEntry
                        {
                            Host = ch,
                            Name = SecurityGuard.SanitizeText(sc.Name, 64),
                            Source = SecurityGuard.SanitizeText(sc.Source, 32),
                            PowerState = SecurityGuard.SanitizeText(sc.PowerState, 24),
                            SystemVersion = SecurityGuard.SanitizeText(sc.SystemVersion, 24)
                        });
                    }
                }
            }

            if (parsed.FavoriteKeys != null)
            {
                foreach (string? fk in parsed.FavoriteKeys)
                {
                    if (fallback.FavoriteKeys.Count >= SecurityGuard.MaxFavoriteKeys) break;
                    string t = fk?.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(t) && t.Length <= SecurityGuard.MaxFavoriteKeyLength && !fallback.FavoriteKeys.Contains(t))
                    {
                        fallback.FavoriteKeys.Add(t);
                    }
                }
            }
        }
        catch
        {
            // Keep defaults on malformed settings.
        }
        return fallback;
    }

    public static void SaveSettings(AppSettings settings, string? explicitPath = null)
    {
        try
        {
            WriteAtomic(explicitPath ?? SettingsPath, JsonSerializer.Serialize(settings, CoreJsonContext.Pretty.AppSettings));
        }
        catch
        {
            // Best-effort persistence.
        }
    }

    public static List<PresetItem> LoadCustomPresets(string? path = null)
    {
        var result = new List<PresetItem>();
        try
        {
            string? json = ReadIfSmall(path ?? CustomPresetsPath, SecurityGuard.MaxCustomPresetFileBytes);
            if (string.IsNullOrWhiteSpace(json))
            {
                return result;
            }

            List<PresetDto>? dtos = JsonSerializer.Deserialize(json, CoreJsonContext.Pretty.ListPresetDto);
            if (dtos == null)
            {
                return result;
            }

            foreach (PresetDto? d in dtos)
            {
                if (result.Count >= SecurityGuard.MaxCustomPresets) break;
                if (d == null) continue;
                string title = SecurityGuard.SanitizeText(d.Title, SecurityGuard.MaxTitleLength);
                if (string.IsNullOrEmpty(title)) continue;
                string sub = SecurityGuard.SanitizeText(d.Subtitle, SecurityGuard.MaxSubtitleLength);
                if (!SecurityGuard.ValidateIconUri(d.Icon, out string cleanUri, out _))
                {
                    cleanUri = string.Empty;
                }
                string iconKey = string.IsNullOrEmpty(d.IconKey)
                    ? PresetCatalog.FindIconByUri(cleanUri).Key
                    : PresetCatalog.FindIconByKey(d.IconKey).Key;
                result.Add(new PresetItem(PresetCatalog.CatCustom, title, sub, iconKey, cleanUri, true));
            }
        }
        catch
        {
            // Ignore malformed custom presets.
        }
        return result;
    }

    public static void SaveCustomPresets(IEnumerable<PresetItem> items, string? path = null)
    {
        var dtos = items
            .Where(i => i.IsCustom)
            .Take(SecurityGuard.MaxCustomPresets)
            .Select(i =>
            {
                SecurityGuard.ValidateIconUri(i.IconUri, out string cleanUri, out _);
                return new PresetDto
                {
                    Title = SecurityGuard.SanitizeText(i.Title, SecurityGuard.MaxTitleLength),
                    Subtitle = SecurityGuard.SanitizeText(i.Subtitle, SecurityGuard.MaxSubtitleLength),
                    IconKey = PresetCatalog.FindIconByKey(i.IconKey).Key,
                    Icon = cleanUri,
                    Category = PresetCatalog.CatCustom
                };
            })
            .ToList();

        WriteAtomic(path ?? CustomPresetsPath, JsonSerializer.Serialize(dtos, CoreJsonContext.Pretty.ListPresetDto));
    }

    public static List<SequencePreset> LoadCustomSequences(string? path = null)
    {
        var result = new List<SequencePreset>();
        try
        {
            string? json = ReadIfSmall(path ?? CustomSequencesPath, SecurityGuard.MaxCustomPresetFileBytes);
            if (string.IsNullOrWhiteSpace(json))
            {
                return result;
            }

            List<SequenceDto>? dtos = JsonSerializer.Deserialize(json, CoreJsonContext.Pretty.ListSequenceDto);
            if (dtos == null)
            {
                return result;
            }

            foreach (SequenceDto? d in dtos)
            {
                if (result.Count >= SecurityGuard.MaxCustomSequences) break;
                if (d == null) continue;
                string name = SecurityGuard.SanitizeText(d.Name, 80);
                if (string.IsNullOrEmpty(name)) continue;
                decimal delay = Math.Clamp(d.DelaySeconds, PresetCatalog.MinSequenceDelaySeconds, PresetCatalog.MaxSequenceDelaySeconds);
                string script = SecurityGuard.SanitizeScriptText(d.Script, 32768);
                result.Add(new SequencePreset(name, delay, script, d.Loop, true));
            }
        }
        catch
        {
            // Ignore malformed sequences.
        }
        return result;
    }

    public static void SaveCustomSequences(IEnumerable<SequencePreset> items, string? path = null)
    {
        var dtos = items
            .Where(i => i.IsCustom)
            .Take(SecurityGuard.MaxCustomSequences)
            .Select(i => new SequenceDto
            {
                Name = SecurityGuard.SanitizeText(i.Name, 80),
                DelaySeconds = Math.Clamp(i.DelaySeconds, PresetCatalog.MinSequenceDelaySeconds, PresetCatalog.MaxSequenceDelaySeconds),
                Loop = i.Loop,
                Script = SecurityGuard.SanitizeScriptText(i.Script, 32768)
            })
            .ToList();

        WriteAtomic(path ?? CustomSequencesPath, JsonSerializer.Serialize(dtos, CoreJsonContext.Pretty.ListSequenceDto));
    }

    public static List<SendHistoryEntry> LoadHistory(string? path = null)
    {
        var result = new List<SendHistoryEntry>();
        try
        {
            string? json = ReadIfSmall(path ?? HistoryPath, 256 * 1024);
            if (string.IsNullOrWhiteSpace(json))
            {
                return result;
            }

            List<SendHistoryEntry>? items = JsonSerializer.Deserialize(json, CoreJsonContext.Pretty.ListSendHistoryEntry);
            if (items == null)
            {
                return result;
            }

            foreach (SendHistoryEntry? h in items)
            {
                if (result.Count >= SecurityGuard.MaxHistoryEntries) break;
                if (h == null) continue;
                string title = SecurityGuard.SanitizeText(h.Title, SecurityGuard.MaxTitleLength);
                if (string.IsNullOrEmpty(title)) continue;

                SecurityGuard.ValidateConsoleHost(h.ConsoleHost, out string cleanHost, out _);
                SecurityGuard.ValidateIconUri(h.IconUri, out string cleanIcon, out _);
                SecurityGuard.ValidateActionUrl(h.ActionUrl, out string cleanAction, out _);

                result.Add(new SendHistoryEntry
                {
                    Timestamp = SecurityGuard.SanitizeText(h.Timestamp, 32),
                    ConsoleHost = cleanHost,
                    Transport = SecurityGuard.SanitizeText(h.Transport, 40),
                    LatencyMs = Math.Clamp(h.LatencyMs, 0, 600_000),
                    Ok = h.Ok,
                    Title = title,
                    Subtitle = SecurityGuard.SanitizeText(h.Subtitle, SecurityGuard.MaxSubtitleLength),
                    IconKey = PresetCatalog.FindIconByKey(h.IconKey).Key,
                    IconUri = cleanIcon,
                    Detail = SecurityGuard.SanitizeText(h.Detail, 200),
                    IsInteractive = h.IsInteractive,
                    InteractiveIconType = h.IsInteractive
                        ? (string.Equals(h.InteractiveIconType, "Url", StringComparison.OrdinalIgnoreCase) ? "Url" : "Predefined")
                        : string.Empty,
                    IsNativeTrophy = h.IsNativeTrophy,
                    TrophyGrade = h.IsNativeTrophy ? SecurityGuard.NormalizeTrophyGrade(h.TrophyGrade) : string.Empty,
                    IsNativeTemplate = h.IsNativeTemplate,
                    NativeTemplate = h.IsNativeTemplate ? SecurityGuard.NormalizeNativeTemplate(h.NativeTemplate) : string.Empty,
                    NativeIcon = h.IsNativeTemplate ? SecurityGuard.SanitizeText(h.NativeIcon, 64) : string.Empty,
                    IndicatorValue = Math.Clamp(h.IndicatorValue, 0, 100),
                    DeviceType = h.IsNativeTemplate ? (string.Equals(h.DeviceType, "psmove", StringComparison.OrdinalIgnoreCase) ? "psmove" : "game") : string.Empty,
                    BatteryState = h.IsNativeTemplate && (h.BatteryState is "low" or "empty") ? h.BatteryState : string.Empty,
                    ChannelType = string.IsNullOrWhiteSpace(h.ChannelType) ? string.Empty : SecurityGuard.NormalizeChannelType(h.ChannelType),
                    SoundEffect = string.IsNullOrWhiteSpace(h.SoundEffect) ? string.Empty : SecurityGuard.NormalizeSoundEffect(h.SoundEffect),
                    ExtraMessage = h.IsNativeTemplate ? SecurityGuard.SanitizeText(h.ExtraMessage, SecurityGuard.MaxSubtitleLength) : string.Empty,
                    ActionName = SecurityGuard.SanitizeText(h.ActionName, SecurityGuard.MaxActionNameLength),
                    ActionUrl = cleanAction
                });
            }
        }
        catch
        {
            // Ignore malformed history.
        }
        return result;
    }

    public static void SaveHistory(IEnumerable<SendHistoryEntry> items, string? path = null)
    {
        try
        {
            List<SendHistoryEntry> capped = items.Take(SecurityGuard.MaxHistoryEntries).ToList();
            WriteAtomic(path ?? HistoryPath, JsonSerializer.Serialize(capped, CoreJsonContext.Pretty.ListSendHistoryEntry));
        }
        catch
        {
            // Best-effort persistence.
        }
    }
}
