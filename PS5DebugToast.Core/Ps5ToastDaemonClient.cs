using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PS5DebugToast.Core;

public sealed class DaemonStatus
{
    public bool Online { get; set; }
    public string DaemonName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public int Port { get; set; }
    public int LatencyMs { get; set; }
    public bool SupportsOrbisIcon { get; set; }
    public bool SupportsInteractive { get; set; }
    public bool SupportsShutdown { get; set; }
    public string RawMessage { get; set; } = string.Empty;
}

internal readonly record struct TcpLineReply(bool TimedOut, bool IoError, string? Line);

public static class Ps5ToastDaemonClient
{
    public const int DefaultConnectTimeoutMs = 1500;
    public const int DefaultPingTimeoutMs = 1200;
    public const int DefaultToastTimeoutMs = 3000;
    public const int DefaultInteractiveTimeoutMs = 4000;
    public const int MaxReplyBytes = 4096;

    private static readonly int[] DeployPingBackoffMs = [150, 250, 400, 600, 800, 1000, 1200];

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
            status.RawMessage = SecurityGuard.SanitizeText(ex.Message, 120);
            return status;
        }

        sw.Stop();
        status.LatencyMs = (int)sw.ElapsedMilliseconds;

        if (reply.TimedOut || reply.IoError || string.IsNullOrWhiteSpace(reply.Line))
        {
            status.RawMessage = reply.TimedOut ? "Timed out" : (reply.IoError ? "Connection error" : "No response");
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
                if (root.TryGetProperty("capabilities", out JsonElement capsEl) && capsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement cap in capsEl.EnumerateArray())
                    {
                        if (cap.ValueKind != JsonValueKind.String) continue;
                        string? c = cap.GetString();
                        if (c == "orbis_icon") status.SupportsOrbisIcon = true;
                        else if (c == "interactive_toast") status.SupportsInteractive = true;
                        else if (c == "shutdown") status.SupportsShutdown = true;
                    }
                }
            }
        }
        catch
        {
            status.Online = false;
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

    public static async Task<ToastResult> DeployDaemonElfAsync(
        string host,
        int elfPort,
        int notifyPort,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        PayloadFileInfo info = PayloadLocator.LoadDaemonElf();
        var result = new ToastResult
        {
            TransportUsed = $"Deploy -> ELF:{elfPort}",
            SupportsNativeIcon = true
        };

        // Warn/prefer :9021 (elfldr) over hijacked-thread :9020 loader
        int targetPort = elfPort;
        string? portWarning = null;
        if (targetPort == 9020)
        {
            if (await Ps5LanDiscovery.TcpPortOpenAsync(host, 9021, 450, ct).ConfigureAwait(false))
            {
                targetPort = 9021;
                result.TransportUsed = "Deploy -> ELF:9021";
            }
            else
            {
                portWarning = "Deploying to :9020 (hijacked-thread loader). Prefer elfldr on :9021 for persistent daemons.";
            }
        }

        // Send ELF bytes with explicit write + EOF read timeouts (ps5_toastd detaches stdio right after listen())
        try
        {
            using var client = new TcpClient { NoDelay = true };
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connectCts.CancelAfter(3000);
            await client.ConnectAsync(host, targetPort, connectCts.Token).ConfigureAwait(false);

            using NetworkStream stream = client.GetStream();
            using var writeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            writeCts.CancelAfter(6000);
            await stream.WriteAsync(info.Bytes, writeCts.Token).ConfigureAwait(false);
            await stream.FlushAsync(writeCts.Token).ConfigureAwait(false);
            try { client.Client.Shutdown(SocketShutdown.Send); } catch { }

            try
            {
                byte[] buf = new byte[512];
                using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                readCts.CancelAfter(1500);
                int read = await stream.ReadAsync(buf, readCts.Token).ConfigureAwait(false);
                if (read > 0)
                {
                    string txt = SecurityGuard.SanitizeText(Encoding.UTF8.GetString(buf, 0, read), 200);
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
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Continue to ping verification.
            }
            catch (IOException)
            {
                // Expected if loader closes socket immediately.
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
            result.Err = $"Failed pushing {info.FileName} to {host}:{targetPort}: {ex.Message}";
            return result;
        }

        // Progressive backoff ping: covers elfldr spawn + prior-instance teardown (~4.4 s total)
        foreach (int delayMs in DeployPingBackoffMs)
        {
            await Task.Delay(delayMs, ct).ConfigureAwait(false);
            DaemonStatus ping = await PingAsync(host, notifyPort, 700, ct).ConfigureAwait(false);
            if (ping.Online)
            {
                sw.Stop();
                result.Ok = true;
                result.LatencyMs = (int)sw.ElapsedMilliseconds;
                result.RawBody = $"Deployed ps5_toastd v{ping.Version} ({info.SizeFormatted}) on :{notifyPort}";
                result.IconWarning = portWarning ?? string.Empty;
                return result;
            }
        }

        sw.Stop();
        result.Ok = true;
        result.LatencyMs = (int)sw.ElapsedMilliseconds;
        result.IconWarning = portWarning
            ?? $"Pushed {info.SizeFormatted} to :{targetPort}, but :{notifyPort} did not answer ping yet. Re-probe shortly.";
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
        using var client = new TcpClient { NoDelay = true };
        using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            connectCts.CancelAfter(connectTimeoutMs);
            await client.ConnectAsync(host, port, connectCts.Token).ConfigureAwait(false);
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
            return new TcpLineReply(true, false, null);
        }
        catch (IOException)
        {
            return new TcpLineReply(false, true, null);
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
                return new TcpLineReply(true, false, null);
            }
            catch (IOException)
            {
                return new TcpLineReply(false, true, null);
            }

            if (read == 0)
            {
                break;
            }

            int nl = Array.IndexOf(buf, (byte)'\n', total, read);
            if (nl >= 0)
            {
                string line = Encoding.UTF8.GetString(buf, 0, nl).TrimEnd('\r').Trim();
                return new TcpLineReply(false, false, line);
            }
            total += read;
        }

        if (total == 0)
        {
            return new TcpLineReply(false, false, null);
        }
        return new TcpLineReply(false, false, Encoding.UTF8.GetString(buf, 0, total).Trim());
    }
}
