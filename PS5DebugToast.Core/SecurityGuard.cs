using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PS5DebugToast.Core;

public static class SecurityGuard
{
    public const int MaxTitleLength = 120;
    public const int MaxSubtitleLength = 240;
    public const int MaxIconUriLength = 256;
    public const int MaxActionNameLength = 48;
    public const int MaxActionUrlLength = 256;
    public const int MaxHttpResponseBytes = 1024 * 1024;
    public const int MaxCustomPresetFileBytes = 512 * 1024;
    public const int MaxCustomPresets = 200;
    public const int MaxCustomSequences = 100;
    public const int MaxSequenceSteps = 200;
    public const int MaxHistoryEntries = 30;
    public const int MaxFavoriteKeys = 500;
    public const int MaxFavoriteKeyLength = 512;
    public const int MaxMessageUtf8Bytes = 1023;
    public const int MaxIconUriUtf8Bytes = 1023;

    public static readonly string[] AllowedChannels =
    [
        "Downloads", "Uploads", "SystemFeedback", "SystemError",
        "ServiceFeedback", "ServiceError", "Trophies", "FriendRequest",
        "WhenFriendsGoOnline", "Messages", "Party", "GameInvites",
        "Capture", "System", "Trophy", "Friends", "Game"
    ];

    public static readonly string[] AllowedNativeTemplates =
    [
        "message", "friend_request", "friend_online", "party",
        "volume", "mix", "device", "icon_only", "custom_a", "custom_b"
    ];

