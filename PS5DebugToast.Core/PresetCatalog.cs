using System.Globalization;

namespace PS5DebugToast.Core;

public sealed class Ps5IconOption
{
    public string Key { get; }
    public string Label { get; }
    public string ShortLabel { get; }
    public string Uri { get; }
    public string PredefinedName { get; }
    public string Glyph { get; }
    public string LucideKey { get; }
    public string AccentHex { get; }
    public bool IsCustomUri { get; }

    public Ps5IconOption(
        string key,
        string label,
        string shortLabel,
        string uri,
        string predefinedName,
        string glyph,
        string lucideKey,
        string accentHex,
        bool isCustomUri = false)
    {
        Key = key;
        Label = label;
        ShortLabel = shortLabel;
        Uri = uri;
        PredefinedName = predefinedName;
        Glyph = glyph;
        LucideKey = lucideKey;
        AccentHex = accentHex;
        IsCustomUri = isCustomUri;
    }

    public override string ToString() => Label;
}

public sealed class InteractivePreset
{
    public string Label { get; }
    public string ActionName { get; }
    public string ActionUrl { get; }
    public string PredefinedIcon { get; }
    public string Glyph { get; }
    public string IconKey { get; }

    public InteractivePreset(string label, string actionName, string actionUrl, string predefinedIcon, string glyph, string iconKey)
    {
        Label = label;
        ActionName = actionName;
        ActionUrl = actionUrl;
        PredefinedIcon = predefinedIcon;
        Glyph = glyph;
        IconKey = iconKey;
    }
}

public sealed class NativeSystemPreset
{
    public string Label { get; }
    public string Template { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public string Icon { get; }
    public string Channel { get; }
    public int Value { get; }
    public string Device { get; }
    public string Battery { get; }

    public NativeSystemPreset(
        string label,
        string template,
        string title,
        string subtitle,
        string icon,
        string channel = "SystemFeedback",
        int value = 75,
        string device = "game",
        string battery = "")
    {
        Label = label;
        Template = template;
        Title = title;
        Subtitle = subtitle;
        Icon = icon;
        Channel = channel;
        Value = value;
        Device = device;
        Battery = battery;
    }

    public override string ToString() => Label;
}

public sealed class NativePresetMapping
{
    public string Template { get; init; } = "custom_a";
    public string Icon { get; init; } = "system";
    public string Channel { get; init; } = "SystemFeedback";
    public int Value { get; init; } = 75;
    public string Device { get; init; } = "game";
    public string Battery { get; init; } = string.Empty;
}

public sealed class SequenceStep
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconKey { get; set; } = "default";
    public string IconUri { get; set; } = string.Empty;
    public decimal DelaySecondsOverride { get; set; }
}

public sealed class SequencePreset
{
    public string Name { get; set; }
    public decimal DelaySeconds { get; set; }
    public string Script { get; set; }
    public bool Loop { get; set; }
    public bool IsCustom { get; set; }

    public SequencePreset(string name, decimal delaySeconds, string script, bool loop, bool isCustom)
    {
        Name = name;
        DelaySeconds = delaySeconds;
        Script = script;
        Loop = loop;
        IsCustom = isCustom;
    }

    public string DisplayName => IsCustom ? $"{Name} (Custom)" : Name;
    public override string ToString() => DisplayName;
}

public sealed class PresetItem
{
    public string Category { get; set; }
    public string Title { get; set; }
    public string Subtitle { get; set; }
    public string IconKey { get; set; }
    public string IconUri { get; set; }
    public bool IsCustom { get; set; }

    public PresetItem(string category, string title, string subtitle, string iconKey, string iconUri, bool isCustom)
    {
        Category = category;
        Title = title;
        Subtitle = subtitle;
        IconKey = iconKey ?? "default";
        IconUri = iconUri ?? string.Empty;
        IsCustom = isCustom;
    }

    public string UniqueKey => $"{Category}|{Title}|{Subtitle}";
}

