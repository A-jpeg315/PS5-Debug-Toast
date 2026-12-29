using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace PS5DebugToast
{
    internal sealed class Ps5IconOption
    {
        public string Key;
        public string Label;
        public string ShortLabel;
        public string Uri;
        public string LucideName;
        public Color Accent;
        public bool IsCustomUri;

        public Ps5IconOption(string key, string label, string shortLabel, string uri, string lucideName, Color accent, bool isCustomUri)
        {
            Key = key;
            Label = label;
            ShortLabel = shortLabel;
            Uri = uri;
            LucideName = lucideName;
            Accent = accent;
            IsCustomUri = isCustomUri;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    internal sealed class SequenceStep
    {
        public string Title;
        public string Subtitle;
        public string IconKey;
        public string IconUri;
        public decimal DelaySecondsOverride; // 0 = use default delay
    }

    internal sealed class SequencePreset
    {
        public string Name;
        public decimal DelaySeconds;
        public string Script;
        public bool Loop;
        public bool IsCustom;

        public SequencePreset(string name, decimal delaySeconds, string script, bool loop, bool isCustom)
        {
            Name = name;
            DelaySeconds = delaySeconds;
            Script = script;
            Loop = loop;
            IsCustom = isCustom;
        }

        public override string ToString()
        {
            return IsCustom ? ("★ " + Name) : Name;
        }
    }

    internal sealed class PresetItem
    {
        public string Category;
        public string Title;
        public string Subtitle;
        public string IconKey;
        public string IconUri;
        public bool IsCustom;

        public PresetItem(string category, string title, string subtitle, string iconKey, string iconUri, bool isCustom)
        {
            Category = category;
            Title = title;
            Subtitle = subtitle;
            IconKey = iconKey ?? "default";
            IconUri = iconUri ?? "";
            IsCustom = isCustom;
        }

        public string UniqueKey
        {
            get
            {
                return string.Format("{0}|{1}|{2}", Category ?? "", Title ?? "", Subtitle ?? "");
            }
        }
    }

    internal static class PresetCatalog
    {
        public const string CatAll = "All";
        public const string CatFavorites = "Favorites";
        public const string CatFakeTrophies = "Fake Trophies";
        public const string CatFakeSystem = "Fake System";
        public const string CatKernelCrash = "Kernel & Crash";
        public const string CatHardwareFan = "Hardware & Fan";
        public const string CatCaptureLive = "Capture & Live";
        public const string CatSocialPsn = "Social & PSN";
        public const string CatGamingSaves = "Gaming & Saves";
        public const string CatCustom = "Custom";

        public static readonly string[] Categories = new string[]
        {
            CatAll,
            CatFavorites,
            CatFakeTrophies,
            CatFakeSystem,
            CatKernelCrash,
            CatHardwareFan,
            CatCaptureLive,
            CatSocialPsn,
            CatGamingSaves,
            CatCustom
        };

        public const string UriTrophy = "cxml://psnotification/tex_default_icon_trophy";
        public const string UriSystem = "cxml://psnotification/tex_icon_system";
        public const string UriBan = "cxml://psnotification/tex_icon_ban";
        public const string UriDownload = "cxml://psnotification/tex_default_icon_download";
        public const string UriFriend = "cxml://psnotification/tex_default_icon_friend";
        public const string UriMessage = "cxml://psnotification/tex_default_icon_message";
        public const string UriParty = "cxml://psnotification/tex_icon_party";
        public const string UriCloud = "cxml://psnotification/tex_default_icon_cloud_client";
        public const string UriCapture = "cxml://psnotification/tex_icon_capture";
        public const string UriRec = "cxml://psnotification/tex_icon_start_rec";
        public const string UriLive = "cxml://psnotification/tex_icon_live_start";
        public const string UriMic = "cxml://psnotification/tex_device_mic";
        public const string UriHeadset = "cxml://psnotification/tex_device_headset";
        public const string UriAlert = "cxml://psnotification/tex_default_icon_smaps";

        public static readonly Ps5IconOption[] IconOptions = new Ps5IconOption[]
        {
            new Ps5IconOption("default", "Default PS5 Notification", "Default", "", "bell", Theme.AccentBlueHover, false),
            new Ps5IconOption("trophy", "PS5 Trophy (Native)", "Trophy", UriTrophy, "trophy", Theme.TrophyGold, false),
            new Ps5IconOption("system", "System / PlayStation", "System", UriSystem, "cpu", Theme.AccentBlueHover, false),
            new Ps5IconOption("ban", "Ban / Error / Alert", "Ban", UriBan, "ban", Theme.StatusRed, false),
            new Ps5IconOption("download", "Download / Update", "Download", UriDownload, "download", Theme.StatusAmber, false),
            new Ps5IconOption("friend", "Friend Request", "Friend", UriFriend, "users", Color.FromArgb(0xA8, 0x55, 0xF7), false),
            new Ps5IconOption("message", "Message / Notice", "Message", UriMessage, "bell", Color.FromArgb(0x60, 0xA5, 0xFA), false),
            new Ps5IconOption("party", "Party Voice Chat", "Party", UriParty, "users", Color.FromArgb(0x81, 0x8C, 0xF8), false),
            new Ps5IconOption("cloud", "Cloud Save / Network", "Cloud", UriCloud, "cloud", Color.FromArgb(0x38, 0xBD, 0xF8), false),
            new Ps5IconOption("capture", "Screenshot / Capture", "Capture", UriCapture, "video", Color.FromArgb(0xEC, 0x48, 0x99), false),
            new Ps5IconOption("rec", "Recording Started", "Record", UriRec, "video", Theme.StatusRed, false),
            new Ps5IconOption("live", "Live Broadcast", "Live", UriLive, "video", Color.FromArgb(0xF4, 0x3F, 0x5E), false),
            new Ps5IconOption("mic", "Microphone", "Mic", UriMic, "mic", Theme.StatusAmber, false),
            new Ps5IconOption("headset", "Headset / Audio", "Headset", UriHeadset, "mic", Theme.StatusGreen, false),
            new Ps5IconOption("alert", "Announcement", "Alert", UriAlert, "shield-x", Theme.StatusAmber, false),
            new Ps5IconOption("custom", "Custom URI...", "Custom", "", "sparkles", Color.FromArgb(0x14, 0xB8, 0xA6), true)
        };

        public static Ps5IconOption FindIconByKey(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return IconOptions[0];
            }
            for (int i = 0; i < IconOptions.Length; i++)
            {
                if (string.Equals(IconOptions[i].Key, key.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return IconOptions[i];
                }
            }
            return IconOptions[0];
        }

        public static Ps5IconOption FindIconByUri(string uri)
        {
            if (string.IsNullOrEmpty(uri))
            {
                return IconOptions[0];
            }
            for (int i = 0; i < IconOptions.Length; i++)
            {
                if (!string.IsNullOrEmpty(IconOptions[i].Uri) &&
                    string.Equals(IconOptions[i].Uri, uri.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return IconOptions[i];
                }
            }
            return FindIconByKey("custom");
        }

        public static Color ResolveIconAccent(PresetItem item)
        {
            Ps5IconOption opt = FindIconByKey(item != null ? item.IconKey : "default");
            if (item != null && !string.Equals(item.IconKey, "default", StringComparison.OrdinalIgnoreCase))
            {
                return opt.Accent;
            }
            return Theme.CategoryColor(item != null ? item.Category : CatAll);
        }

        public static string ResolveIconLucide(PresetItem item)
        {
            Ps5IconOption opt = FindIconByKey(item != null ? item.IconKey : "default");
            if (item != null && !string.IsNullOrEmpty(opt.LucideName) && !string.Equals(item.IconKey, "default", StringComparison.OrdinalIgnoreCase))
            {
                return opt.LucideName;
            }
            return Theme.CategoryLucideIcon(item != null ? item.Category : CatAll);
        }

        // 56 curated built-in presets across 7 categories
        public static readonly PresetItem[] BuiltInPresets = new PresetItem[]
        {
            // Fake Trophies (10)
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Platinum - Touch Grass (Ultra Rare 0.01%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Bronze - Certified Skill Issue (99.9%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Silver - Died to the Tutorial Boss (12.1%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Gold - Blame the Controller (4.2%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Bronze - Skipped Every Cutscene (67.4%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Silver - Friendly Fire Enthusiast (8.8%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Gold - AFK for 3 Hours (1.9%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "You have earned a trophy!", "Platinum - Backseat Gamer Supreme (0.1%)", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "Trophy Sync Complete", "Updated global embarrassment leaderboard at {time}", "trophy", UriTrophy, false),
            new PresetItem(CatFakeTrophies, "Hidden Trophy Unlocked!", "Bronze - Checked the Wiki Twice (84.3%)", "trophy", UriTrophy, false),

            // Fake System (8)
            new PresetItem(CatFakeSystem, "System Software 15.00", "Mandatory update downloading... ({rand100}%)", "download", UriDownload, false),
            new PresetItem(CatFakeSystem, "System Software 15.00", "Restarting PS5 to install update in 10s...", "download", UriDownload, false),
            new PresetItem(CatFakeSystem, "Database Rebuild Required", "Corrupted sectors detected on internal SSD", "system", UriSystem, false),
            new PresetItem(CatFakeSystem, "Rest Mode Scheduled", "{console} entering Rest Mode in 30 seconds", "system", UriSystem, false),
            new PresetItem(CatFakeSystem, "Storage Full (0.0 MB free)", "Auto-deleting oldest capture to make space", "alert", UriAlert, false),
            new PresetItem(CatFakeSystem, "License Verification Failed", "Application will suspend in 15 seconds", "ban", UriBan, false),
            new PresetItem(CatFakeSystem, "System Integrity Check", "Unknown debug environment flagged (kstuff)", "system", UriSystem, false),
            new PresetItem(CatFakeSystem, "Clock Drift Detected", "System clock out of sync ({time})", "alert", UriAlert, false),

            // Kernel & Crash (9)
            new PresetItem(CatKernelCrash, "[KERNEL] Watchdog Warning", "Heap corruption detected at 0x0000DEAD", "system", UriSystem, false),
            new PresetItem(CatKernelCrash, "[KLOG] Unhandled Exception", "SIGSEGV in game main thread (ignored)", "ban", UriBan, false),
            new PresetItem(CatKernelCrash, "[DEBUG] kstuff-ng", "Syscall hook latency spike: 4,200 ms", "system", UriSystem, false),
            new PresetItem(CatKernelCrash, "[DEBUG] Memory Dump", "Writing 16 GB core dump to /user/temp...", "download", UriDownload, false),
            new PresetItem(CatKernelCrash, "[KERNEL] Hypervisor Alert", "Unauthorized fun detected in running PID", "ban", UriBan, false),
            new PresetItem(CatKernelCrash, "[GPU] TDR Recovery", "Driver reset completed (skipped 48 frames)", "system", UriSystem, false),
            new PresetItem(CatKernelCrash, "[PFS] Decrypt Mismatch", "Sector HMAC warning on virtual mount", "alert", UriAlert, false),
            new PresetItem(CatKernelCrash, "[DEBUG] Frame Pacer", "Locking output to cinematic {fps} FPS", "system", UriSystem, false),
            new PresetItem(CatKernelCrash, "[NET] Socket Leak Guard", "Dropped 142 suspicious packets on {ip}", "alert", UriAlert, false),

            // Hardware & Fan (7)
            new PresetItem(CatHardwareFan, "[KLOG] Thermal Alert", "APU temp 104 C - fan set to jet engine", "alert", UriAlert, false),
            new PresetItem(CatHardwareFan, "DualSense Battery Critical", "Controller will power off in 5 seconds", "alert", UriAlert, false),
            new PresetItem(CatHardwareFan, "[DEBUG] DualSense", "Left stick drift +14% injected", "system", UriSystem, false),
            new PresetItem(CatHardwareFan, "HDMI Signal Instability", "Switching resolution to 480p Interlaced", "alert", UriAlert, false),
            new PresetItem(CatHardwareFan, "SSD Health Warning", "NVMe wear level at 99% (backup recommended)", "alert", UriAlert, false),
            new PresetItem(CatHardwareFan, "Adaptive Triggers Locked", "Trigger resistance set to MAXIMUM (100%)", "system", UriSystem, false),
            new PresetItem(CatHardwareFan, "USB Drive Unsafe Eject", "External SSD disconnected during write", "ban", UriBan, false),

            // Capture & Live (7)
            new PresetItem(CatCaptureLive, "Live Broadcast Started", "Now streaming live to 412 viewers", "live", UriLive, false),
            new PresetItem(CatCaptureLive, "Screenshot Shared", "Posted recent fail to all friends", "capture", UriCapture, false),
            new PresetItem(CatCaptureLive, "Video Clip Uploaded", "Title: \"Worst Gameplay Ever (0-14)\"", "capture", UriCapture, false),
            new PresetItem(CatCaptureLive, "Microphone Unmuted", "Room audio is now live to Party & Stream", "mic", UriMic, false),
            new PresetItem(CatCaptureLive, "Voice Recording Started", "Saving DualSense mic clip to gallery", "rec", UriRec, false),
            new PresetItem(CatCaptureLive, "Live Chat Message", "xXProGamerXx: \"bro is actually throwing\"", "message", UriMessage, false),
            new PresetItem(CatCaptureLive, "Headset Audio Output", "Switched mic monitoring to 100% feedback", "headset", UriHeadset, false),

            // Social & PSN (8)
            new PresetItem(CatSocialPsn, "PSN Account Notice", "Signed in from another PS5 (Antarctica)", "friend", UriFriend, false),
            new PresetItem(CatSocialPsn, "Party Voice Chat", "Microphone unmuted - 14 players listening", "party", UriParty, false),
            new PresetItem(CatSocialPsn, "Remote Play Connected", "Unknown_User_99 took control of DualSense", "friend", UriFriend, false),
            new PresetItem(CatSocialPsn, "PlayStation Store", "Thank you for purchasing 100,000 V-Bucks ($799.99)", "message", UriMessage, false),
            new PresetItem(CatSocialPsn, "[KERNEL] Anti-Cheat Scan", "Suspicious gameplay detected in active title", "ban", UriBan, false),
            new PresetItem(CatSocialPsn, "Friend Request Received", "Sony_Security_Official wants to be friends", "friend", UriFriend, false),
            new PresetItem(CatSocialPsn, "PSN Suspension Notice", "Account flagged for excessive raging (7 days)", "ban", UriBan, false),
            new PresetItem(CatSocialPsn, "Share Screen Active", "3 friends are watching your gameplay live", "live", UriLive, false),

            // Gaming & Saves (7)
            new PresetItem(CatGamingSaves, "[DEBUG] Skill Issue", "Aim assist disabled due to low accuracy", "ban", UriBan, false),
            new PresetItem(CatGamingSaves, "Difficulty Adjusted", "Switched to Story Mode automatically", "system", UriSystem, false),
            new PresetItem(CatGamingSaves, "[DEBUG] Save Sync", "Backing up to 1998 Memory Card (8 MB)...", "cloud", UriCloud, false),
            new PresetItem(CatGamingSaves, "Game Hint Available", "Have you tried pressing the right button?", "message", UriMessage, false),
            new PresetItem(CatGamingSaves, "Cloud Save Conflict", "Local save overwritten by 2019 backup", "cloud", UriCloud, false),
            new PresetItem(CatGamingSaves, "New Game+ Reset", "Resetting character level to 1 in 15s...", "alert", UriAlert, false),
            new PresetItem(CatGamingSaves, "Ping Spike Alert", "Match latency jumped to 942 ms on {ip}", "cloud", UriCloud, false)
        };

        // 10 Built-in Timed Sequences (Title | Subtitle | IconKeyOrUri | OptionalDelaySec)
        public static readonly SequencePreset[] SequencePresets = new SequencePreset[]
        {
            new SequencePreset(
                "Fake Trophy Chain (Bronze -> Platinum)",
                2.5m,
                string.Join(Environment.NewLine, new string[]
                {
                    "You have earned a trophy! | Bronze - First Death (Common 99.9%) | trophy | 2.0",
                    "You have earned a trophy! | Silver - Missed Every Shot (18.4%) | trophy | 2.2",
                    "You have earned a trophy! | Gold - Blame the Controller (4.2%) | trophy | 2.5",
                    "You have earned a trophy! | Platinum - Touch Grass (Ultra Rare 0.01%) | trophy | 3.0"
                }),
                false, false),
            new SequencePreset(
                "Fake System Update 15.00",
                3.0m,
                string.Join(Environment.NewLine, new string[]
                {
                    "System Software 15.00 | Checking for mandatory update... | download | 2.5",
                    "System Software 15.00 | Downloading update file... (47%) | download | 2.5",
                    "System Software 15.00 | Preparing to install... (99%) | system | 3.0",
                    "[DEBUG] Just kidding! | Relax, nothing was updated :) | default | 2.0"
                }),
                false, false),
            new SequencePreset(
                "Kernel Panic Meltdown",
                2.5m,
                string.Join(Environment.NewLine, new string[]
                {
                    "[KERNEL] Watchdog Warning | Main thread heartbeat missed | system",
                    "[KERNEL] Fatal Error | Heap corruption detected at 0x0000DEAD | ban",
                    "[DEBUG] Memory Dump | Dumping 16 GB RAM to /user/temp... | download",
                    "[KERNEL] Panic Handler | Rebooting {console} in 3... 2... | ban | 3.5",
                    "[DEBUG] Psych! | Your PS5 is totally fine :) | default"
                }),
                false, false),
            new SequencePreset(
                "Thermal Jet Engine",
                2.5m,
                string.Join(Environment.NewLine, new string[]
                {
                    "[KLOG] Thermal Sensor | APU temp rising: 89 C | system",
                    "[KLOG] Thermal Alert | APU temp critical: 104 C | alert",
                    "[HARDWARE] Fan Control | Fan speed locked to 100% (JET MODE) | ban",
                    "[DEBUG] Flight Status | {console} cleared for takeoff! | default"
                }),
                false, false),
            new SequencePreset(
                "Fake Live Broadcast Panic",
                2.8m,
                string.Join(Environment.NewLine, new string[]
                {
                    "Live Broadcast Started | Streaming live to YouTube (18 viewers) | live",
                    "Microphone Unmuted | Room audio is live to all viewers | mic",
                    "Live Broadcast Update | Viewer count jumped to 412! | live",
                    "Live Chat Message | \"bro forgot to mute his mic lol\" | message",
                    "[DEBUG] Relax! | You are NOT streaming :) | default"
                }),
                false, false),
            new SequencePreset(
                "Sony Anti-Cheat Audit",
                3.0m,
                string.Join(Environment.NewLine, new string[]
                {
                    "[KERNEL] Anti-Cheat Scan | Suspicious gameplay detected | ban",
                    "[SCE_NET] Telemetry | Reviewing last 10 gameplay clips... | cloud",
                    "[DEBUG] Audit Result | False alarm: severe skill issue confirmed | system",
                    "You have earned a trophy! | Bronze - Cleared by Anti-Cheat (99.9%) | trophy"
                }),
                false, false),
            new SequencePreset(
                "PSN Account Takeover Prank",
                2.8m,
                string.Join(Environment.NewLine, new string[]
                {
                    "PSN Account Notice | Signed in from another PS5 (Antarctica) | friend",
                    "PlayStation Store | Purchased 100,000 V-Bucks ($799.99) | message",
                    "Remote Play Connected | Unknown_User_99 joined session | friend",
                    "PSN Security | Wait no, that was just a prank | default"
                }),
                false, false),
            new SequencePreset(
                "GPU & kstuff Stress Trace",
                2.5m,
                string.Join(Environment.NewLine, new string[]
                {
                    "[DEBUG] kstuff-ng | Syscall hook latency spike: 4,200 ms | system",
                    "[PFS] Decrypt Mismatch | Retrying sector HMAC verification | alert",
                    "[GPU] TDR Recovery | Driver reset completed (48 frames dropped) | ban",
                    "[DEBUG] Trace Complete | All systems nominal at {time} | cloud"
                }),
                false, false),
            new SequencePreset(
                "Dev Overlay Telemetry Ping",
                3.0m,
                string.Join(Environment.NewLine, new string[]
                {
                    "[TELEMETRY] {console} | Host IP: {ip} (Time: {time}) | system | 2.0",
                    "[TELEMETRY] Frame Pacer | Sampled {fps} FPS · Load {rand100}% | cloud | 2.5",
                    "[TELEMETRY] Health Check | All daemons responsive | headset | 2.0"
                }),
                false, false),
            new SequencePreset(
                "Memory Card 1998 Restore",
                2.6m,
                string.Join(Environment.NewLine, new string[]
                {
                    "Cloud Save Conflict | Local save differs from server copy | cloud",
                    "[DEBUG] Save Sync | Connecting to 1998 Memory Card (8 MB)... | download",
                    "Save Restored | Loaded backup from {date} | system",
                    "You have earned a trophy! | Silver - Back From the Past (5.5%) | trophy"
                }),
                false, false)
        };

        public static List<SequenceStep> ParseSequence(string text)
        {
            List<SequenceStep> steps = new List<SequenceStep>();
            if (string.IsNullOrEmpty(text))
            {
                return steps;
            }

            string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
                {
                    continue;
                }

                string[] parts = line.Split('|');
                SequenceStep step = new SequenceStep();
                step.Title = parts.Length >= 1 ? SecurityGuard.SanitizeText(parts[0], SecurityGuard.MaxTitleLength) : "";
                step.Subtitle = parts.Length >= 2 ? SecurityGuard.SanitizeText(parts[1], SecurityGuard.MaxSubtitleLength) : "";

                string rawIcon = parts.Length >= 3 ? SecurityGuard.SanitizeText(parts[2], SecurityGuard.MaxIconUriLength) : "default";
                if (rawIcon.StartsWith("cxml://", StringComparison.OrdinalIgnoreCase) ||
                    rawIcon.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    rawIcon.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    string cleanUri, err;
                    if (SecurityGuard.ValidateIconUri(rawIcon, out cleanUri, out err))
                    {
                        step.IconUri = cleanUri;
                        step.IconKey = FindIconByUri(cleanUri).Key;
                    }
                    else
                    {
                        step.IconUri = "";
                        step.IconKey = "default";
                    }
                }
                else
                {
                    Ps5IconOption opt = FindIconByKey(rawIcon.ToLowerInvariant());
                    step.IconKey = opt.Key;
                    step.IconUri = opt.Uri;
                }

                step.DelaySecondsOverride = 0m;
                if (parts.Length >= 4)
                {
                    string dStr = parts[3].Trim().TrimEnd('s', 'S');
                    decimal dVal;
                    if (decimal.TryParse(dStr, NumberStyles.Number, CultureInfo.InvariantCulture, out dVal) && dVal >= 0.5m && dVal <= 60.0m)
                    {
                        step.DelaySecondsOverride = dVal;
                    }
                }

                if (!string.IsNullOrEmpty(step.Title))
                {
                    steps.Add(step);
                }
            }
            return steps;
        }
    }
}
