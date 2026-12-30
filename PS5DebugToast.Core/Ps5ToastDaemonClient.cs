using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PS5DebugToast.Core;

public sealed class DaemonStatus
{
    public bool Online { get; set; }
    public bool TcpConnected { get; set; }
    public string DaemonName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public int Port { get; set; }
    public int LatencyMs { get; set; }
    public bool SupportsOrbisIcon { get; set; }
    public bool SupportsInteractive { get; set; }
    public bool SupportsNativeTrophy { get; set; }
    public bool SupportsNativeTemplates { get; set; }
    public bool SupportsShutdown { get; set; }
    public string FwVersion { get; set; } = string.Empty;
    public int Pid { get; set; }
    public string RestMode { get; set; } = string.Empty;
    public int Resumes { get; set; }
    public bool KstuffLoaded { get; set; }
    public bool KstuffResumeGate { get; set; }
    public bool ShadowMountLoaded { get; set; }
    public List<string> Companions { get; set; } = [];
    public List<string> Conflicts { get; set; } = [];
    public string RawMessage { get; set; } = string.Empty;
    public string Diagnostic { get; set; } = string.Empty;
}

internal readonly record struct TcpLineReply(bool Connected, bool TimedOut, bool IoError, string? Line, string? Diagnostic);

public static class Ps5ToastDaemonClient
{
    public const int DefaultConnectTimeoutMs = 1500;
    public const int DefaultPingTimeoutMs = 1200;
    public const int DefaultToastTimeoutMs = 3000;
    public const int DefaultInteractiveTimeoutMs = 4000;
    public const int DefaultPayloadManagerPort = 8084;
    public const int MaxReplyBytes = 4096;

    private static readonly int[] DeployPingBackoffMs = [150, 250, 400, 600, 800, 1000, 1200];