public static class PresetCatalog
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

    public const decimal MinSequenceDelaySeconds = 0.35m;
    public const decimal DefaultSequenceDelaySeconds = 2.5m;
    public const decimal MaxSequenceDelaySeconds = 60.0m;

    public static readonly string[] Categories =
    [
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
    ];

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

    // Dual iconography: Glyph = Segoe Fluent Icons (WinUI 3), LucideKey = vector StreamGeometry (Linux Avalonia)
    public static readonly Ps5IconOption[] IconOptions =
    [
        new("default",  "Default PS5 Notification", "Default",  string.Empty, "notification", "\uEA8F", "bell",     "#2E8BFF"),
        new("trophy",   "PS5 Trophy (Native)",      "Trophy",   UriTrophy,    "trophy",       "\uE734", "trophy",   "#FBBF24"),
        new("system",   "System / PlayStation",     "System",   UriSystem,    "system",       "\uE950", "cpu",      "#2E8BFF"),
        new("ban",      "Ban / Error / Alert",      "Ban",      UriBan,       "warning",      "\uE783", "ban",      "#EF4444"),
        new("download", "Download / Update",        "Download", UriDownload,  "download",     "\uE896", "download", "#F59E0B"),
        new("friend",   "Friend Request",           "Friend",   UriFriend,    "friend",       "\uE716", "users",    "#A855F7"),
        new("message",  "Message / Notice",         "Message",  UriMessage,   "message",      "\uE8BD", "bell",     "#60A5FA"),
        new("party",    "Party Voice Chat",         "Party",    UriParty,     "party",        "\uE902", "users",    "#818CF8"),
        new("cloud",    "Cloud Save / Network",     "Cloud",    UriCloud,     "cloud",        "\uE753", "cloud",    "#38BDF8"),
        new("capture",  "Screenshot / Capture",     "Capture",  UriCapture,   "capture",      "\uE722", "video",    "#EC4899"),
        new("rec",      "Recording Started",        "Record",   UriRec,       "recording",    "\uE714", "video",    "#EF4444"),
        new("live",     "Live Broadcast",           "Live",     UriLive,      "broadcast",    "\uE93E", "wifi",     "#F43F5E"),
        new("mic",      "Microphone",               "Mic",      UriMic,       "mic",          "\uE720", "mic",      "#F59E0B"),
        new("headset",  "Headset / Audio",          "Headset",  UriHeadset,   "headset",      "\uE7F6", "mic",      "#22C55E"),
        new("alert",    "Announcement",             "Alert",    UriAlert,     "warning",      "\uE7BA", "shield-x", "#F59E0B"),
        new("custom",   "Custom URI...",            "Custom",   string.Empty, "download",     "\uE945", "sparkles", "#14B8A6", true)
    ];

    public static readonly InteractivePreset[] InteractivePresets =
    [
        new("Debug Settings", "Open Debug Settings", "pssettings:play?function=debug_settings", "system", "\uE713", "cpu"),
        new("Network Settings", "Check Network", "pssettings:play?function=network", "system", "\uE774", "wifi"),
        new("Storage Manager", "Open Storage", "pssettings:play?function=storage", "download", "\uEDA2", "download"),
        new("Game Hub (Custom)", "Open Game Hub", "psgamehub:main?titleId=PPSA01234", "download", "\uE7FC", "gamepad-2"),
        new("Launch Title (Custom)", "Launch Game", "psgm:play?id=PPSA01234", "download", "\uE768", "play")
    ];

    public static readonly string[] ConfirmedPredefinedIcons =
    [
        "system", "messages", "people", "ps_user", "headset",
        "mic", "mic_mute_status", "sound_speaking",
        "sound_level_game_up_party_down", "sound_level_party_up_game_down",
        "download", "photo_storing_done", "share_play", "share_screen",
        "community", "family", "ps4", "trophies",
        "error_message_caution", "no_operation_allowed", "notification_off",
        "voice_command", "users_guide_helpful_info", "localasset_system_software_default"
    ];

    public static readonly NativeSystemPreset[] NativeSystemPresets =
    [
        new("PSN Message",          "message",        "Hey, hop on?",                  "xX_ProGamer_Xx",       "messages",             "Messages"),
        new("Friend Request",       "friend_request", "CoolFriend99",                  "Wants to become friends", "people",            "FriendRequest"),
        new("Friend Online",        "friend_online",  "Your friend just came online.", "BestMate_PS5",         "ps_user",              "WhenFriendsGoOnline"),
        new("Party Invite",         "party",          "Invited you to a party.",       "SquadLeader",          "headset",              "Party"),
        new("Volume 75%",           "volume",         "Volume",                        "",                     "sound_speaking",       "SystemFeedback", 75),
        new("Audio Mix 50/50",      "mix",            "Audio Balance",                 "",                     "sound_level_game_up_party_down", "SystemFeedback", 50),
        new("Mic Muted",            "icon_only",      "Mic Muted",                     "",                     "mic_mute_status",      "SystemFeedback"),
        new("Mic Active",           "icon_only",      "Mic Active",                    "",                     "mic",                  "SystemFeedback"),
        new("Headset Connected",    "custom_a",       "Wireless Headset connected",    "Pulse 3D Audio",       "headset",              "SystemFeedback"),
        new("DualSense Low Bat",    "device",         "Controller",                    "",                     "system",               "SystemFeedback", 15, "game", "low"),
        new("DualSense Empty",      "device",         "Controller",                    "",                     "system",               "SystemFeedback", 0,  "game", "empty"),
        new("Screenshot Saved",     "icon_only",      "Screenshot",                    "",                     "photo_storing_done",   "SystemFeedback"),
        new("Alerts Off",           "icon_only",      "Notifications Off",             "",                     "notification_off",     "SystemFeedback"),
        new("Action Blocked",       "icon_only",      "Blocked",                       "",                     "no_operation_allowed", "SystemFeedback")
    ];

    public static NativePresetMapping? TryMapPresetToNative(PresetItem item)
    {
        string text = $"{item.Title} {item.Subtitle}".ToLowerInvariant();
        if (item.IconKey == "message") return new NativePresetMapping { Template = "message", Icon = "messages", Channel = "Messages" };
        if (item.IconKey == "friend") return new NativePresetMapping { Template = "friend_request", Icon = "people", Channel = "FriendRequest" };
        if (item.IconKey == "party") return new NativePresetMapping { Template = "party", Icon = "headset", Channel = "Party" };
        if (item.IconKey == "mic")
        {
            return new NativePresetMapping
            {
                Template = "custom_a",
                Icon = text.Contains("mut") ? "mic_mute_status" : "mic",
                Channel = "SystemFeedback"
            };
        }
        if (item.IconKey == "headset") return new NativePresetMapping { Template = "custom_a", Icon = "headset", Channel = "SystemFeedback" };
        if (text.Contains("battery") || text.Contains("dualsense") || text.Contains("controller"))
        {
            return new NativePresetMapping
            {
                Template = "device",
                Icon = "system",
                Channel = "SystemFeedback",
                Device = "game",
                Battery = text.Contains("empty") || text.Contains("dead") ? "empty" : "low"
            };
        }
        if (item.IconKey == "capture") return new NativePresetMapping { Template = "custom_a", Icon = "photo_storing_done", Channel = "SystemFeedback" };
        if (item.IconKey == "ban") return new NativePresetMapping { Template = "custom_a", Icon = "error_message_caution", Channel = "SystemError" };
        if (item.IconKey == "download") return new NativePresetMapping { Template = "custom_a", Icon = "download", Channel = "Downloads" };
        if (item.IconKey == "system") return new NativePresetMapping { Template = "custom_a", Icon = "system", Channel = "SystemFeedback" };
        return null;
    }

    public static Ps5IconOption FindIconByKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return IconOptions[0];
        }
        string trimmed = key.Trim();
        return IconOptions.FirstOrDefault(o => string.Equals(o.Key, trimmed, StringComparison.OrdinalIgnoreCase))
            ?? IconOptions[0];
    }

    public static Ps5IconOption FindIconByUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return IconOptions[0];
        }
        string trimmed = uri.Trim();
        return IconOptions.FirstOrDefault(o =>
                   !string.IsNullOrEmpty(o.Uri) &&
                   string.Equals(o.Uri, trimmed, StringComparison.OrdinalIgnoreCase))
               ?? FindIconByKey("custom");
    }

    public static string CategoryGlyph(string category) => category switch
    {
        CatFavorites => "\uE734",
        CatFakeTrophies => "\uE735",
        CatFakeSystem => "\uE896",
        CatKernelCrash => "\uE756",
        CatHardwareFan => "\uE950",
        CatCaptureLive => "\uE714",
        CatSocialPsn => "\uE716",
        CatGamingSaves => "\uE7FC",
        CatCustom => "\uE945",
        _ => "\uEA8F"
    };

    public static string CategoryIconKey(string category) => category switch
    {
        CatFavorites => "star",
        CatFakeTrophies => "trophy",
        CatFakeSystem => "download",
        CatKernelCrash => "terminal",
        CatHardwareFan => "cpu",
        CatCaptureLive => "video",
        CatSocialPsn => "users",
        CatGamingSaves => "gamepad-2",
        CatCustom => "sparkles",
        _ => "bell"
    };

    public static string CategoryColorHex(string category) => category switch
    {
        CatFavorites => "#FBBF24",
        CatFakeTrophies => "#FBBF24",
        CatFakeSystem => "#F59E0B",
        CatKernelCrash => "#2E8BFF",
        CatHardwareFan => "#EF4444",
        CatCaptureLive => "#EC4899",
        CatSocialPsn => "#A855F7",
        CatGamingSaves => "#22C55E",
        CatCustom => "#14B8A6",
        _ => "#2E8BFF"
    };

    public static readonly PresetItem[] BuiltInPresets =
    [
        // Fake Trophies (10)
        new(CatFakeTrophies, "You have earned a trophy!", "Platinum - Touch Grass (Ultra Rare 0.01%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Bronze - Certified Skill Issue (99.9%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Silver - Died to the Tutorial Boss (12.1%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Gold - Blame the Controller (4.2%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Bronze - Skipped Every Cutscene (67.4%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Silver - Friendly Fire Enthusiast (8.8%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Gold - AFK for 3 Hours (1.9%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "You have earned a trophy!", "Platinum - Backseat Gamer Supreme (0.1%)", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "Trophy Sync Complete", "Updated global embarrassment leaderboard at {time}", "trophy", UriTrophy, false),
        new(CatFakeTrophies, "Hidden Trophy Unlocked!", "Bronze - Checked the Wiki Twice (84.3%)", "trophy", UriTrophy, false),

        // Fake System (8)
        new(CatFakeSystem, "System Software 15.00", "Mandatory update downloading... ({rand100}%)", "download", UriDownload, false),
        new(CatFakeSystem, "System Software 15.00", "Restarting PS5 to install update in 10s...", "download", UriDownload, false),
        new(CatFakeSystem, "Database Rebuild Required", "Corrupted sectors detected on internal SSD", "system", UriSystem, false),
        new(CatFakeSystem, "Rest Mode Scheduled", "{console} entering Rest Mode in 30 seconds", "system", UriSystem, false),
        new(CatFakeSystem, "Storage Full (0.0 MB free)", "Auto-deleting oldest capture to make space", "alert", UriAlert, false),
        new(CatFakeSystem, "License Verification Failed", "Application will suspend in 15 seconds", "ban", UriBan, false),
        new(CatFakeSystem, "System Integrity Check", "Unknown debug environment flagged (kstuff)", "system", UriSystem, false),
        new(CatFakeSystem, "Clock Drift Detected", "System clock out of sync ({time})", "alert", UriAlert, false),

        // Kernel & Crash (9)
        new(CatKernelCrash, "[KERNEL] Watchdog Warning", "Heap corruption detected at 0x0000DEAD", "system", UriSystem, false),
        new(CatKernelCrash, "[KLOG] Unhandled Exception", "SIGSEGV in game main thread (ignored)", "ban", UriBan, false),
        new(CatKernelCrash, "[DEBUG] kstuff-ng", "Syscall hook latency spike: 4,200 ms", "system", UriSystem, false),
        new(CatKernelCrash, "[DEBUG] Memory Dump", "Writing 16 GB core dump to /user/temp...", "download", UriDownload, false),
        new(CatKernelCrash, "[KERNEL] Hypervisor Alert", "Unauthorized fun detected in running PID", "ban", UriBan, false),
        new(CatKernelCrash, "[GPU] TDR Recovery", "Driver reset completed (skipped 48 frames)", "system", UriSystem, false),
        new(CatKernelCrash, "[PFS] Decrypt Mismatch", "Sector HMAC warning on virtual mount", "alert", UriAlert, false),
        new(CatKernelCrash, "[DEBUG] Frame Pacer", "Locking output to cinematic {fps} FPS", "system", UriSystem, false),
        new(CatKernelCrash, "[NET] Socket Leak Guard", "Dropped 142 suspicious packets on {ip}", "alert", UriAlert, false),

        // Hardware & Fan (7)
        new(CatHardwareFan, "[KLOG] Thermal Alert", "APU temp 104 C - fan set to jet engine", "alert", UriAlert, false),
        new(CatHardwareFan, "DualSense Battery Critical", "Controller will power off in 5 seconds", "alert", UriAlert, false),
        new(CatHardwareFan, "[DEBUG] DualSense", "Left stick drift +14% injected", "system", UriSystem, false),
        new(CatHardwareFan, "HDMI Signal Instability", "Switching resolution to 480p Interlaced", "alert", UriAlert, false),
        new(CatHardwareFan, "SSD Health Warning", "NVMe wear level at 99% (backup recommended)", "alert", UriAlert, false),
        new(CatHardwareFan, "Adaptive Triggers Locked", "Trigger resistance set to MAXIMUM (100%)", "system", UriSystem, false),
        new(CatHardwareFan, "USB Drive Unsafe Eject", "External SSD disconnected during write", "ban", UriBan, false),

        // Capture & Live (7)
        new(CatCaptureLive, "Live Broadcast Started", "Now streaming live to 412 viewers", "live", UriLive, false),
        new(CatCaptureLive, "Screenshot Shared", "Posted recent fail to all friends", "capture", UriCapture, false),
        new(CatCaptureLive, "Video Clip Uploaded", "Title: \"Worst Gameplay Ever (0-14)\"", "capture", UriCapture, false),
        new(CatCaptureLive, "Microphone Unmuted", "Room audio is now live to Party & Stream", "mic", UriMic, false),
        new(CatCaptureLive, "Voice Recording Started", "Saving DualSense mic clip to gallery", "rec", UriRec, false),
        new(CatCaptureLive, "Live Chat Message", "xXProGamerXx: \"bro is actually throwing\"", "message", UriMessage, false),
        new(CatCaptureLive, "Headset Audio Output", "Switched mic monitoring to 100% feedback", "headset", UriHeadset, false),

        // Social & PSN (8)
        new(CatSocialPsn, "PSN Account Notice", "Signed in from another PS5 (Antarctica)", "friend", UriFriend, false),
        new(CatSocialPsn, "Party Voice Chat", "Microphone unmuted - 14 players listening", "party", UriParty, false),
        new(CatSocialPsn, "Remote Play Connected", "Unknown_User_99 took control of DualSense", "friend", UriFriend, false),
        new(CatSocialPsn, "PlayStation Store", "Thank you for purchasing 100,000 V-Bucks ($799.99)", "message", UriMessage, false),
        new(CatSocialPsn, "[KERNEL] Anti-Cheat Scan", "Suspicious gameplay detected in active title", "ban", UriBan, false),
        new(CatSocialPsn, "Friend Request Received", "Sony_Security_Official wants to be friends", "friend", UriFriend, false),
        new(CatSocialPsn, "PSN Suspension Notice", "Account flagged for excessive raging (7 days)", "ban", UriBan, false),
        new(CatSocialPsn, "Share Screen Active", "3 friends are watching your gameplay live", "live", UriLive, false),

        // Gaming & Saves (7)
        new(CatGamingSaves, "[DEBUG] Skill Issue", "Aim assist disabled due to low accuracy", "ban", UriBan, false),
        new(CatGamingSaves, "Difficulty Adjusted", "Switched to Story Mode automatically", "system", UriSystem, false),
        new(CatGamingSaves, "[DEBUG] Save Sync", "Backing up to 1998 Memory Card (8 MB)...", "cloud", UriCloud, false),
        new(CatGamingSaves, "Game Hint Available", "Have you tried pressing the right button?", "message", UriMessage, false),
        new(CatGamingSaves, "Cloud Save Conflict", "Local save overwritten by 2019 backup", "cloud", UriCloud, false),
        new(CatGamingSaves, "New Game+ Reset", "Resetting character level to 1 in 15s...", "alert", UriAlert, false),
        new(CatGamingSaves, "Ping Spike Alert", "Match latency jumped to 942 ms on {ip}", "cloud", UriCloud, false)
    ];

    public static readonly SequencePreset[] SequencePresets =
    [
        new("Fake Trophy Chain (Bronze -> Platinum)", 2.5m, string.Join(Environment.NewLine,
            "You have earned a trophy! | Bronze - First Death (Common 99.9%) | trophy | 2.0",
            "You have earned a trophy! | Silver - Missed Every Shot (18.4%) | trophy | 2.2",
            "You have earned a trophy! | Gold - Blame the Controller (4.2%) | trophy | 2.5",
            "You have earned a trophy! | Platinum - Touch Grass (Ultra Rare 0.01%) | trophy | 3.0"), false, false),
        new("Fake System Update 15.00", 3.0m, string.Join(Environment.NewLine,
            "System Software 15.00 | Checking for mandatory update... | download | 2.5",
            "System Software 15.00 | Downloading update file... (47%) | download | 2.5",
            "System Software 15.00 | Preparing to install... (99%) | system | 3.0",
            "[DEBUG] Just kidding! | Relax, nothing was updated :) | default | 2.0"), false, false),
        new("Kernel Panic Meltdown", 2.5m, string.Join(Environment.NewLine,
            "[KERNEL] Watchdog Warning | Main thread heartbeat missed | system",
            "[KERNEL] Fatal Error | Heap corruption detected at 0x0000DEAD | ban",
            "[DEBUG] Memory Dump | Dumping 16 GB RAM to /user/temp... | download",
            "[KERNEL] Panic Handler | Rebooting {console} in 3... 2... | ban | 3.5",
            "[DEBUG] Psych! | Your PS5 is totally fine :) | default"), false, false),
        new("Thermal Jet Engine", 2.5m, string.Join(Environment.NewLine,
            "[KLOG] Thermal Sensor | APU temp rising: 89 C | system",
            "[KLOG] Thermal Alert | APU temp critical: 104 C | alert",
            "[HARDWARE] Fan Control | Fan speed locked to 100% (JET MODE) | ban",
            "[DEBUG] Flight Status | {console} cleared for takeoff! | default"), false, false),
        new("Fake Live Broadcast Panic", 2.8m, string.Join(Environment.NewLine,
            "Live Broadcast Started | Streaming live to YouTube (18 viewers) | live",
            "Microphone Unmuted | Room audio is live to all viewers | mic",
            "Live Broadcast Update | Viewer count jumped to 412! | live",
            "Live Chat Message | \"bro forgot to mute his mic lol\" | message",
            "[DEBUG] Relax! | You are NOT streaming :) | default"), false, false),
        new("Sony Anti-Cheat Audit", 3.0m, string.Join(Environment.NewLine,
            "[KERNEL] Anti-Cheat Scan | Suspicious gameplay detected | ban",
            "[SCE_NET] Telemetry | Reviewing last 10 gameplay clips... | cloud",
            "[DEBUG] Audit Result | False alarm: severe skill issue confirmed | system",
            "You have earned a trophy! | Bronze - Cleared by Anti-Cheat (99.9%) | trophy"), false, false),
        new("PSN Account Takeover Prank", 2.8m, string.Join(Environment.NewLine,
            "PSN Account Notice | Signed in from another PS5 (Antarctica) | friend",
            "PlayStation Store | Purchased 100,000 V-Bucks ($799.99) | message",
            "Remote Play Connected | Unknown_User_99 joined session | friend",
            "PSN Security | Wait no, that was just a prank | default"), false, false),
        new("GPU & kstuff Stress Trace", 2.5m, string.Join(Environment.NewLine,
            "[DEBUG] kstuff-ng | Syscall hook latency spike: 4,200 ms | system",
            "[PFS] Decrypt Mismatch | Retrying sector HMAC verification | alert",
            "[GPU] TDR Recovery | Driver reset completed (48 frames dropped) | ban",
            "[DEBUG] Trace Complete | All systems nominal at {time} | cloud"), false, false),
        new("Dev Overlay Telemetry Ping", 3.0m, string.Join(Environment.NewLine,
            "[TELEMETRY] {console} | Host IP: {ip} (Time: {time}) | system | 2.0",
            "[TELEMETRY] Frame Pacer | Sampled {fps} FPS · Load {rand100}% | cloud | 2.5",
            "[TELEMETRY] Health Check | All daemons responsive | headset | 2.0"), false, false),
        new("Memory Card 1998 Restore", 2.6m, string.Join(Environment.NewLine,
            "Cloud Save Conflict | Local save differs from server copy | cloud",
            "[DEBUG] Save Sync | Connecting to 1998 Memory Card (8 MB)... | download",
            "Save Restored | Loaded backup from {date} | system",
            "You have earned a trophy! | Silver - Back From the Past (5.5%) | trophy"), false, false)
    ];

    public static List<SequenceStep> ParseSequence(string? text)
    {
        var steps = new List<SequenceStep>();
        if (string.IsNullOrEmpty(text))
        {
            return steps;
        }

        string[] lines = text.Split(["\r\n", "\n"], StringSplitOptions.None);
        foreach (string rawLine in lines)
        {
            if (steps.Count >= SecurityGuard.MaxSequenceSteps)
            {
                break;
            }
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            string[] parts = line.Split('|');
            var step = new SequenceStep
            {
                Title = parts.Length >= 1 ? SecurityGuard.SanitizeText(parts[0], SecurityGuard.MaxTitleLength) : string.Empty,
                Subtitle = parts.Length >= 2 ? SecurityGuard.SanitizeText(parts[1], SecurityGuard.MaxSubtitleLength) : string.Empty
            };

            string rawIcon = parts.Length >= 3
                ? SecurityGuard.SanitizeText(parts[2], SecurityGuard.MaxIconUriLength)
                : "default";

            if (rawIcon.StartsWith("cxml://", StringComparison.OrdinalIgnoreCase) ||
                rawIcon.StartsWith("file:///data/", StringComparison.OrdinalIgnoreCase) ||
                rawIcon.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                rawIcon.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (SecurityGuard.ValidateIconUri(rawIcon, out string cleanUri, out _))
                {
                    step.IconUri = cleanUri;
                    step.IconKey = FindIconByUri(cleanUri).Key;
                }
            }
            else
            {
                Ps5IconOption opt = FindIconByKey(rawIcon);
                step.IconKey = opt.Key;
                step.IconUri = opt.Uri;
            }

            if (parts.Length >= 4)
            {
                string dStr = parts[3].Trim().TrimEnd('s', 'S');
                if (decimal.TryParse(dStr, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal dVal))
                {
                    step.DelaySecondsOverride = Math.Clamp(dVal, MinSequenceDelaySeconds, MaxSequenceDelaySeconds);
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
