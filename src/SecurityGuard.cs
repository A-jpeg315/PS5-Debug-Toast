using System;
using System.Net;
using System.Text;

namespace PS5DebugToast
{
    internal static class SecurityGuard
    {
        public const int MaxTitleLength = 120;
        public const int MaxSubtitleLength = 240;
        public const int MaxIconUriLength = 256;
        public const int MaxHttpResponseBytes = 1024 * 1024;
        public const int MaxCustomPresetFileBytes = 512 * 1024;
        public const int MaxCustomPresets = 200;
        public const int MaxCustomSequences = 100;
        public const int MaxHistoryEntries = 30;
        public const int MaxMessageUtf8Bytes = 1023;
        public const int MaxIconUriUtf8Bytes = 1023;

        private static readonly Random TokenRng = new Random();
        private static readonly object TokenRngLock = new object();

        public static string SanitizeText(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(Math.Min(text.Length, maxLen));
            for (int i = 0; i < text.Length && sb.Length < maxLen; i++)
            {
                char ch = text[i];
                if (ch < 0x20 || ch == 0x7F)
                {
                    continue;
                }
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        public static string SanitizeScriptText(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(Math.Min(text.Length, maxLen));
            for (int i = 0; i < text.Length && sb.Length < maxLen; i++)
            {
                char ch = text[i];
                if (ch == '\r' || ch == '\n' || ch == '\t')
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
            return sb.ToString();
        }

        public static byte[] TruncateUtf8Bytes(string text, int maxBytes)
        {
            if (string.IsNullOrEmpty(text) || maxBytes <= 0)
            {
                return new byte[0];
            }
            byte[] all = Encoding.UTF8.GetBytes(text);
            if (all.Length <= maxBytes)
            {
                return all;
            }

            int cut = maxBytes;
            // Do not slice through a UTF-8 continuation byte (10xxxxxx).
            while (cut > 0 && (all[cut] & 0xC0) == 0x80)
            {
                cut--;
            }
            // If we landed on a lead byte, verify the full sequence fits within maxBytes.
            if (cut > 0)
            {
                // Already safe if cut points to ASCII or a lead byte whose sequence starts at cut.
                // Check previous byte only if it could be an incomplete sequence; handled by walking back
                // from maxBytes while continuation bytes exist.
            }
            byte[] result = new byte[cut];
            Array.Copy(all, 0, result, 0, cut);
            return result;
        }

        public static string ExpandDynamicTokens(string text, string consoleName, string consoleIp)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0)
            {
                return text ?? "";
            }

            DateTime now = DateTime.Now;
            string safeName = string.IsNullOrEmpty(consoleName) ? (string.IsNullOrEmpty(consoleIp) ? "PS5" : consoleIp) : consoleName;
            string safeIp = string.IsNullOrEmpty(consoleIp) ? "0.0.0.0" : consoleIp;

            int rand100;
            int fps;
            lock (TokenRngLock)
            {
                rand100 = TokenRng.Next(1, 101);
                fps = TokenRng.Next(9, 121);
            }

            string result = text;
            result = result.Replace("{time}", now.ToString("HH:mm:ss"));
            result = result.Replace("{date}", now.ToString("yyyy-MM-dd"));
            result = result.Replace("{console}", safeName);
            result = result.Replace("{ip}", safeIp);
            result = result.Replace("{rand100}", rand100.ToString());
            result = result.Replace("{fps}", fps.ToString());
            return result;
        }

        public static bool ValidatePort(int port, out string error)
        {
            error = "";
            if (port < 1 || port > 65535)
            {
                error = "Port must be between 1 and 65535.";
                return false;
            }
            return true;
        }

        public static bool ValidateEngineUrl(string url, bool allowNonLoopback, out string normalized, out string error)
        {
            normalized = "";
            error = "";
            if (string.IsNullOrEmpty(url))
            {
                error = "Engine URL is empty.";
                return false;
            }

            string trimmed = url.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (trimmed[i] < 0x20 || trimmed[i] == 0x7F)
                {
                    error = "Engine URL contains invalid control characters.";
                    return false;
                }
            }

            Uri uri;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri))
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

            bool isLoopback = uri.IsLoopback ||
                string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(uri.Host, "127.0.0.1", StringComparison.Ordinal) ||
                string.Equals(uri.Host, "::1", StringComparison.Ordinal);

            if (!isLoopback && !allowNonLoopback)
            {
                error = "Non-loopback Engine URL blocked. Enable \"Allow LAN engine\" to permit it.";
                return false;
            }

            string result = uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath;
            while (result.EndsWith("/"))
            {
                result = result.Substring(0, result.Length - 1);
            }
            normalized = result;
            return true;
        }

        public static bool ValidateConsoleHost(string host, out string cleaned, out string error)
        {
            cleaned = "";
            error = "";
            if (string.IsNullOrEmpty(host))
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

            IPAddress ip;
            if (IPAddress.TryParse(trimmed, out ip))
            {
                cleaned = ip.ToString();
                return true;
            }

            if (trimmed.Contains(".."))
            {
                error = "Invalid console hostname.";
                return false;
            }

            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool ok = (c >= 'A' && c <= 'Z') ||
                          (c >= 'a' && c <= 'z') ||
                          (c >= '0' && c <= '9') ||
                          c == '.' || c == '-';
                if (!ok)
                {
                    error = "PS5 console host contains invalid characters.";
                    return false;
                }
            }
            if (trimmed.StartsWith("-") || trimmed.EndsWith("-") || trimmed.StartsWith(".") || trimmed.EndsWith("."))
            {
                error = "Invalid console hostname format.";
                return false;
            }
            cleaned = trimmed;
            return true;
        }

        public static bool ValidateIconUri(string icon, out string cleaned, out string error)
        {
            cleaned = "";
            error = "";
            if (string.IsNullOrEmpty(icon))
            {
                return true;
            }

            string trimmed = icon.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return true;
            }
            if (trimmed.Length > MaxIconUriLength)
            {
                error = "Icon URI is too long (max 256 characters).";
                return false;
            }

            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c <= 0x20 || c == 0x7F)
                {
                    error = "Icon URI must not contain spaces or control characters.";
                    return false;
                }
            }

            bool allowed = trimmed.StartsWith("cxml://psnotification/", StringComparison.OrdinalIgnoreCase) ||
                           trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                           trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (!allowed)
            {
                error = "Icon URI must start with cxml://psnotification/, http://, or https://.";
                return false;
            }

            cleaned = trimmed;
            return true;
        }
    }
}