    private static readonly HttpClient PayloadMgrClient = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = SecurityGuard.MaxHttpResponseBytes
    };

    public static PayloadFileInfo? TryGetDaemonElf() => PayloadLocator.TryLoadDaemonElf();

    public static async Task<DaemonStatus> PingAsync(string host, int port, int timeoutMs = DefaultPingTimeoutMs, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var status = new DaemonStatus { Port = port };

        TcpLineReply reply;
        try
        {
            reply = await SendJsonLineAsync(host, port, "{\"cmd\":\"ping\"}\n", timeoutMs, timeoutMs, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            status.LatencyMs = (int)sw.ElapsedMilliseconds;
            string diag = SecurityGuard.SanitizeText(ex.Message, 120);
            status.RawMessage = diag;
            status.Diagnostic = diag;
            return status;
        }

        sw.Stop();
        status.LatencyMs = (int)sw.ElapsedMilliseconds;
        status.TcpConnected = reply.Connected;

        if (reply.TimedOut || reply.IoError || string.IsNullOrWhiteSpace(reply.Line))
        {
            string reason = !string.IsNullOrWhiteSpace(reply.Diagnostic)
                ? reply.Diagnostic!
                : (reply.TimedOut ? "Timed out" : (reply.IoError ? "Connection error" : "Peer closed without reply"));
            status.RawMessage = reason;
            status.Diagnostic = reason;
            return status;
        }

        status.RawMessage = reply.Line;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(reply.Line);
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True)
            {
                status.Online = true;
                if (root.TryGetProperty("daemon", out JsonElement dEl) && dEl.ValueKind == JsonValueKind.String)
                {
                    status.DaemonName = dEl.GetString() ?? "ps5_toastd";
                }
                if (root.TryGetProperty("version", out JsonElement vEl) && vEl.ValueKind == JsonValueKind.String)
                {
                    status.Version = vEl.GetString() ?? string.Empty;
                }
                if (root.TryGetProperty("fw", out JsonElement fwEl) && fwEl.ValueKind == JsonValueKind.String)
                {
                    status.FwVersion = SecurityGuard.SanitizeText(fwEl.GetString(), 24);
                }
                if (root.TryGetProperty("pid", out JsonElement pidEl) && pidEl.ValueKind == JsonValueKind.Number && pidEl.TryGetInt32(out int pid))
                {
                    status.Pid = pid;
                }
                if (root.TryGetProperty("restMode", out JsonElement rmEl) && rmEl.ValueKind == JsonValueKind.String)
                {
                    status.RestMode = SecurityGuard.SanitizeText(rmEl.GetString(), 32);
                }
                if (root.TryGetProperty("resumes", out JsonElement resEl) && resEl.ValueKind == JsonValueKind.Number && resEl.TryGetInt32(out int resumes))
                {
                    status.Resumes = Math.Max(0, resumes);
                }
                if (root.TryGetProperty("kstuff", out JsonElement ksEl) && ksEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    status.KstuffLoaded = ksEl.GetBoolean();
                }
                if (root.TryGetProperty("kstuffResumeGate", out JsonElement ksgEl) && ksgEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    status.KstuffResumeGate = ksgEl.GetBoolean();
                }
                if (root.TryGetProperty("shadowmount", out JsonElement smEl) && smEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    status.ShadowMountLoaded = smEl.GetBoolean();
                }
                if (root.TryGetProperty("companions", out JsonElement compEl) && compEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in compEl.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String)
                        {
                            string s = SecurityGuard.SanitizeText(item.GetString(), 40);
                            if (!string.IsNullOrEmpty(s)) status.Companions.Add(s);
                        }
                    }
                }
                if (root.TryGetProperty("conflicts", out JsonElement confEl) && confEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in confEl.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String)
                        {
                            string s = SecurityGuard.SanitizeText(item.GetString(), 48);
                            if (!string.IsNullOrEmpty(s)) status.Conflicts.Add(s);
                        }
                    }
                }
                if (root.TryGetProperty("capabilities", out JsonElement capsEl) && capsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement cap in capsEl.EnumerateArray())
                    {
                        if (cap.ValueKind != JsonValueKind.String) continue;
                        string? c = cap.GetString();
                        if (c == "orbis_icon") status.SupportsOrbisIcon = true;
                        else if (c == "interactive_toast") status.SupportsInteractive = true;
                        else if (c == "native_trophy") status.SupportsNativeTrophy = true;
                        else if (c == "native_templates") status.SupportsNativeTemplates = true;
                        else if (c == "shutdown") status.SupportsShutdown = true;
                    }
                }
            }
            else
            {
                status.Online = false;
                status.Diagnostic = "Daemon returned ok=false";
            }
        }
        catch
        {
            status.Online = false;
            status.Diagnostic = "Invalid JSON reply";
        }
        return status;
    }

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
            TransportUsed = $"Daemon:{port}",
            SupportsNativeIcon = true
        };

        var req = new DaemonToastRequest
        {
            Cmd = "toast",
            Message = title,
            SubMessage = subtitle ?? string.Empty,
            Icon = string.IsNullOrEmpty(iconUri) ? null : iconUri
        };
        string line = JsonSerializer.Serialize(req, CoreJsonContext.Compact.DaemonToastRequest) + "\n";

        try
        {
            TcpLineReply reply = await SendJsonLineAsync(
                host, port, line, DefaultConnectTimeoutMs, DefaultToastTimeoutMs, ct).ConfigureAwait(false);
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.RawBody = reply.Line ?? string.Empty;

            if (reply.TimedOut)
            {
                result.Ok = false;
                result.Err = $"Daemon at {host}:{port} timed out waiting for reply.";
                return result;
            }
            if (reply.IoError)
            {
                result.Ok = false;
                result.Err = $"Socket error communicating with {host}:{port}.";
                return result;
            }
            if (string.IsNullOrEmpty(reply.Line))
            {
                // Clean EOF with 0 bytes: stock text-only CustomPSNotify closes without replying.
                result.Ok = true;
                if (!string.IsNullOrEmpty(iconUri))
                {
                    result.SupportsNativeIcon = false;
                    result.IconWarning = "No icon ACK from listener (stock CustomPSNotify is text-only). Deploy ps5_toastd.elf for native icons.";
                }
                return result;
            }

            using JsonDocument doc = JsonDocument.Parse(reply.Line);
            JsonElement root = doc.RootElement;
            result.Ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
            bool iconAck = root.TryGetProperty("icon", out JsonElement iconEl) && iconEl.ValueKind == JsonValueKind.True;
            if (!string.IsNullOrEmpty(iconUri) && !iconAck)
            {
                result.SupportsNativeIcon = false;
                result.IconWarning = "Listener rendered text-only. Deploy ps5_toastd.elf for native icons.";
            }
            if (!result.Ok && root.TryGetProperty("err", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.String)
            {
                result.Err = SecurityGuard.SanitizeText(errEl.GetString(), 180);
            }
            return result;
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
            return result;
        }
    }

    public static async Task<ToastResult> SendInteractiveToastAsync(
        string host,
        int port,
        string title,
        string? subtitle,
        string icon,
        string iconType,
        string? actionName,
        string? actionUrl,
        string channelType = "Downloads",
        bool isLogged = true,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ToastResult
        {
            TransportUsed = $"Daemon:{port} (Interactive)",
            SupportsNativeIcon = true,
            IsInteractive = true
        };

        var req = new DaemonInteractiveRequest
        {
            Cmd = "interactive",
            Message = title,
            SubMessage = subtitle ?? string.Empty,
            Icon = icon,
            IconType = iconType == "Url" ? "Url" : "Predefined",
            ActionName = actionName ?? string.Empty,
            ActionUrl = actionUrl ?? string.Empty,
            ChannelType = SecurityGuard.NormalizeChannelType(channelType),
            IsLogged = isLogged
        };
        string line = JsonSerializer.Serialize(req, CoreJsonContext.Compact.DaemonInteractiveRequest) + "\n";

        try
        {
            TcpLineReply reply = await SendJsonLineAsync(
                host, port, line, DefaultConnectTimeoutMs, DefaultInteractiveTimeoutMs, ct).ConfigureAwait(false);
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.RawBody = reply.Line ?? string.Empty;

            if (reply.TimedOut)
            {
                result.Ok = false;
                result.Err = $"Timed out waiting for ps5_toastd at {host}:{port}.";
                return result;
            }
            if (reply.IoError || string.IsNullOrWhiteSpace(reply.Line))
            {
                result.Ok = false;
                result.Err = $"No response from ps5_toastd at {host}:{port}. Deploy ps5_toastd.elf first.";
                return result;
            }

            using JsonDocument doc = JsonDocument.Parse(reply.Line);
            JsonElement root = doc.RootElement;
            result.Ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
            if (root.TryGetProperty("mode", out JsonElement modeEl) &&
                modeEl.ValueKind == JsonValueKind.String &&
                modeEl.GetString() == "orbis_fallback")
            {
                result.IconWarning = "libSceNotification unavailable on this firmware; fell back to Orbis toast.";
            }
            if (!result.Ok && root.TryGetProperty("err", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.String)
            {
                result.Err = SecurityGuard.SanitizeText(errEl.GetString(), 180);
            }
            return result;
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
            return result;
        }
    }

    public static async Task<ToastResult> SendNativeTrophyAsync(
        string host,
        int port,
        string trophyName,
        string? gameOrSubtitle,
        string grade,
        int progress = 100,
        string? iconUrl = null,
        bool isLogged = true,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        string normGrade = SecurityGuard.NormalizeTrophyGrade(grade);
        var result = new ToastResult
        {
            TransportUsed = $"Daemon:{port} (Native Trophy · {normGrade})",
            SupportsNativeIcon = true,
            IsNativeTrophy = true
        };

        var req = new DaemonTrophyRequest
        {
            Cmd = "trophy",
            Message = trophyName,
            SubMessage = gameOrSubtitle ?? string.Empty,
            Grade = normGrade,
            Progress = Math.Clamp(progress, 0, 100),
            IconUrl = string.IsNullOrWhiteSpace(iconUrl) ? null : iconUrl,
            IsLogged = isLogged
        };
        string line = JsonSerializer.Serialize(req, CoreJsonContext.Compact.DaemonTrophyRequest) + "\n";

        try
        {
            TcpLineReply reply = await SendJsonLineAsync(
                host, port, line, DefaultConnectTimeoutMs, DefaultInteractiveTimeoutMs, ct).ConfigureAwait(false);
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.RawBody = reply.Line ?? string.Empty;

            if (reply.TimedOut)
            {
                result.Ok = false;
                result.Err = $"Timed out waiting for ps5_toastd at {host}:{port}.";
                return result;
            }
            if (reply.IoError || string.IsNullOrWhiteSpace(reply.Line))
            {
                result.Ok = false;
                result.Err = $"No response from ps5_toastd at {host}:{port}. Deploy updated ps5_toastd.elf first.";
                return result;
            }

            using JsonDocument doc = JsonDocument.Parse(reply.Line);
            JsonElement root = doc.RootElement;
            result.Ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
            if (root.TryGetProperty("mode", out JsonElement modeEl) && modeEl.ValueKind == JsonValueKind.String)
            {
                string? mode = modeEl.GetString();
                if (mode == "orbis_fallback")
                {
                    result.IconWarning = "libSceNotification unavailable; fell back to Orbis trophy toast.";
                }
                else if (mode == "orbis")
                {
                    result.IconWarning = "Running older ps5_toastd.elf without native_trophy support — re-deploy ps5_toastd.elf.";
                }
            }
            if (!result.Ok)
            {
                string? errText = root.TryGetProperty("err", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.String
                    ? SecurityGuard.SanitizeText(errEl.GetString(), 180)
                    : null;
                int? retCode = root.TryGetProperty("ret", out JsonElement retEl) && retEl.ValueKind == JsonValueKind.Number && retEl.TryGetInt32(out int rv)
                    ? rv
                    : null;
                result.Err = errText ?? (retCode.HasValue ? $"sceNotificationSend returned 0x{retCode.Value:X8} ({retCode.Value})." : "Native trophy rejected.");
            }
            return result;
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
            return result;
        }
    }

    public static async Task<ToastResult> SendNativeTemplateAsync(
        string host,
        int port,
        string template,
        string title,
        string? subtitle,
        string? extraMessage = null,
        string? icon = null,
        string channelType = "SystemFeedback",
        string soundEffect = "default",
        int value = 50,
        string device = "game",
        string battery = "",
        bool isLogged = true,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        string normTemplate = SecurityGuard.NormalizeNativeTemplate(template);
        var result = new ToastResult
        {
            TransportUsed = $"Daemon:{port} (Native · {normTemplate})",
            SupportsNativeIcon = true,
            IsNativeTemplate = true
        };

        var req = new DaemonNativeRequest
        {
            Cmd = "native",
            Template = normTemplate,
            Message = title,
            SubMessage = subtitle ?? string.Empty,
            ExtraMessage = extraMessage ?? string.Empty,
            Icon = string.IsNullOrWhiteSpace(icon) ? string.Empty : SecurityGuard.SanitizePredefinedIconName(icon),
            ChannelType = SecurityGuard.NormalizeChannelType(channelType),
            SoundEffect = SecurityGuard.NormalizeSoundEffect(soundEffect),
            Value = Math.Clamp(value, 0, 100),
            Device = SecurityGuard.NormalizeDeviceType(device),
            Battery = SecurityGuard.NormalizeBatteryState(battery),
            IsLogged = isLogged
        };
        string line = JsonSerializer.Serialize(req, CoreJsonContext.Compact.DaemonNativeRequest) + "\n";

        try
        {
            TcpLineReply reply = await SendJsonLineAsync(
                host, port, line, DefaultConnectTimeoutMs, DefaultInteractiveTimeoutMs, ct).ConfigureAwait(false);
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.RawBody = reply.Line ?? string.Empty;

            if (reply.TimedOut)
            {
                result.Ok = false;
                result.Err = $"Timed out waiting for ps5_toastd at {host}:{port}.";
                return result;
            }
            if (reply.IoError || string.IsNullOrWhiteSpace(reply.Line))
            {
                result.Ok = false;
                result.Err = $"No response from ps5_toastd at {host}:{port}. Deploy updated ps5_toastd.elf first.";
                return result;
            }

            using JsonDocument doc = JsonDocument.Parse(reply.Line);
            JsonElement root = doc.RootElement;
            result.Ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
            if (root.TryGetProperty("mode", out JsonElement modeEl) && modeEl.ValueKind == JsonValueKind.String)
            {
                string? mode = modeEl.GetString();
                if (mode == "orbis_fallback")
                {
                    result.IconWarning = "libSceNotification unavailable; fell back to Orbis toast.";
                }
                else if (mode == "orbis")
                {
                    result.IconWarning = "Running older ps5_toastd.elf without native_templates — re-deploy ps5_toastd.elf.";
                }
            }
            if (!result.Ok)
            {
                string? errText = root.TryGetProperty("err", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.String
                    ? SecurityGuard.SanitizeText(errEl.GetString(), 180)
                    : null;
                int? retCode = root.TryGetProperty("ret", out JsonElement retEl) && retEl.ValueKind == JsonValueKind.Number && retEl.TryGetInt32(out int rv)
                    ? rv
                    : null;
                result.Err = errText ?? (retCode.HasValue ? $"sceNotificationSend returned 0x{retCode.Value:X8} ({retCode.Value})." : "Native template rejected.");
            }
            return result;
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
            return result;
        }
    }

    public static async Task<ToastResult> StopDaemonAsync(string host, int port, CancellationToken ct = default)
    {
        var result = new ToastResult { TransportUsed = $"Daemon:{port}" };
        try
        {
            TcpLineReply reply = await SendJsonLineAsync(
                host, port, "{\"cmd\":\"shutdown\"}\n", DefaultConnectTimeoutMs, 2000, ct).ConfigureAwait(false);
            result.RawBody = reply.Line ?? string.Empty;
            if (reply.TimedOut || reply.IoError || string.IsNullOrWhiteSpace(reply.Line))
            {
                result.Ok = false;
                result.Err = reply.TimedOut ? "Daemon shutdown timed out." : "Daemon did not acknowledge shutdown.";
                return result;
            }
            using JsonDocument doc = JsonDocument.Parse(reply.Line);
            result.Ok = doc.RootElement.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
            if (!result.Ok)
            {
                result.Err = reply.Line;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result.Ok = false;
            result.Err = ex.Message;
        }
        return result;
    }

    public static async Task<ToastResult> InstallToPayloadManagerAsync(
        string host,
        int pldmgrPort = DefaultPayloadManagerPort,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ToastResult
        {
            TransportUsed = $"PayloadMgr:{pldmgrPort}",
            SupportsNativeIcon = true
        };

        if (!SecurityGuard.ValidateConsoleHost(host, out string cleanHost, out string err))
        {
            result.Ok = false;
            result.Err = err;
            return result;
        }
        if (!SecurityGuard.ValidatePort(pldmgrPort, out err))
        {
            result.Ok = false;
            result.Err = err;
            return result;
        }

        PayloadFileInfo info;
        try
        {
            info = PayloadLocator.LoadDaemonElf();
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = ex.Message;
            return result;
        }
        IPAddress targetIp;
        try
        {
            targetIp = await SecurityGuard.ResolveHomeNetworkAddressAsync(cleanHost, ct).ConfigureAwait(false);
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
            return result;
        }

        string urlHost = targetIp.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{targetIp}]" : targetIp.ToString();
        string baseUrl = $"http://{urlHost}:{pldmgrPort}";
        string mode = "new";

        // Step 1: check if ps5_toastd.elf already exists in Payload Manager (best-effort)
        try
        {
            using var checkCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            checkCts.CancelAfter(2000);
            using var checkReq = new HttpRequestMessage(
                HttpMethod.Get,
                $"{baseUrl}/manage:check?filename={Uri.EscapeDataString(PayloadLocator.DaemonElfName)}");
            checkReq.Headers.TryAddWithoutValidation("X-PLDMGR-Request", "1");
            checkReq.Headers.TryAddWithoutValidation("Origin", baseUrl);
            using HttpResponseMessage checkResp = await PayloadMgrClient
                .SendAsync(checkReq, checkCts.Token)
                .ConfigureAwait(false);
            if (checkResp.IsSuccessStatusCode)
            {
                string checkBody = await checkResp.Content.ReadAsStringAsync(checkCts.Token).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(checkBody))
                {
                    using JsonDocument doc = JsonDocument.Parse(checkBody);
                    JsonElement root = doc.RootElement;
                    bool exists =
                        (root.TryGetProperty("existing", out JsonElement exEl) && exEl.ValueKind == JsonValueKind.True) ||
                        (root.TryGetProperty("file_exists", out JsonElement feEl) && feEl.ValueKind == JsonValueKind.True) ||
                        (root.TryGetProperty("folder_exists", out JsonElement foEl) && foEl.ValueKind == JsonValueKind.True);
                    if (exists)
                    {
                        mode = "replace";
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Default to mode=new if check endpoint is unavailable.
        }

        // Step 2: upload raw ELF binary via POST /manage:upload?filename=...&mode=<new|replace>
        try
        {
            using var content = new ByteArrayContent(info.Bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            string uploadUrl = $"{baseUrl}/manage:upload?filename={Uri.EscapeDataString(PayloadLocator.DaemonElfName)}&mode={mode}";

            using var uploadReq = new HttpRequestMessage(HttpMethod.Post, uploadUrl) { Content = content };
            uploadReq.Headers.TryAddWithoutValidation("X-PLDMGR-Request", "1");
            uploadReq.Headers.TryAddWithoutValidation("Origin", baseUrl);
            using HttpResponseMessage uploadResp = await PayloadMgrClient
                .SendAsync(uploadReq, ct)
                .ConfigureAwait(false);
            result.HttpStatus = (int)uploadResp.StatusCode;

            if (!uploadResp.IsSuccessStatusCode)
            {
                string errBody = string.Empty;
                try { errBody = await uploadResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false); } catch { }
                sw.Stop();
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                result.Ok = false;
                string sanitized = SecurityGuard.SanitizeText(errBody, 140);
                result.Err = string.IsNullOrEmpty(sanitized)
                    ? $"Payload Manager rejected upload (HTTP {(int)uploadResp.StatusCode})."
                    : $"Payload Manager rejected upload (HTTP {(int)uploadResp.StatusCode}): {sanitized}";
                return result;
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
            result.Err = $"Failed uploading {info.FileName} to Payload Manager at {cleanHost}:{pldmgrPort}: {ex.Message}";
            return result;
        }

        // Step 3: best-effort verify via GET /list_payloads
        bool verified = false;
        try
        {
            using var listCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            listCts.CancelAfter(2000);
            using var listReq = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/list_payloads");
            listReq.Headers.TryAddWithoutValidation("X-PLDMGR-Request", "1");
            using HttpResponseMessage listResp = await PayloadMgrClient
                .SendAsync(listReq, listCts.Token)
                .ConfigureAwait(false);
            if (listResp.IsSuccessStatusCode)
            {
                string listBody = await listResp.Content.ReadAsStringAsync(listCts.Token).ConfigureAwait(false);
                verified = listBody.Contains(PayloadLocator.DaemonElfName, StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Non-fatal; upload already succeeded.
        }

        sw.Stop();
        result.LatencyMs = (int)sw.ElapsedMilliseconds;
        result.Ok = true;
        result.RawBody = $"Saved {PayloadLocator.DaemonElfName} ({info.SizeFormatted}) in Payload Manager (:{pldmgrPort}, mode={mode}{(verified ? ", verified" : string.Empty)})";
        return result;
    }

    public static Task<ToastResult> DeployDaemonElfAsync(
        string host,
        int elfPort,
        int notifyPort,
        CancellationToken ct = default)
        => DeployDaemonElfAsync(host, elfPort, notifyPort, true, null, ct);

    public static Task<ToastResult> DeployDaemonElfAsync(
        string host,
        int elfPort,
        int notifyPort,
        bool alsoInstallToPayloadManager,
        CancellationToken ct = default)
        => DeployDaemonElfAsync(host, elfPort, notifyPort, alsoInstallToPayloadManager, null, ct);

    public static async Task<ToastResult> DeployDaemonElfAsync(
        string host,
        int elfPort,
        int notifyPort,
        bool alsoInstallToPayloadManager,
        Action<string>? onProgress,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ToastResult
        {
            TransportUsed = $"Deploy -> ELF:{elfPort}",
            SupportsNativeIcon = true
        };

        void Trace(string msg)
        {
            result.DiagnosticTrace.Add(msg);
            try { onProgress?.Invoke(msg); } catch { }
        }

        if (!SecurityGuard.ValidateConsoleHost(host, out string cleanHost, out string err))
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = err;
            Trace($"Validation failed: {err}");
            return result;
        }
        if (!SecurityGuard.ValidatePort(elfPort, out err))
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = err;
            Trace($"Invalid ELF port {elfPort}: {err}");
            return result;
        }
        if (!SecurityGuard.ValidatePort(notifyPort, out err))
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = err;
            Trace($"Invalid notify port {notifyPort}: {err}");
            return result;
        }

        PayloadFileInfo info;
        try
        {
            info = PayloadLocator.LoadDaemonElf();
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Ok = false;
            result.Err = ex.Message;
            Trace($"Failed loading sidecar ELF: {ex.Message}");
            return result;
        }

        Trace($"Loaded {info.FileName} ({info.SizeFormatted}, SHA-256 {info.ShortSha256}...)");

        // Warn/prefer :9021 (elfldr) over hijacked-thread :9020 loader
        int targetPort = elfPort;
        string? portWarning = null;
        if (targetPort == 9020)
        {
            if (await Ps5LanDiscovery.TcpPortOpenAsync(cleanHost, 9021, 450, ct).ConfigureAwait(false))
            {
                targetPort = 9021;
                result.TransportUsed = "Deploy -> ELF:9021";
                Trace("Detected elfldr on :9021; upgrading deploy target from :9020 -> :9021");
            }
            else
            {
                portWarning = "Deploying to :9020 (hijacked-thread loader). Prefer elfldr on :9021 for persistent daemons.";
                Trace(portWarning);
            }
        }

        // Send ELF bytes with explicit write + EOF read timeouts (ps5_toastd detaches stdio right after listen())
        try
        {
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connectCts.CancelAfter(3000);
            IPAddress targetIp = await SecurityGuard.ResolveHomeNetworkAddressAsync(cleanHost, connectCts.Token).ConfigureAwait(false);
            Trace($"Connecting to {targetIp}:{targetPort}...");
            var connSw = Stopwatch.StartNew();
            using var client = new TcpClient(targetIp.AddressFamily) { NoDelay = true };
            await client.ConnectAsync(targetIp, targetPort, connectCts.Token).ConfigureAwait(false);
            connSw.Stop();
            Trace($"Connected to {targetIp}:{targetPort} in {connSw.ElapsedMilliseconds} ms");

            using NetworkStream stream = client.GetStream();
            using var writeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            writeCts.CancelAfter(6000);
            await stream.WriteAsync(info.Bytes, writeCts.Token).ConfigureAwait(false);
            await stream.FlushAsync(writeCts.Token).ConfigureAwait(false);
            try { client.Client.Shutdown(SocketShutdown.Send); } catch { }
            Trace($"Sent {info.SizeBytes:N0} bytes to {targetIp}:{targetPort}");

            try
            {
                byte[] buf = new byte[512];
                using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                readCts.CancelAfter(1500);
                int read = await stream.ReadAsync(buf, readCts.Token).ConfigureAwait(false);
                if (read > 0)
                {
                    string txt = SecurityGuard.SanitizeText(Encoding.UTF8.GetString(buf, 0, read), 200);
                    Trace($"Loader replied: {txt}");
                    if (txt.Contains("bind_failed", StringComparison.OrdinalIgnoreCase) ||
                        txt.Contains("error", StringComparison.OrdinalIgnoreCase))
                    {
                        sw.Stop();
                        result.Ok = false;
                        result.LatencyMs = (int)sw.ElapsedMilliseconds;
                        result.Err = txt;
                        return result;
                    }
                }
                else
                {
                    Trace("Loader closed stdout cleanly (EOF)");
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                Trace("Loader stdout wait timed out (1500 ms); proceeding to ping verification");
            }
            catch (IOException ex)
            {
                Trace($"Loader closed stream ({SecurityGuard.SanitizeText(ex.Message, 80)}); proceeding to ping verification");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            result.Ok = false;
            result.LatencyMs = (int)sw.ElapsedMilliseconds;
            result.Err = $"Failed pushing {info.FileName} to {cleanHost}:{targetPort}: {ex.Message}";
            Trace(result.Err);
            return result;
        }

        // Progressive backoff ping: covers elfldr spawn + prior-instance teardown (~4.4 s total + ping timeouts)
        string lastDiag = "No response";
        for (int attempt = 0; attempt < DeployPingBackoffMs.Length; attempt++)
        {
            int delayMs = DeployPingBackoffMs[attempt];
            await Task.Delay(delayMs, ct).ConfigureAwait(false);
            DaemonStatus ping = await PingAsync(cleanHost, notifyPort, 1000, ct).ConfigureAwait(false);
            if (ping.Online)
            {
                Trace($"Ping #{attempt + 1}/{DeployPingBackoffMs.Length} OK: ps5_toastd v{ping.Version} in {ping.LatencyMs} ms (FW {(string.IsNullOrEmpty(ping.FwVersion) ? "unknown" : ping.FwVersion)}, pid={ping.Pid})");
                string body = $"Deployed ps5_toastd v{ping.Version} ({info.SizeFormatted}) on :{notifyPort}";
                string? warn = portWarning;

                if (alsoInstallToPayloadManager &&
                    await Ps5LanDiscovery.TcpPortOpenAsync(cleanHost, DefaultPayloadManagerPort, 300, ct).ConfigureAwait(false))
                {
                    Trace($"Saving {info.FileName} to Payload Manager (:{DefaultPayloadManagerPort})...");
                    ToastResult pm = await InstallToPayloadManagerAsync(cleanHost, DefaultPayloadManagerPort, ct).ConfigureAwait(false);
                    if (pm.Ok)
                    {
                        body += $" + saved in Payload Manager (:{DefaultPayloadManagerPort})";
                        Trace($"Payload Manager save OK: {pm.RawBody}");
                    }
                    else
                    {
                        Trace($"Payload Manager save failed: {pm.Err}");
                        if (string.IsNullOrEmpty(warn))
                        {
                            warn = $"Daemon live, but saving to Payload Manager failed: {pm.Err}";
                        }
                    }
                }

                sw.Stop();
                result.Ok = true;
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                result.RawBody = body;
                result.VerifiedDaemon = ping;
                result.IconWarning = warn ?? string.Empty;
                return result;
            }

            lastDiag = string.IsNullOrWhiteSpace(ping.Diagnostic) ? ping.RawMessage : ping.Diagnostic;
            Trace($"Ping #{attempt + 1}/{DeployPingBackoffMs.Length} failed ({ping.LatencyMs} ms, tcp={ping.TcpConnected}): {lastDiag}");
        }

        sw.Stop();
        result.Ok = true;
        result.LatencyMs = (int)sw.ElapsedMilliseconds;
        result.VerifiedDaemon = null;
        result.RawBody = $"Pushed {info.FileName} ({info.SizeFormatted}) to {cleanHost}:{targetPort}; daemon ping on :{notifyPort} did not answer yet";
        result.IconWarning = portWarning
            ?? $"Pushed {info.SizeFormatted} to :{targetPort}, but :{notifyPort} did not answer ping yet. Last ping: {lastDiag}. Re-probe shortly.";
        return result;
    }

    private static async Task<TcpLineReply> SendJsonLineAsync(
        string host,
        int port,
        string jsonLine,
        int connectTimeoutMs,
        int readTimeoutMs,
        CancellationToken ct)
    {
        IPAddress targetIp;
        using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        connectCts.CancelAfter(connectTimeoutMs);
        try
        {
            targetIp = await SecurityGuard.ResolveHomeNetworkAddressAsync(host, connectCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new TcpLineReply(false, true, false, null, $"DNS/connect timed out ({connectTimeoutMs} ms)");
        }
        catch (Exception ex)
        {
            return new TcpLineReply(false, false, true, null, SecurityGuard.SanitizeText(ex.Message, 120));
        }

        using var client = new TcpClient(targetIp.AddressFamily) { NoDelay = true };
        try
        {
            await client.ConnectAsync(targetIp, port, connectCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new TcpLineReply(false, true, false, null, $"Connect timed out ({connectTimeoutMs} ms)");
        }
        catch (SocketException ex)
        {
            return new TcpLineReply(false, false, true, null, ex.SocketErrorCode.ToString());
        }
        catch (Exception ex)
        {
            return new TcpLineReply(false, false, true, null, SecurityGuard.SanitizeText(ex.Message, 120));
        }

        using NetworkStream stream = client.GetStream();
        using var ioCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ioCts.CancelAfter(readTimeoutMs);

        byte[] data = Encoding.UTF8.GetBytes(jsonLine);
        try
        {
            await stream.WriteAsync(data, ioCts.Token).ConfigureAwait(false);
            await stream.FlushAsync(ioCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new TcpLineReply(true, true, false, null, $"Write timed out ({readTimeoutMs} ms)");
        }
        catch (IOException ex)
        {
            return new TcpLineReply(true, false, true, null, SecurityGuard.SanitizeText(ex.Message, 100));
        }

        // Accumulate fragmented TCP reads until '\n', EOF, or MaxReplyBytes
        byte[] buf = new byte[MaxReplyBytes];
        int total = 0;
        while (total < buf.Length)
        {
            int read;
            try
            {
                read = await stream.ReadAsync(buf.AsMemory(total, buf.Length - total), ioCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return new TcpLineReply(true, true, false, null, $"Read timed out ({readTimeoutMs} ms)");
            }
            catch (IOException ex)
            {
                return new TcpLineReply(true, false, true, null, SecurityGuard.SanitizeText(ex.Message, 100));
            }

            if (read == 0)
            {
                break;
            }

            int nl = Array.IndexOf(buf, (byte)'\n', total, read);
            if (nl >= 0)
            {
                string line = Encoding.UTF8.GetString(buf, 0, nl).TrimEnd('\r').Trim();
                return new TcpLineReply(true, false, false, line, null);
            }
            total += read;
        }

        if (total == 0)
        {
            return new TcpLineReply(true, false, false, null, "Peer closed without reply");
        }
        return new TcpLineReply(true, false, false, Encoding.UTF8.GetString(buf, 0, total).Trim(), null);
    }
}
