using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PS5DebugToast.Core;

public sealed class ToastResult
{
    public bool Ok { get; set; }
    public int HttpStatus { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Err { get; set; } = string.Empty;
    public string RawBody { get; set; } = string.Empty;
    public string TransportUsed { get; set; } = string.Empty;
    public bool SupportsNativeIcon { get; set; }
    public bool IsInteractive { get; set; }
    public bool IsNativeTrophy { get; set; }
    public bool IsNativeTemplate { get; set; }
    public int LatencyMs { get; set; }
    public string IconWarning { get; set; } = string.Empty;
    public DaemonStatus? VerifiedDaemon { get; set; }
    public List<string> DiagnosticTrace { get; set; } = [];
}

public sealed class ToastRequestOptions
{
    public string Host { get; set; } = string.Empty;
    public string ConsoleName { get; set; } = string.Empty;
    public string Mode { get; set; } = "auto"; // auto | daemon | elfldr | ps5upload
    public int ElfLoaderPort { get; set; } = 9021;
    public int TcpNotifyPort { get; set; } = 6969;
    public string EngineUrl { get; set; } = "http://127.0.0.1:19113";
    public bool AllowLanEngine { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconUri { get; set; } = string.Empty;

    // InteractiveToastTemplateB options (requires ps5_toastd daemon)
    public bool IsInteractive { get; set; }
    public string InteractiveIcon { get; set; } = "download";
    public string InteractiveIconType { get; set; } = "Predefined";
    public string ActionName { get; set; } = string.Empty;
    public string ActionUrl { get; set; } = string.Empty;
    public string ChannelType { get; set; } = "Downloads";
    public bool IsLogged { get; set; } = true;

    // Native Trophy popup options (InteractiveToastTrophy via ps5_toastd daemon)
    public bool IsNativeTrophy { get; set; }
    public string TrophyGrade { get; set; } = "gold";
    public int TrophyProgress { get; set; } = 100;
    public string? TrophyIconUrl { get; set; }

    // Native PS5 ShellUI template options (Messages, Friends, Party, Volume, Mix, Device, IconOnly, Custom A/B)
    public bool IsNativeTemplate { get; set; }
    public string NativeTemplate { get; set; } = "message";
    public string ExtraMessage { get; set; } = string.Empty;
    public string NativeIcon { get; set; } = string.Empty;
    public string SoundEffect { get; set; } = "default";
    public int IndicatorValue { get; set; } = 75;
    public string DeviceType { get; set; } = "game";
    public string BatteryState { get; set; } = string.Empty;
}

public static class ToastRouter
{
    public const int MinimumSequenceIntervalMs = 350;

    public static string ModeDisplayName(string? mode) => (mode ?? "auto").ToLowerInvariant() switch
    {
        "daemon" or "tcp_notify" => "Daemon :6969",
        "elfldr" => "Direct ELF :9021",
        "ps5upload" => "PS5Upload Bridge",
        _ => "Auto (Smart)"
    };