    public static string SanitizeText(string? text, int maxLen)
    {
        if (string.IsNullOrEmpty(text) || maxLen <= 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(Math.Min(text.Length, maxLen));
        foreach (char ch in text)
        {
            if (sb.Length >= maxLen)
            {
                break;
            }
            if (ch < 0x20 || ch == 0x7F)
            {
                continue;
            }
            sb.Append(ch);
        }

        if (sb.Length > 0 && char.IsHighSurrogate(sb[^1]))
        {
            sb.Length--;
        }
        return sb.ToString().Trim();
    }

    public static string SanitizeScriptText(string? text, int maxLen)
    {
        if (string.IsNullOrEmpty(text) || maxLen <= 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(Math.Min(text.Length, maxLen));
        foreach (char ch in text)
        {
            if (sb.Length >= maxLen)
            {
                break;
            }
            if (ch is '\r' or '\n' or '\t')
            {
                sb.Append(ch);
                continue;
            }
            if (ch < 0x20 || ch == 0x7F)
            {
                continue;
            }
            sb.Append(ch);
        }

        if (sb.Length > 0 && char.IsHighSurrogate(sb[^1]))
        {
            sb.Length--;
        }
        return sb.ToString();
    }

    public static string SanitizePredefinedIconName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "download";
        }
        string trimmed = name.Trim();
        if (trimmed.Length > 32)
        {
            return "download";
        }
        foreach (char c in trimmed)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-')
            {
                return "download";
            }
        }
        return trimmed;
    }

    public static string NormalizeTrophyGrade(string? grade)
    {
        if (string.IsNullOrWhiteSpace(grade))
        {
            return "bronze";
        }
        string g = grade.Trim().ToLowerInvariant();
        if (g is "platinum" or "plat" or "1") return "platinum";
        if (g is "gold" or "2") return "gold";
        if (g is "silver" or "3") return "silver";
        return "bronze";
    }

    public static string InferTrophyGradeFromText(string? title, string? subtitle)
    {
        string combined = $"{title} {subtitle}";
        if (combined.Contains("platinum", StringComparison.OrdinalIgnoreCase)) return "platinum";
        if (combined.Contains("gold", StringComparison.OrdinalIgnoreCase)) return "gold";
        if (combined.Contains("silver", StringComparison.OrdinalIgnoreCase)) return "silver";
        if (combined.Contains("bronze", StringComparison.OrdinalIgnoreCase)) return "bronze";
        return "gold";
    }

    public static string NormalizeNativeTemplate(string? tmpl)
    {
        if (string.IsNullOrWhiteSpace(tmpl)) return "custom_a";
        string t = tmpl.Trim().ToLowerInvariant();
        foreach (string allowed in AllowedNativeTemplates)
        {
            if (t == allowed) return allowed;
        }
        return "custom_a";
    }

    public static string NormalizeSoundEffect(string? sound)
    {
        if (string.IsNullOrWhiteSpace(sound)) return "default";
        string s = sound.Trim().ToLowerInvariant();
        if (s == "none") return "none";
        if (s is "platinum" or "psfx_platinum_trophy_toast") return "platinum";
        if (s is "trophy" or "psfx_trophy_toast") return "trophy";
        return "default";
    }

    public static string NormalizeDeviceType(string? device)
    {
        if (string.IsNullOrWhiteSpace(device)) return "game";
        return string.Equals(device.Trim(), "psmove", StringComparison.OrdinalIgnoreCase) ? "psmove" : "game";
    }

    public static string NormalizeBatteryState(string? battery)
    {
        if (string.IsNullOrWhiteSpace(battery)) return string.Empty;
        string b = battery.Trim().ToLowerInvariant();
        if (b is "low" or "battery_low") return "low";
        if (b is "empty" or "battery_empty") return "empty";
        return string.Empty;
    }

    public static string NormalizeChannelType(string? channel)
    {
        if (string.IsNullOrWhiteSpace(channel))
        {
            return "Downloads";
        }
        string trimmed = channel.Trim();
        return AllowedChannels.FirstOrDefault(c => string.Equals(c, trimmed, StringComparison.OrdinalIgnoreCase))
            ?? "Downloads";
    }

    public static byte[] TruncateUtf8Bytes(string? text, int maxBytes)
    {
        if (string.IsNullOrEmpty(text) || maxBytes <= 0)
        {
            return [];
        }

        byte[] all = Encoding.UTF8.GetBytes(text);
        if (all.Length <= maxBytes)
        {
            return all;
        }

        int cut = maxBytes;
        while (cut > 0 && (all[cut] & 0xC0) == 0x80)
        {
            cut--;
        }

        byte[] result = new byte[cut];
        Buffer.BlockCopy(all, 0, result, 0, cut);
        return result;
    }

    /// <summary>Single-pass token replacement so a console name containing "{ip}" cannot recurse.</summary>
    public static string ExpandDynamicTokens(string? text, string? consoleName, string? consoleIp)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{'))
        {
            return text ?? string.Empty;
        }

        DateTime now = DateTime.Now;
        string safeName = string.IsNullOrEmpty(consoleName)
            ? (string.IsNullOrEmpty(consoleIp) ? "PS5" : consoleIp)
            : consoleName;
        string safeIp = string.IsNullOrEmpty(consoleIp) ? "0.0.0.0" : consoleIp;

        var sb = new StringBuilder(text.Length + 24);
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '{')
            {
                int close = text.IndexOf('}', i + 1);
                if (close > i)
                {
                    ReadOnlySpan<char> tok = text.AsSpan(i + 1, close - i - 1);
                    string? replacement = tok switch
                    {
                        "time" => now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                        "date" => now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        "console" => safeName,
                        "ip" => safeIp,
                        "rand100" => Random.Shared.Next(1, 101).ToString(CultureInfo.InvariantCulture),
                        "fps" => Random.Shared.Next(9, 121).ToString(CultureInfo.InvariantCulture),
                        _ => null
                    };
                    if (replacement != null)
                    {
                        sb.Append(replacement);
                        i = close + 1;
                        continue;
                    }
                }
            }
            sb.Append(text[i]);
            i++;
        }
        return sb.ToString();
    }

    public static bool ValidatePort(int port, out string error)
    {
        if (port is < 1 or > 65535)
        {
            error = "Port must be between 1 and 65535.";
            return false;
        }
        error = string.Empty;
        return true;
    }

    public static bool ValidateEngineUrl(string? url, bool allowNonLoopback, out string normalized, out string error)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(url))
        {
            error = "Engine URL is empty.";
            return false;
        }

        string trimmed = url.Trim();
        foreach (char c in trimmed)
        {
            if (c < 0x20 || c == 0x7F)
            {
                error = "Engine URL contains invalid control characters.";
                return false;
            }
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            error = "Engine URL is not a valid absolute URL.";
            return false;
        }

        if (!string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
        {
            error = "Engine URL must use http:// or https://.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "Engine URL must not contain embedded credentials.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.Fragment))
        {
            error = "Engine URL must not contain a fragment (#...).";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            error = "Engine URL must not contain a query string (?...).";
            return false;
        }

        string host = uri.DnsSafeHost;
        if (string.IsNullOrEmpty(host))
        {
            error = "Engine URL host is empty.";
            return false;
        }

        // Explicitly check loopback — .NET Uri normalizes "loopback" -> "localhost" internally, so inspect raw authority too!
        int schemeEnd = trimmed.IndexOf("://", StringComparison.Ordinal);
        string rawAfterScheme = schemeEnd >= 0 ? trimmed[(schemeEnd + 3)..] : trimmed;
        int rawPathIdx = rawAfterScheme.IndexOfAny(['/', ':', '?', '#']);
        string rawHost = rawPathIdx >= 0 ? rawAfterScheme[..rawPathIdx] : rawAfterScheme;
        if (string.Equals(rawHost, "loopback", StringComparison.OrdinalIgnoreCase))
        {
            error = "Hostname 'loopback' is not allowed (use 127.0.0.1, ::1, or localhost).";
            return false;
        }
        bool isLoopback = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase);
        bool isIp = IPAddress.TryParse(host, out IPAddress? parsedIp);
        if (isIp && parsedIp != null)
        {
            isLoopback = IPAddress.IsLoopback(parsedIp);
            if (!isLoopback && IsCloudMetadataOrBlocked(parsedIp))
            {
                error = "Blocked link-local metadata address in Engine URL.";
                return false;
            }
        }

        if (!isLoopback && !allowNonLoopback)
        {
            error = "Non-loopback Engine URL blocked. Enable \"Allow LAN engine\" to permit it.";
            return false;
        }

        if (!isLoopback && allowNonLoopback && isIp && parsedIp != null && !IsPrivateLanAddress(parsedIp))
        {
            error = "Allow LAN engine only permits private RFC1918 / ULA LAN addresses.";
            return false;
        }

        normalized = (uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath).TrimEnd('/');
        error = string.Empty;
        return true;
    }

    public static bool ValidateConsoleHost(string? host, out string cleaned, out string error)
    {
        cleaned = string.Empty;
        if (string.IsNullOrWhiteSpace(host))
        {
            error = "PS5 console host/IP is empty.";
            return false;
        }

        string trimmed = host.Trim();
        if (trimmed.Length > 253)
        {
            error = "PS5 console host is too long.";
            return false;
        }

        // Allow bracketed IPv6 literal
        string ipCandidate = trimmed;
        if (trimmed.StartsWith('[') && trimmed.EndsWith(']') && trimmed.Length > 2)
        {
            ipCandidate = trimmed[1..^1];
        }

        if (IPAddress.TryParse(ipCandidate, out IPAddress? ip))
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                // Reject single-integer shorthand like "12345" -> require dotted-quad (3 dots)
                if (ipCandidate.Count(c => c == '.') != 3)
                {
                    error = "IPv4 address must use dotted-quad notation (a.b.c.d).";
                    return false;
                }
                if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast) || IsMulticastIpv4(ip))
                {
                    error = "Unspecified, broadcast, or multicast IPv4 address is not allowed.";
                    return false;
                }
            }
            else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (ip.Equals(IPAddress.IPv6Any) || ip.IsIPv6Multicast)
                {
                    error = "Unspecified or multicast IPv6 address is not allowed.";
                    return false;
                }
            }

            cleaned = ip.ToString();
            error = string.Empty;
            return true;
        }

        if (trimmed.Contains(".."))
        {
            error = "Invalid console hostname.";
            return false;
        }

        string[] labels = trimmed.Split('.');
        foreach (string label in labels)
        {
            if (label.Length is < 1 or > 63 || label.StartsWith('-') || label.EndsWith('-'))
            {
                error = "Invalid DNS label in console hostname.";
                return false;
            }
            foreach (char c in label)
            {
                if (!char.IsAsciiLetterOrDigit(c) && c != '-')
                {
                    error = "PS5 console host contains invalid characters.";
                    return false;
                }
            }
        }

        cleaned = trimmed;
        error = string.Empty;
        return true;
    }

    public static bool ValidateIconUri(string? icon, out string cleaned, out string error)
    {
        cleaned = string.Empty;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(icon))
        {
            return true;
        }

        string trimmed = icon.Trim();
        if (trimmed.Length > MaxIconUriLength)
        {
            error = "Icon URI is too long (max 256 characters).";
            return false;
        }

        if (HasBadUriCharacters(trimmed))
        {
            error = "Icon URI contains disallowed characters or traversal sequences.";
            return false;
        }

        if (trimmed.StartsWith("cxml://psnotification/", StringComparison.OrdinalIgnoreCase))
        {
            string name = trimmed["cxml://psnotification/".Length..];
            if (string.IsNullOrEmpty(name) || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_' && c != '.' && c != '-'))
            {
                error = "cxml://psnotification/ icon name may only contain letters, digits, '_', '-', and '.'.";
                return false;
            }
            cleaned = "cxml://psnotification/" + name;
            return true;
        }

        if (trimmed.StartsWith("file:///data/", StringComparison.OrdinalIgnoreCase))
        {
            string tail = trimmed["file:///data/".Length..];
            if (string.IsNullOrEmpty(tail))
            {
                error = "file:///data/ icon path cannot be empty.";
                return false;
            }
            cleaned = "file:///data/" + tail;
            return true;
        }

        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
                string.IsNullOrEmpty(uri.Host) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                error = "Icon HTTP(S) URL must have a valid host and no credentials or fragments.";
                return false;
            }
            cleaned = trimmed;
            return true;
        }

        error = "Icon URI must start with cxml://psnotification/, file:///data/, http://, or https://.";
        return false;
    }

    public static bool ValidateActionUrl(string? actionUrl, out string cleaned, out string error)
    {
        cleaned = string.Empty;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(actionUrl))
        {
            return true;
        }

        string trimmed = actionUrl.Trim();
        if (trimmed.Length > MaxActionUrlLength)
        {
            error = "Action URL is too long (max 256 characters).";
            return false;
        }

        if (HasBadUriCharacters(trimmed))
        {
            error = "Action URL contains disallowed characters or traversal sequences.";
            return false;
        }

        string[] deepLinks = ["pssettings:", "psgamehub:", "psgm:", "psapp:"];
        foreach (string scheme in deepLinks)
        {
            if (trimmed.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            {
                string body = trimmed[scheme.Length..];
                if (string.IsNullOrEmpty(body))
                {
                    error = $"Deep link '{scheme}' requires a target parameter.";
                    return false;
                }
                cleaned = scheme + body;
                return true;
            }
        }

        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
                string.IsNullOrEmpty(uri.Host) ||
                !string.IsNullOrEmpty(uri.UserInfo))
            {
                error = "Action HTTP(S) URL must have a valid host and no embedded credentials.";
                return false;
            }
            cleaned = trimmed;
            return true;
        }

        error = "Action URL must use a PS5 deep link (pssettings:, psgamehub:, psgm:, psapp:) or http(s)://.";
        return false;
    }

    private static bool HasBadUriCharacters(string s)
    {
        foreach (char c in s)
        {
            if (c <= 0x20 || c == 0x7F || c is '\\' or '"' or '<' or '>')
            {
                return true;
            }
        }
        return s.Contains("..", StringComparison.Ordinal) ||
               s.Contains("%2e", StringComparison.OrdinalIgnoreCase) ||
               s.Contains("%2f", StringComparison.OrdinalIgnoreCase) ||
               s.Contains("%5c", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsMulticastIpv4(IPAddress ip)
    {
        byte[] b = ip.GetAddressBytes();
        return b[0] >= 224 && b[0] <= 239;
    }

    private static bool IsCloudMetadataOrBlocked(IPAddress ip)
    {
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] b = ip.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }
        return false;
    }

    private static bool IsPrivateLanAddress(IPAddress ip)
    {
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] b = ip.GetAddressBytes();
            if (b[0] == 10) return true;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            if (b[0] == 192 && b[1] == 168) return true;
            // RFC 5737 TEST-NET ranges (safe documentation/unit-test addresses)
            if (b[0] == 192 && b[1] == 0 && b[2] == 2) return true;
            if (b[0] == 198 && b[1] == 51 && b[2] == 100) return true;
            if (b[0] == 203 && b[1] == 0 && b[2] == 113) return true;
            return false;
        }
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            byte[] b = ip.GetAddressBytes();
            return (b[0] & 0xFE) == 0xFC; // fc00::/7 ULA
        }
        return false;
    }
}
