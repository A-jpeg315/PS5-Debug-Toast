using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace PS5DebugToast
{
    internal sealed class SavedConsoleEntry
    {
        public string Host;
        public string Name;
        public string Source;
        public string PowerState;
        public string SystemVersion;

        public SavedConsoleEntry()
        {
            Host = "";
            Name = "";
            Source = "manual";
            PowerState = "";
            SystemVersion = "";
        }

        public SavedConsoleEntry(string host, string name, string source)
        {
            Host = host ?? "";
            Name = name ?? "";
            Source = source ?? "manual";
            PowerState = "";
            SystemVersion = "";
        }

        public string DisplayText
        {
            get
            {
                if (!string.IsNullOrEmpty(Name) && !string.Equals(Name, Host, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Format("{0} ({1})", Name, Host);
                }
                return Host;
            }
        }
    }

    internal sealed class AppSettings
    {
        public string SelectedConsoleHost;
        public string SelectedConsoleName;
        public string TransportMode;
        public int ElfLoaderPort;
        public int TcpNotifyPort;
        public string EngineUrl;
        public bool AllowLanEngine;
        public bool ClickToSend;
        public List<SavedConsoleEntry> SavedConsoles;
        public List<string> FavoriteKeys;

        public AppSettings()
        {
            SelectedConsoleHost = "";
            SelectedConsoleName = "";
            TransportMode = "auto";
            ElfLoaderPort = 9021;
            TcpNotifyPort = 6969;
            EngineUrl = "http://127.0.0.1:19113";
            AllowLanEngine = false;
            ClickToSend = true;
            SavedConsoles = new List<SavedConsoleEntry>();
            FavoriteKeys = new List<string>();
        }
    }

    internal sealed class SendHistoryEntry
    {
        public string Timestamp;
        public string ConsoleHost;
        public string Transport;
        public int LatencyMs;
        public bool Ok;
        public string Title;
        public string Subtitle;
        public string IconKey;
        public string IconUri;
        public string Detail;
    }

    internal static class SettingsStore
    {
        private static readonly object FileLock = new object();

        public static string BaseDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(BaseDir, "settings.json"); }
        }

        public static string CustomPresetsPath
        {
            get { return Path.Combine(BaseDir, "custom_presets.json"); }
        }

        public static string CustomSequencesPath
        {
            get { return Path.Combine(BaseDir, "custom_sequences.json"); }
        }

        public static string HistoryPath
        {
            get { return Path.Combine(BaseDir, "send_history.json"); }
        }

        private static void WriteAtomic(string targetPath, string content)
        {
            lock (FileLock)
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string tmp = targetPath + ".tmp";
                File.WriteAllText(tmp, content, new UTF8Encoding(false));
                if (File.Exists(targetPath))
                {
                    File.Replace(tmp, targetPath, null);
                }
                else
                {
                    File.Move(tmp, targetPath);
                }
            }
        }

        private static string ReadIfSmall(string path, int maxBytes)
        {
            lock (FileLock)
            {
                if (!File.Exists(path))
                {
                    return null;
                }
                FileInfo fi = new FileInfo(path);
                if (fi.Length > maxBytes)
                {
                    return null;
                }
                return File.ReadAllText(path, Encoding.UTF8);
            }
        }

        public static AppSettings LoadSettings()
        {
            AppSettings settings = new AppSettings();
            string json = null;
            try
            {
                json = ReadIfSmall(SettingsPath, 256 * 1024);
            }
            catch
            {
                return settings;
            }
            if (string.IsNullOrEmpty(json))
            {
                return settings;
            }

            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> d = serializer.Deserialize<Dictionary<string, object>>(json);
                if (d == null)
                {
                    return settings;
                }

                string host = GetStr(d, "selectedConsoleHost", settings.SelectedConsoleHost);
                string cleanHost;
                string err;
                if (SecurityGuard.ValidateConsoleHost(host, out cleanHost, out err))
                {
                    settings.SelectedConsoleHost = cleanHost;
                }
                settings.SelectedConsoleName = SecurityGuard.SanitizeText(GetStr(d, "selectedConsoleName", ""), 64);

                string mode = GetStr(d, "transportMode", "auto").ToLowerInvariant();
                if (mode == "auto" || mode == "elfldr" || mode == "tcp_notify" || mode == "ps5upload")
                {
                    settings.TransportMode = mode;
                }

                int elfPort = GetInt(d, "elfLoaderPort", 9021);
                if (elfPort >= 1 && elfPort <= 65535)
                {
                    settings.ElfLoaderPort = elfPort;
                }
                int tcpPort = GetInt(d, "tcpNotifyPort", 6969);
                if (tcpPort >= 1 && tcpPort <= 65535)
                {
                    settings.TcpNotifyPort = tcpPort;
                }

                settings.AllowLanEngine = GetBool(d, "allowLanEngine", false);
                string rawEngine = GetStr(d, "engineUrl", settings.EngineUrl);
                string normEngine;
                if (SecurityGuard.ValidateEngineUrl(rawEngine, settings.AllowLanEngine, out normEngine, out err))
                {
                    settings.EngineUrl = normEngine;
                }
                settings.ClickToSend = GetBool(d, "clickToSend", true);

                if (d.ContainsKey("savedConsoles") && d["savedConsoles"] is ArrayList)
                {
                    ArrayList arr = (ArrayList)d["savedConsoles"];
                    foreach (object item in arr)
                    {
                        Dictionary<string, object> cd = item as Dictionary<string, object>;
                        if (cd == null)
                        {
                            continue;
                        }
                        string chost;
                        if (!SecurityGuard.ValidateConsoleHost(GetStr(cd, "host", ""), out chost, out err))
                        {
                            continue;
                        }
                        SavedConsoleEntry entry = new SavedConsoleEntry(
                            chost,
                            SecurityGuard.SanitizeText(GetStr(cd, "name", ""), 64),
                            SecurityGuard.SanitizeText(GetStr(cd, "source", "manual"), 32));
                        entry.PowerState = SecurityGuard.SanitizeText(GetStr(cd, "powerState", ""), 24);
                        entry.SystemVersion = SecurityGuard.SanitizeText(GetStr(cd, "systemVersion", ""), 24);
                        settings.SavedConsoles.Add(entry);
                    }
                }

                if (d.ContainsKey("favoriteKeys") && d["favoriteKeys"] is ArrayList)
                {
                    ArrayList arr = (ArrayList)d["favoriteKeys"];
                    foreach (object item in arr)
                    {
                        string fk = item != null ? Convert.ToString(item).Trim() : "";
                        if (!string.IsNullOrEmpty(fk) && fk.Length <= 200 && !settings.FavoriteKeys.Contains(fk))
                        {
                            settings.FavoriteKeys.Add(fk);
                        }
                    }
                }
            }
            catch
            {
                // Keep defaults on malformed settings file.
            }
            return settings;
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (settings == null)
            {
                return;
            }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["selectedConsoleHost"] = settings.SelectedConsoleHost ?? "";
            d["selectedConsoleName"] = settings.SelectedConsoleName ?? "";
            d["transportMode"] = settings.TransportMode ?? "auto";
            d["elfLoaderPort"] = settings.ElfLoaderPort;
            d["tcpNotifyPort"] = settings.TcpNotifyPort;
            d["engineUrl"] = settings.EngineUrl ?? "http://127.0.0.1:19113";
            d["allowLanEngine"] = settings.AllowLanEngine;
            d["clickToSend"] = settings.ClickToSend;

            List<Dictionary<string, object>> savedList = new List<Dictionary<string, object>>();
            if (settings.SavedConsoles != null)
            {
                for (int i = 0; i < settings.SavedConsoles.Count && i < 32; i++)
                {
                    SavedConsoleEntry sc = settings.SavedConsoles[i];
                    Dictionary<string, object> cd = new Dictionary<string, object>();
                    cd["host"] = sc.Host ?? "";
                    cd["name"] = sc.Name ?? "";
                    cd["source"] = sc.Source ?? "manual";
                    cd["powerState"] = sc.PowerState ?? "";
                    cd["systemVersion"] = sc.SystemVersion ?? "";
                    savedList.Add(cd);
                }
            }
            d["savedConsoles"] = savedList;
            d["favoriteKeys"] = settings.FavoriteKeys ?? new List<string>();

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            WriteAtomic(SettingsPath, serializer.Serialize(d));
        }

        public static List<PresetItem> LoadCustomPresets()
        {
            return LoadCustomPresetsFromPath(CustomPresetsPath);
        }

        public static List<PresetItem> LoadCustomPresetsFromPath(string path)
        {
            List<PresetItem> result = new List<PresetItem>();
            try
            {
                string json = ReadIfSmall(path, SecurityGuard.MaxCustomPresetFileBytes);
                if (string.IsNullOrEmpty(json))
                {
                    return result;
                }
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = SecurityGuard.MaxCustomPresetFileBytes;
                ArrayList items = serializer.Deserialize<ArrayList>(json);
                if (items == null)
                {
                    return result;
                }
                foreach (object item in items)
                {
                    if (result.Count >= SecurityGuard.MaxCustomPresets)
                    {
                        break;
                    }
                    Dictionary<string, object> d = item as Dictionary<string, object>;
                    if (d == null)
                    {
                        continue;
                    }
                    string rawTitle = GetStr(d, "title", "");
                    string rawSub = GetStr(d, "subtitle", "");
                    string rawIconUri = GetStr(d, "icon", "");
                    string rawIconKey = GetStr(d, "iconKey", "");

                    string title = SecurityGuard.SanitizeText(rawTitle, SecurityGuard.MaxTitleLength);
                    string subtitle = SecurityGuard.SanitizeText(rawSub, SecurityGuard.MaxSubtitleLength);
                    string iconUri;
                    string iconErr;
                    if (!SecurityGuard.ValidateIconUri(rawIconUri, out iconUri, out iconErr))
                    {
                        iconUri = "";
                    }
                    string iconKey = string.IsNullOrEmpty(rawIconKey)
                        ? PresetCatalog.FindIconByUri(iconUri).Key
                        : PresetCatalog.FindIconByKey(rawIconKey).Key;

                    if (!string.IsNullOrEmpty(title))
                    {
                        result.Add(new PresetItem(PresetCatalog.CatCustom, title, subtitle, iconKey, iconUri, true));
                    }
                }
            }
            catch
            {
                // Ignore corrupt custom presets file.
            }
            return result;
        }

        public static void SaveCustomPresets(List<PresetItem> items)
        {
            SaveCustomPresetsToPath(CustomPresetsPath, items);
        }

        public static void SaveCustomPresetsToPath(string path, List<PresetItem> items)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (items != null)
            {
                for (int i = 0; i < items.Count && list.Count < SecurityGuard.MaxCustomPresets; i++)
                {
                    if (!items[i].IsCustom)
                    {
                        continue;
                    }
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["title"] = SecurityGuard.SanitizeText(items[i].Title, SecurityGuard.MaxTitleLength);
                    d["subtitle"] = SecurityGuard.SanitizeText(items[i].Subtitle, SecurityGuard.MaxSubtitleLength);
                    d["iconKey"] = items[i].IconKey ?? "default";
                    d["icon"] = items[i].IconUri ?? "";
                    d["category"] = PresetCatalog.CatCustom;
                    list.Add(d);
                }
            }
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            WriteAtomic(path, serializer.Serialize(list));
        }

        public static List<SequencePreset> LoadCustomSequences()
        {
            List<SequencePreset> result = new List<SequencePreset>();
            try
            {
                string json = ReadIfSmall(CustomSequencesPath, SecurityGuard.MaxCustomPresetFileBytes);
                if (string.IsNullOrEmpty(json))
                {
                    return result;
                }
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = SecurityGuard.MaxCustomPresetFileBytes;
                ArrayList items = serializer.Deserialize<ArrayList>(json);
                if (items == null)
                {
                    return result;
                }
                foreach (object item in items)
                {
                    if (result.Count >= SecurityGuard.MaxCustomSequences)
                    {
                        break;
                    }
                    Dictionary<string, object> d = item as Dictionary<string, object>;
                    if (d == null)
                    {
                        continue;
                    }
                    string name = SecurityGuard.SanitizeText(GetStr(d, "name", ""), 80);
                    string script = SecurityGuard.SanitizeScriptText(GetStr(d, "script", ""), 32768);
                    decimal delay = GetDecimal(d, "delaySeconds", 2.5m);
                    if (delay < 0.5m) { delay = 0.5m; }
                    if (delay > 60.0m) { delay = 60.0m; }
                    bool loop = GetBool(d, "loop", false);
                    if (!string.IsNullOrEmpty(name))
                    {
                        result.Add(new SequencePreset(name, delay, script, loop, true));
                    }
                }
            }
            catch
            {
                // Ignore corrupt custom sequences file.
            }
            return result;
        }

        public static void SaveCustomSequences(List<SequencePreset> items)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (items != null)
            {
                for (int i = 0; i < items.Count && list.Count < SecurityGuard.MaxCustomSequences; i++)
                {
                    if (!items[i].IsCustom)
                    {
                        continue;
                    }
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["name"] = SecurityGuard.SanitizeText(items[i].Name, 80);
                    d["delaySeconds"] = items[i].DelaySeconds;
                    d["loop"] = items[i].Loop;
                    d["script"] = SecurityGuard.SanitizeScriptText(items[i].Script, 32768);
                    list.Add(d);
                }
            }
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            WriteAtomic(CustomSequencesPath, serializer.Serialize(list));
        }

        public static List<SendHistoryEntry> LoadHistory()
        {
            List<SendHistoryEntry> result = new List<SendHistoryEntry>();
            try
            {
                string json = ReadIfSmall(HistoryPath, 256 * 1024);
                if (string.IsNullOrEmpty(json))
                {
                    return result;
                }
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                ArrayList items = serializer.Deserialize<ArrayList>(json);
                if (items == null)
                {
                    return result;
                }
                foreach (object item in items)
                {
                    if (result.Count >= SecurityGuard.MaxHistoryEntries)
                    {
                        break;
                    }
                    Dictionary<string, object> d = item as Dictionary<string, object>;
                    if (d == null)
                    {
                        continue;
                    }
                    SendHistoryEntry h = new SendHistoryEntry();
                    h.Timestamp = SecurityGuard.SanitizeText(GetStr(d, "timestamp", ""), 32);
                    h.ConsoleHost = SecurityGuard.SanitizeText(GetStr(d, "console", ""), 64);
                    h.Transport = SecurityGuard.SanitizeText(GetStr(d, "transport", ""), 32);
                    h.LatencyMs = GetInt(d, "latencyMs", 0);
                    h.Ok = GetBool(d, "ok", false);
                    h.Title = SecurityGuard.SanitizeText(GetStr(d, "title", ""), SecurityGuard.MaxTitleLength);
                    h.Subtitle = SecurityGuard.SanitizeText(GetStr(d, "subtitle", ""), SecurityGuard.MaxSubtitleLength);
                    h.IconKey = SecurityGuard.SanitizeText(GetStr(d, "iconKey", "default"), 32);
                    h.IconUri = SecurityGuard.SanitizeText(GetStr(d, "iconUri", ""), SecurityGuard.MaxIconUriLength);
                    h.Detail = SecurityGuard.SanitizeText(GetStr(d, "detail", ""), 200);
                    if (!string.IsNullOrEmpty(h.Title))
                    {
                        result.Add(h);
                    }
                }
            }
            catch
            {
                // Ignore corrupt history file.
            }
            return result;
        }

        public static void SaveHistory(List<SendHistoryEntry> items)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            if (items != null)
            {
                for (int i = 0; i < items.Count && list.Count < SecurityGuard.MaxHistoryEntries; i++)
                {
                    SendHistoryEntry h = items[i];
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["timestamp"] = h.Timestamp ?? "";
                    d["console"] = h.ConsoleHost ?? "";
                    d["transport"] = h.Transport ?? "";
                    d["latencyMs"] = h.LatencyMs;
                    d["ok"] = h.Ok;
                    d["title"] = h.Title ?? "";
                    d["subtitle"] = h.Subtitle ?? "";
                    d["iconKey"] = h.IconKey ?? "default";
                    d["iconUri"] = h.IconUri ?? "";
                    d["detail"] = h.Detail ?? "";
                    list.Add(d);
                }
            }
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            WriteAtomic(HistoryPath, serializer.Serialize(list));
        }

        private static string GetStr(Dictionary<string, object> d, string key, string fallback)
        {
            if (d.ContainsKey(key) && d[key] != null)
            {
                return Convert.ToString(d[key]);
            }
            return fallback;
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d.ContainsKey(key) && d[key] is bool)
            {
                return (bool)d[key];
            }
            return fallback;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            if (d.ContainsKey(key) && d[key] != null)
            {
                int v;
                if (int.TryParse(Convert.ToString(d[key]), out v))
                {
                    return v;
                }
            }
            return fallback;
        }

        private static decimal GetDecimal(Dictionary<string, object> d, string key, decimal fallback)
        {
            if (d.ContainsKey(key) && d[key] != null)
            {
                decimal v;
                if (decimal.TryParse(Convert.ToString(d[key]), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out v))
                {
                    return v;
                }
            }
            return fallback;
        }
    }
}