    public static async Task<ToastResult> SendAsync(ToastRequestOptions opts, CancellationToken ct = default)
    {
        if (!SecurityGuard.ValidateConsoleHost(opts.Host, out string cleanHost, out string err))
        {
            return new ToastResult { Ok = false, TransportUsed = "Validation", Err = err };
        }

        string expandedTitle = SecurityGuard.ExpandDynamicTokens(opts.Title, opts.ConsoleName, cleanHost);
        string expandedSub = SecurityGuard.ExpandDynamicTokens(opts.Subtitle, opts.ConsoleName, cleanHost);

        // Native indicator/icon-only templates may omit Title, so validate only when required
        string cleanTitle = SecurityGuard.SanitizeText(expandedTitle, SecurityGuard.MaxTitleLength);
        bool titleOptional = opts.IsNativeTemplate &&
            SecurityGuard.NormalizeNativeTemplate(opts.NativeTemplate) is "volume" or "mix" or "device" or "icon_only";
        if (string.IsNullOrEmpty(cleanTitle) && !titleOptional)
        {
            return new ToastResult { Ok = false, TransportUsed = "Validation", Err = "Title is required." };
        }
        string cleanSub = SecurityGuard.SanitizeText(expandedSub, SecurityGuard.MaxSubtitleLength);

        if (!SecurityGuard.ValidateIconUri(opts.IconUri, out string cleanIcon, out err))
        {
            return new ToastResult { Ok = false, TransportUsed = "Validation", Err = err };
        }

        int elfPort = opts.ElfLoaderPort > 0 ? opts.ElfLoaderPort : 9021;
        int notifyPort = opts.TcpNotifyPort > 0 ? opts.TcpNotifyPort : 6969;
        if (!SecurityGuard.ValidatePort(elfPort, out err)) return new ToastResult { Ok = false, Err = err };
        if (!SecurityGuard.ValidatePort(notifyPort, out err)) return new ToastResult { Ok = false, Err = err };

        if (opts.IsNativeTemplate)
        {
            string cleanExtra = SecurityGuard.SanitizeText(
                SecurityGuard.ExpandDynamicTokens(opts.ExtraMessage, opts.ConsoleName, cleanHost),
                SecurityGuard.MaxSubtitleLength);
            return await Ps5ToastDaemonClient.SendNativeTemplateAsync(
                cleanHost, notifyPort,
                SecurityGuard.NormalizeNativeTemplate(opts.NativeTemplate),
                cleanTitle, cleanSub, cleanExtra,
                opts.NativeIcon, opts.ChannelType, opts.SoundEffect,
                opts.IndicatorValue, opts.DeviceType, opts.BatteryState,
                opts.IsLogged, ct).ConfigureAwait(false);
        }

        if (opts.IsNativeTrophy)
        {
            string cleanIconUrl = string.Empty;
            if (!string.IsNullOrWhiteSpace(opts.TrophyIconUrl))
            {
                if (!SecurityGuard.ValidateIconUri(opts.TrophyIconUrl, out cleanIconUrl, out err))
                {
                    return new ToastResult
                    {
                        Ok = false,
                        TransportUsed = "Validation",
                        IsNativeTrophy = true,
                        Err = err
                    };
                }
            }
            string safeGrade = SecurityGuard.NormalizeTrophyGrade(opts.TrophyGrade);
            return await Ps5ToastDaemonClient.SendNativeTrophyAsync(
                cleanHost, notifyPort, cleanTitle, cleanSub,
                safeGrade, Math.Clamp(opts.TrophyProgress, 0, 100),
                string.IsNullOrEmpty(cleanIconUrl) ? null : cleanIconUrl,
                opts.IsLogged, ct).ConfigureAwait(false);
        }

        if (opts.IsInteractive)
        {
            if (!SecurityGuard.ValidateActionUrl(opts.ActionUrl, out string cleanActionUrl, out err))
            {
                return new ToastResult { Ok = false, TransportUsed = "Validation", Err = err };
            }
            string cleanActionName = SecurityGuard.SanitizeText(opts.ActionName, SecurityGuard.MaxActionNameLength);
            string safeIconType = string.Equals(opts.InteractiveIconType, "Url", StringComparison.OrdinalIgnoreCase)
                ? "Url"
                : "Predefined";
            string safeInteractiveIcon;
            if (safeIconType == "Url")
            {
                if (string.IsNullOrWhiteSpace(opts.InteractiveIcon) ||
                    !SecurityGuard.ValidateIconUri(opts.InteractiveIcon, out safeInteractiveIcon, out err))
                {
                    return new ToastResult
                    {
                        Ok = false,
                        TransportUsed = "Validation",
                        IsInteractive = true,
                        Err = string.IsNullOrEmpty(err) ? "Interactive Url icon requires a valid URI." : err
                    };
                }
            }
            else
            {
                safeInteractiveIcon = SecurityGuard.SanitizePredefinedIconName(opts.InteractiveIcon);
            }

            string safeChannel = SecurityGuard.NormalizeChannelType(opts.ChannelType);
            return await Ps5ToastDaemonClient.SendInteractiveToastAsync(
                cleanHost, notifyPort, cleanTitle, cleanSub,
                safeInteractiveIcon, safeIconType,
                cleanActionName, cleanActionUrl, safeChannel, opts.IsLogged, ct).ConfigureAwait(false);
        }

        string mode = (opts.Mode ?? "auto").ToLowerInvariant();
        if (mode is "daemon" or "tcp_notify")
        {
            return await Ps5ToastDaemonClient.SendToastAsync(cleanHost, notifyPort, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
        }
        if (mode == "elfldr")
        {
            return await DirectElfTransport.SendToastAsync(cleanHost, elfPort, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
        }
        if (mode == "ps5upload")
        {
            return await Ps5UploadBridgeTransport.SendToastAsync(opts.EngineUrl, opts.AllowLanEngine, cleanHost, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
        }

        // Auto cascade: try daemon directly -> try ELF primary directly (no 0-byte double poke!) -> alt ELF -> optional PS5Upload
        var attempts = new List<string>();

        ToastResult rDaemon = await Ps5ToastDaemonClient.SendToastAsync(cleanHost, notifyPort, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
        if (rDaemon.Ok) return rDaemon;
        attempts.Add($"Daemon:{notifyPort} ({rDaemon.Err})");

        ToastResult rElf = await DirectElfTransport.SendToastAsync(cleanHost, elfPort, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
        if (rElf.Ok) return rElf;
        attempts.Add($"elfldr:{elfPort} ({rElf.Err})");

        int altPort = elfPort == 9020 ? 9021 : 9020;
        ToastResult rAlt = await DirectElfTransport.SendToastAsync(cleanHost, altPort, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
        if (rAlt.Ok) return rAlt;
        attempts.Add($"elfldr:{altPort} ({rAlt.Err})");

        if (!string.IsNullOrWhiteSpace(opts.EngineUrl))
        {
            ToastResult rBridge = await Ps5UploadBridgeTransport.SendToastAsync(opts.EngineUrl, opts.AllowLanEngine, cleanHost, cleanTitle, cleanSub, cleanIcon, ct).ConfigureAwait(false);
            if (rBridge.Ok) return rBridge;
            attempts.Add($"PS5Upload ({rBridge.Err})");
        }

        return new ToastResult
        {
            Ok = false,
            TransportUsed = "Auto",
            Err = "All transports failed: " + string.Join("; ", attempts)
        };
    }
}

public static class DirectElfTransport
{
    public static async Task<ToastResult> SendToastAsync(
        string host,
        int port,
        string title,
        string? subtitle,
        string? iconUri,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ToastResult
        {
            TransportUsed = $"ELF:{port}",
            SupportsNativeIcon = true
        };

        try
        {
            byte[] elfBytes = Ps5ElfBuilder.BuildToastElf(title, subtitle, iconUri);

            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connectCts.CancelAfter(1500);
            IPAddress targetIp = await SecurityGuard.ResolveHomeNetworkAddressAsync(host, connectCts.Token).ConfigureAwait(false);
            using var client = new TcpClient(targetIp.AddressFamily) { NoDelay = true };
            await client.ConnectAsync(targetIp, port, connectCts.Token).ConfigureAwait(false);

            using NetworkStream stream = client.GetStream();
            using (var writeCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                writeCts.CancelAfter(5000);
                await stream.WriteAsync(elfBytes, writeCts.Token).ConfigureAwait(false);
                await stream.FlushAsync(writeCts.Token).ConfigureAwait(false);
            }
            try { client.Client.Shutdown(SocketShutdown.Send); } catch { }

            string ack = string.Empty;
            try
            {
                byte[] buf = new byte[512];
                using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                readCts.CancelAfter(2500);
                int read = await stream.ReadAsync(buf, readCts.Token).ConfigureAwait(false);
                if (read > 0)
                {
                    ack = SecurityGuard.SanitizeText(Encoding.UTF8.GetString(buf, 0, read), 200);
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Keep empty ack and report warning below.
            }
            catch (IOException)
            {
                // Loader closed socket silently.
            }

            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.RawBody = ack;

            if (!string.IsNullOrEmpty(ack) && ack.Contains("\"ok\":false", StringComparison.OrdinalIgnoreCase))
            {
                result.Ok = false;
                result.Err = ack;
            }
            else if (!string.IsNullOrEmpty(ack) && ack.Contains("Error", StringComparison.OrdinalIgnoreCase))
            {
                result.Ok = false;
                result.Err = ack;
            }
            else
            {
                result.Ok = true;
                result.HttpStatus = 200;
                if (string.IsNullOrEmpty(ack))
                {
                    result.IconWarning = "Payload sent, but no confirmation ACK returned by loader.";
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = ex.Message;
        }
        return result;
    }
}

public static class Ps5UploadBridgeTransport
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = async (context, ct) =>
        {
            IPAddress targetIp = await SecurityGuard.ResolveHomeNetworkAddressAsync(context.DnsEndPoint.Host, ct).ConfigureAwait(false);
            var socket = new Socket(targetIp.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(targetIp, context.DnsEndPoint.Port, ct).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    })
    {
        Timeout = TimeSpan.FromMilliseconds(3500),
        MaxResponseContentBufferSize = SecurityGuard.MaxHttpResponseBytes
    };

    public static async Task<string> GetVersionAsync(string engineUrl, bool allowNonLoopback, CancellationToken ct = default)
    {
        if (!SecurityGuard.ValidateEngineUrl(engineUrl, allowNonLoopback, out string baseUrl, out string err))
        {
            throw new InvalidOperationException(err);
        }
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(1200);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/version");
        using HttpResponseMessage resp = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Bridge returned HTTP {(int)resp.StatusCode}.");
        }
        string body = await ReadBoundedAsync(resp, timeoutCts.Token).ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("version", out JsonElement vEl) && vEl.ValueKind == JsonValueKind.String)
        {
            return SecurityGuard.SanitizeText(vEl.GetString(), 32);
        }
        throw new InvalidDataException("Missing version field.");
    }

    public static async Task<List<SavedConsoleEntry>> GetConsolesAsync(string engineUrl, bool allowNonLoopback, CancellationToken ct = default)
    {
        var list = new List<SavedConsoleEntry>();
        if (!SecurityGuard.ValidateEngineUrl(engineUrl, allowNonLoopback, out string baseUrl, out string err))
        {
            throw new InvalidOperationException(err);
        }
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(1500);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/consoles");
        using HttpResponseMessage resp = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            return list;
        }
        string body = await ReadBoundedAsync(resp, timeoutCts.Token).ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("consoles", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return list;
        }
        foreach (JsonElement item in arr.EnumerateArray().Take(64))
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            string? rawHost = item.TryGetProperty("host", out JsonElement h) && h.ValueKind == JsonValueKind.String ? h.GetString()
                : item.TryGetProperty("address", out JsonElement a) && a.ValueKind == JsonValueKind.String ? a.GetString()
                : null;
            if (!SecurityGuard.ValidateConsoleHost(rawHost, out string cleanHost, out _))
            {
                continue;
            }
            string name = item.TryGetProperty("name", out JsonElement n) && n.ValueKind == JsonValueKind.String
                ? SecurityGuard.SanitizeText(n.GetString(), 64)
                : string.Empty;
            list.Add(new SavedConsoleEntry { Host = cleanHost, Name = name, Source = "ps5upload" });
        }
        return list;
    }

    public static async Task<ToastResult> SendToastAsync(
        string engineUrl,
        bool allowNonLoopback,
        string addr,
        string title,
        string? subtitle,
        string? icon,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ToastResult
        {
            TransportUsed = "PS5Upload",
            SupportsNativeIcon = false
        };

        if (!SecurityGuard.ValidateEngineUrl(engineUrl, allowNonLoopback, out string baseUrl, out string err))
        {
            result.Err = err;
            return result;
        }
        if (!SecurityGuard.ValidateConsoleHost(addr, out string cleanAddr, out err))
        {
            result.Err = err;
            return result;
        }
        string cleanTitle = SecurityGuard.SanitizeText(title, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(cleanTitle))
        {
            result.Err = "Title is required.";
            return result;
        }
        string cleanSub = SecurityGuard.SanitizeText(subtitle, SecurityGuard.MaxSubtitleLength);
        if (!SecurityGuard.ValidateIconUri(icon, out string cleanIcon, out err))
        {
            result.Err = err;
            return result;
        }
        if (!string.IsNullOrEmpty(cleanIcon))
        {
            result.IconWarning = "PS5Upload strips icon URIs (text-only). Deploy ps5_toastd.elf for native icons.";
        }

        var bodyDto = new BridgeToastRequest
        {
            Addr = cleanAddr,
            Title = cleanTitle,
            Subtitle = string.IsNullOrEmpty(cleanSub) ? null : cleanSub,
            Icon = string.IsNullOrEmpty(cleanIcon) ? null : cleanIcon
        };
        string json = JsonSerializer.Serialize(bodyDto, CoreJsonContext.Compact.BridgeToastRequest);

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/ps5/toast")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            using HttpResponseMessage resp = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.HttpStatus = (int)resp.StatusCode;
            result.RawBody = await ReadBoundedAsync(resp, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(result.RawBody))
            {
                using JsonDocument doc = JsonDocument.Parse(result.RawBody);
                JsonElement root = doc.RootElement;
                result.Ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
                if (root.TryGetProperty("err", out JsonElement e1) && e1.ValueKind == JsonValueKind.String)
                    result.Err = SecurityGuard.SanitizeText(e1.GetString(), 200);
                else if (root.TryGetProperty("error", out JsonElement e2) && e2.ValueKind == JsonValueKind.String)
                    result.Err = SecurityGuard.SanitizeText(e2.GetString(), 200);
            }
            else
            {
                result.Ok = resp.IsSuccessStatusCode;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = ex.Message;
        }
        return result;
    }

    private static async Task<string> ReadBoundedAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        if (resp.Content.Headers.ContentLength > SecurityGuard.MaxHttpResponseBytes)
        {
            throw new InvalidDataException("Bridge response exceeded 1 MiB limit.");
        }
        using Stream stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var ms = new MemoryStream();
        byte[] buf = new byte[8192];
        int total = 0;
        int read;
        while ((read = await stream.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > SecurityGuard.MaxHttpResponseBytes)
            {
                throw new InvalidDataException("Bridge response exceeded 1 MiB limit.");
            }
            ms.Write(buf, 0, read);
        }
        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
    }
}
