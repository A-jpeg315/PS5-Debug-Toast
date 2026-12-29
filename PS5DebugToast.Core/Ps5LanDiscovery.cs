using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace PS5DebugToast.Core;

public sealed class DiscoveredConsole
{
    public string Host { get; set; }
    public string Name { get; set; } = string.Empty;
    public string HostId { get; set; } = string.Empty;
    public string HostType { get; set; } = "PS5";
    public string SystemVersion { get; set; } = string.Empty;
    public string PowerState { get; set; } = "Unknown";
    public bool HasDdp { get; set; }
    public bool DaemonOnline { get; set; }
    public string DaemonVersion { get; set; } = string.Empty;
    public bool Elf9021Open { get; set; }
    public bool Elf9020Open { get; set; }
    public bool Notify6969Open { get; set; }
    public bool PayloadMgr8084Open { get; set; }
    public bool FtpOpen { get; set; }
    public int FtpPort { get; set; }
    public bool FromPs5Upload { get; set; }

    public DiscoveredConsole(string host) => Host = host;

    public string DisplayText =>
        !string.IsNullOrEmpty(Name) && !string.Equals(Name, Host, StringComparison.OrdinalIgnoreCase)
            ? $"{Name} ({Host})"
            : Host;

    public string ServicesSummary
    {
        get
        {
            var parts = new List<string>();
            if (DaemonOnline) parts.Add($"ps5_toastd v{DaemonVersion}");
            else if (Notify6969Open) parts.Add("Notify:6969");
            if (Elf9021Open) parts.Add("elfldr:9021");
            if (Elf9020Open) parts.Add("elfldr:9020");
            if (PayloadMgr8084Open) parts.Add("PldMgr:8084");
            if (FtpOpen) parts.Add($"FTP:{FtpPort}");
            if (HasDdp) parts.Add($"DDP:{PowerState}");
            if (FromPs5Upload) parts.Add("PS5Upload");
            return parts.Count > 0 ? string.Join(" · ", parts) : "No active services detected";
        }
    }
}

public sealed class ServiceProbeResult
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string PortText { get; init; } = string.Empty;
    public bool Online { get; init; }
    public int LatencyMs { get; init; }
    public string Detail { get; init; } = string.Empty;
    public string StatusText => Online ? (LatencyMs > 0 ? $"Online ({LatencyMs} ms)" : "Online") : "Offline";

    public ServiceProbeResult() { }

    public ServiceProbeResult(string key, string label, string portText, bool online, int latencyMs, string detail)
    {
        Key = key;
        Label = label;
        PortText = portText;
        Online = online;
        LatencyMs = latencyMs;
        Detail = detail;
    }
}

public sealed class ConsoleHealthReport
{
    public string Host { get; set; } = string.Empty;
    public string ConsoleName { get; set; } = string.Empty;
    public string PowerState { get; set; } = "Unknown";
    public string SystemVersion { get; set; } = string.Empty;
    public bool DdpAwake { get; set; }
    public bool DaemonOnline { get; set; }
    public string DaemonVersion { get; set; } = string.Empty;
    public bool DaemonInteractive { get; set; }
    public string DaemonFwVersion { get; set; } = string.Empty;
    public int DaemonPid { get; set; }
    public string DaemonRestMode { get; set; } = string.Empty;
    public int DaemonResumes { get; set; }
    public bool DaemonKstuffLoaded { get; set; }
    public bool DaemonKstuffResumeGate { get; set; }
    public bool DaemonShadowMountLoaded { get; set; }
    public List<string> DaemonCompanions { get; set; } = [];
    public List<string> DaemonConflicts { get; set; } = [];
    public bool Elf9021Open { get; set; }
    public bool Elf9020Open { get; set; }
    public bool Notify6969Open { get; set; }
    public bool PayloadMgr8084Open { get; set; }
    public bool FtpOpen { get; set; }
    public bool Ps5UploadOnline { get; set; }
    public string Ps5UploadVersion { get; set; } = string.Empty;
    public string RecommendedTransport { get; set; } = "Offline";
    public bool SupportsNativeIcons => DaemonOnline || Elf9021Open || Elf9020Open;
    public string Summary { get; set; } = "Not probed yet";
    public List<ServiceProbeResult> Services { get; set; } = [];
}

public static class Ps5LanDiscovery
{
    private const int DdpPort = 9302;
    private const int MaxDdpPacketBytes = 4096;
    private const string DdpSearchPacket = "SRCH * HTTP/1.1\r\ndevice-discovery-protocol-version:00030010\r\n\r\n";

    private static readonly string[] IgnoredLinuxNicPrefixes =
    [
        "docker", "veth", "br-", "virbr", "podman", "cni", "flannel", "wg", "tailscale", "zt", "tun", "tap"
    ];

    public static async Task<bool> TcpPortOpenAsync(string host, int port, int timeoutMs, CancellationToken ct = default)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);
            IPAddress targetIp = await SecurityGuard.ResolveHomeNetworkAddressAsync(host, timeoutCts.Token).ConfigureAwait(false);
            using var client = new TcpClient(targetIp.AddressFamily);
            await client.ConnectAsync(targetIp, port, timeoutCts.Token).ConfigureAwait(false);
            return client.Connected;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<(bool Open, int LatencyMs)> ProbeTcpAsync(string host, int port, int timeoutMs, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        bool open = await TcpPortOpenAsync(host, port, timeoutMs, ct).ConfigureAwait(false);
        sw.Stop();
        return (open, (int)sw.ElapsedMilliseconds);
    }

    public static async Task<ConsoleHealthReport> ProbeConsoleHealthAsync(
        string host,
        int elfPort,
        int notifyPort,
        string? engineUrl,
        bool allowLanEngine,
        CancellationToken ct = default)
    {
        var report = new ConsoleHealthReport { Host = host };
        int altPort = elfPort == 9020 ? 9021 : 9020;

        Task<DiscoveredConsole?> ddpTask = ProbeDdpUnicastAsync(host, 650, ct);
        Task<(bool Open, int LatencyMs)> notifyTask = ProbeTcpAsync(host, notifyPort, 450, ct);
        Task<(bool Open, int LatencyMs)> elfPrimaryTask = ProbeTcpAsync(host, elfPort, 450, ct);
        Task<(bool Open, int LatencyMs)> elfAltTask = ProbeTcpAsync(host, altPort, 400, ct);
        Task<(bool Open, int LatencyMs)> pldTask = ProbeTcpAsync(host, 8084, 350, ct);
        Task<(bool Open, int LatencyMs)> ftp2121Task = ProbeTcpAsync(host, 2121, 300, ct);
        Task<string?> bridgeTask = ProbeBridgeVersionAsync(engineUrl, allowLanEngine, ct);

        await Task.WhenAll(ddpTask, notifyTask, elfPrimaryTask, elfAltTask, pldTask, ftp2121Task, bridgeTask).ConfigureAwait(false);

        DiscoveredConsole? ddp = await ddpTask.ConfigureAwait(false);
        if (ddp != null)
        {
            report.DdpAwake = string.Equals(ddp.PowerState, "Awake", StringComparison.OrdinalIgnoreCase);
            report.PowerState = ddp.PowerState;
            report.ConsoleName = ddp.Name;
            report.SystemVersion = ddp.SystemVersion;
        }

        var notifyRes = await notifyTask.ConfigureAwait(false);
        report.Notify6969Open = notifyRes.Open;
        string notifyDetail = "Closed";
        if (notifyRes.Open)
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(host, notifyPort, 800, ct).ConfigureAwait(false);
            if (ping.Online)
            {
                report.DaemonOnline = true;
                report.DaemonVersion = ping.Version;
                report.DaemonInteractive = ping.SupportsInteractive;
                report.DaemonFwVersion = ping.FwVersion;
                report.DaemonPid = ping.Pid;
                report.DaemonRestMode = ping.RestMode;
                report.DaemonResumes = ping.Resumes;
                report.DaemonKstuffLoaded = ping.KstuffLoaded;
                report.DaemonKstuffResumeGate = ping.KstuffResumeGate;
                report.DaemonShadowMountLoaded = ping.ShadowMountLoaded;
                report.DaemonCompanions = [.. ping.Companions];
                report.DaemonConflicts = [.. ping.Conflicts];
                if (string.IsNullOrEmpty(report.SystemVersion) && !string.IsNullOrEmpty(ping.FwVersion) && ping.FwVersion != "unknown")
                {
                    report.SystemVersion = ping.FwVersion;
                }
                notifyDetail = ping.SupportsInteractive
                    ? $"ps5_toastd v{ping.Version} · Native + Interactive"
                    : $"ps5_toastd v{ping.Version} · Native icons";
                if (!string.IsNullOrEmpty(ping.FwVersion) && ping.FwVersion != "unknown")
                {
                    notifyDetail += $" · FW {ping.FwVersion}";
                }
                if (ping.Conflicts.Count > 0)
                {
                    notifyDetail += $" · Conflicts: {string.Join(", ", ping.Conflicts)}";
                }
            }
            else
            {
                notifyDetail = "Generic TCP listener (stock text-only)";
            }
        }

        var elfP = await elfPrimaryTask.ConfigureAwait(false);
        var elfA = await elfAltTask.ConfigureAwait(false);
        // Explicitly attribute by actual port number (handles custom elfPort like 9022 accurately)
        if (elfPort == 9021) report.Elf9021Open = elfP.Open;
        else if (elfPort == 9020) report.Elf9020Open = elfP.Open;
        if (altPort == 9021) report.Elf9021Open = elfA.Open;
        else if (altPort == 9020) report.Elf9020Open = elfA.Open;

        var pldRes = await pldTask.ConfigureAwait(false);
        report.PayloadMgr8084Open = pldRes.Open;

        var ftpRes = await ftp2121Task.ConfigureAwait(false);
        report.FtpOpen = ftpRes.Open;

        string? bridgeVer = await bridgeTask.ConfigureAwait(false);
        if (!string.IsNullOrEmpty(bridgeVer))
        {
            report.Ps5UploadOnline = true;
            report.Ps5UploadVersion = bridgeVer;
        }

        string bridgePortText = "HTTP";
        if (!string.IsNullOrWhiteSpace(engineUrl) && Uri.TryCreate(engineUrl, UriKind.Absolute, out Uri? bUri))
        {
            bridgePortText = $"{bUri.Scheme.ToUpperInvariant()} :{bUri.Port}";
        }

        report.Services.Add(new ServiceProbeResult("daemon", "ps5_toastd / Notify", $"TCP :{notifyPort}", report.Notify6969Open, notifyRes.LatencyMs, notifyDetail));
        report.Services.Add(new ServiceProbeResult("elf_p", "ELF Loader (Primary)", $"TCP :{elfPort}", elfP.Open, elfP.LatencyMs, elfP.Open ? "Ready for deploy & one-shot cxml:// icons" : "Closed"));
        report.Services.Add(new ServiceProbeResult("elf_a", "ELF Loader (Alt)", $"TCP :{altPort}", elfA.Open, elfA.LatencyMs, elfA.Open ? "Alternate loader ready" : "Closed"));
        report.Services.Add(new ServiceProbeResult("ddp", "PS5 DDP Discovery", "UDP :9302", ddp != null, 0, ddp != null ? $"{ddp.PowerState} · FW {(string.IsNullOrEmpty(ddp.SystemVersion) ? "?" : ddp.SystemVersion)}" : "No reply"));
        report.Services.Add(new ServiceProbeResult("pld", "Payload Manager", "TCP :8084", report.PayloadMgr8084Open, pldRes.LatencyMs, report.PayloadMgr8084Open ? "Autoload storage available" : "Closed"));
        report.Services.Add(new ServiceProbeResult("ftp", "PS5 FTP Server", "TCP :2121", report.FtpOpen, ftpRes.LatencyMs, report.FtpOpen ? "Icon upload ready" : "Closed"));
        report.Services.Add(new ServiceProbeResult("bridge", "PS5Upload Bridge", bridgePortText, report.Ps5UploadOnline, 0, report.Ps5UploadOnline ? $"v{report.Ps5UploadVersion} (text-only fallback)" : "Not running (optional)"));

        if (report.DaemonOnline)
        {
            report.RecommendedTransport = $"ps5_toastd v{report.DaemonVersion} (:{notifyPort})";
            report.Summary = report.DaemonInteractive
                ? $"Daemon v{report.DaemonVersion} live · Native icons + Interactive buttons"
                : $"Daemon v{report.DaemonVersion} live · Native icons ready";
            if (report.DaemonConflicts.Count > 0)
            {
                report.Summary += $" · ⚠ Conflicts: {string.Join(", ", report.DaemonConflicts)}";
            }
        }
        else if (report.Notify6969Open)
        {
            report.RecommendedTransport = $"Notify (:{notifyPort})";
            report.Summary = $"TCP :{notifyPort} listener open (deploy ps5_toastd.elf for full features)";
        }
        else if (elfP.Open && elfPort == 9021 || report.Elf9021Open)
        {
            report.RecommendedTransport = "ELF :9021 (Native Icons)";
            report.Summary = "elfldr :9021 ready · Deploy ps5_toastd.elf for <10 ms + Interactive";
        }
        else if (elfP.Open)
        {
            report.RecommendedTransport = $"ELF :{elfPort} (Native Icons)";
            report.Summary = $"Loader :{elfPort} ready · One-shot native icons available";
        }
        else if (report.Elf9020Open)
        {
            report.RecommendedTransport = "ELF :9020 (Native Icons)";
            report.Summary = "elfldr :9020 ready · One-shot native icons available";
        }
        else if (report.Ps5UploadOnline)
        {
            report.RecommendedTransport = "PS5Upload (Text-Only)";
            report.Summary = $"Direct ports closed · PS5Upload v{report.Ps5UploadVersion} fallback (text-only)";
        }
        else
        {
            report.RecommendedTransport = "Offline";
            report.Summary = "No PS5 services reachable — power on PS5 with elfldr active";
        }

        return report;
    }

    public static async Task<List<DiscoveredConsole>> DiscoverAllAsync(
        string? engineUrl,
        bool allowLanEngine,
        int notifyPort,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var found = new Dictionary<string, DiscoveredConsole>(StringComparer.OrdinalIgnoreCase);
        var gate = new Lock();

        progress?.Report("Broadcasting PS5 DDP UDP :9302...");
        List<DiscoveredConsole> ddp = await DiscoverViaDdpAsync(850, ct).ConfigureAwait(false);
        lock (gate)
        {
            foreach (DiscoveredConsole dc in ddp)
            {
                found[dc.Host] = dc;
            }
        }

        List<string> prefixes = GetLocalIpv4Slash24Prefixes();
        if (prefixes.Count > 0)
        {
            progress?.Report($"Sweeping {prefixes.Count} subnet(s) for :9021, :9020, :{notifyPort}, :8084...");
            await SweepSubnetsAsync(prefixes, notifyPort, found, gate, ct).ConfigureAwait(false);
        }

        // Enrich any discovered consoles concurrently with live daemon ping
        List<DiscoveredConsole> snapshot;
        lock (gate)
        {
            snapshot = [.. found.Values];
        }
        await Task.WhenAll(snapshot.Where(dc => dc.Notify6969Open).Select(async dc =>
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(dc.Host, notifyPort, 500, ct).ConfigureAwait(false);
            if (ping.Online)
            {
                dc.DaemonOnline = true;
                dc.DaemonVersion = ping.Version;
            }
        })).ConfigureAwait(false);

        if (!string.IsNullOrEmpty(engineUrl))
        {
            try
            {
                List<SavedConsoleEntry> bridgeList = await Ps5UploadBridgeTransport
                    .GetConsolesAsync(engineUrl, allowLanEngine, ct)
                    .ConfigureAwait(false);
                lock (gate)
                {
                    foreach (SavedConsoleEntry sc in bridgeList)
                    {
                        if (!found.TryGetValue(sc.Host, out DiscoveredConsole? dc))
                        {
                            dc = new DiscoveredConsole(sc.Host);
                            found[sc.Host] = dc;
                        }
                        if (string.IsNullOrEmpty(dc.Name) && !string.IsNullOrEmpty(sc.Name))
                        {
                            dc.Name = sc.Name;
                        }
                        dc.FromPs5Upload = true;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Optional enrichment only.
            }
        }

        List<DiscoveredConsole> results;
        lock (gate)
        {
            results = [.. found.Values];
        }

        results.Sort((a, b) =>
        {
            int scoreA = (a.DaemonOnline ? 140 : 0) + (a.Notify6969Open ? 100 : 0) + (a.Elf9021Open ? 80 : 0) + (a.Elf9020Open ? 60 : 0) + (a.HasDdp ? 40 : 0) + (a.FromPs5Upload ? 20 : 0);
            int scoreB = (b.DaemonOnline ? 140 : 0) + (b.Notify6969Open ? 100 : 0) + (b.Elf9021Open ? 80 : 0) + (b.Elf9020Open ? 60 : 0) + (b.HasDdp ? 40 : 0) + (b.FromPs5Upload ? 20 : 0);
            return scoreA != scoreB ? scoreB.CompareTo(scoreA) : string.Compare(a.Host, b.Host, StringComparison.OrdinalIgnoreCase);
        });

        return results;
    }

    private static async Task<string?> ProbeBridgeVersionAsync(string? engineUrl, bool allowLanEngine, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(engineUrl))
        {
            return null;
        }
        try
        {
            return await Ps5UploadBridgeTransport.GetVersionAsync(engineUrl, allowLanEngine, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<List<DiscoveredConsole>> DiscoverViaDdpAsync(int listenMs, CancellationToken ct)
    {
        var map = new Dictionary<string, DiscoveredConsole>(StringComparer.OrdinalIgnoreCase);
        byte[] packet = Encoding.ASCII.GetBytes(DdpSearchPacket);

        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        try
        {
            await udp.SendAsync(packet, new IPEndPoint(IPAddress.Broadcast, DdpPort), ct).ConfigureAwait(false);
            foreach (IPAddress bcast in GetDirectedBroadcastAddresses())
            {
                try
                {
                    await udp.SendAsync(packet, new IPEndPoint(bcast, DdpPort), ct).ConfigureAwait(false);
                }
                catch { }
            }

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < listenMs && !ct.IsCancellationRequested)
            {
                int rem = Math.Max(80, listenMs - (int)sw.ElapsedMilliseconds);
                using var sliceCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                sliceCts.CancelAfter(rem);
                try
                {
                    UdpReceiveResult resp = await udp.ReceiveAsync(sliceCts.Token).ConfigureAwait(false);
                    if (resp.Buffer.Length > MaxDdpPacketBytes) continue;
                    string text = Encoding.UTF8.GetString(resp.Buffer);
                    DiscoveredConsole? parsed = ParseDdpResponse(resp.RemoteEndPoint.Address.ToString(), text);
                    if (parsed != null)
                    {
                        map[parsed.Host] = parsed;
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // UDP broadcast unavailable.
        }
        return [.. map.Values];
    }

    private static async Task<DiscoveredConsole?> ProbeDdpUnicastAsync(string host, int timeoutMs, CancellationToken ct)
    {
        try
        {
            IPAddress ip = await SecurityGuard.ResolveHomeNetworkAddressAsync(host, ct).ConfigureAwait(false);
            if (ip.AddressFamily != AddressFamily.InterNetwork)
            {
                return null;
            }

            byte[] packet = Encoding.ASCII.GetBytes(DdpSearchPacket);
            using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
            await udp.SendAsync(packet, new IPEndPoint(ip, DdpPort), ct).ConfigureAwait(false);

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs && !ct.IsCancellationRequested)
            {
                int rem = Math.Max(50, timeoutMs - (int)sw.ElapsedMilliseconds);
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(rem);
                UdpReceiveResult resp = await udp.ReceiveAsync(timeoutCts.Token).ConfigureAwait(false);
                // Guard against spoofed/stray replies from a different IP
                if (!resp.RemoteEndPoint.Address.Equals(ip) || resp.Buffer.Length > MaxDdpPacketBytes)
                {
                    continue;
                }
                return ParseDdpResponse(ip.ToString(), Encoding.UTF8.GetString(resp.Buffer));
            }
            return null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static async Task SweepSubnetsAsync(
        List<string> prefixes,
        int notifyPort,
        Dictionary<string, DiscoveredConsole> found,
        Lock gate,
        CancellationToken ct)
    {
        var hosts = new List<string>();
        foreach (string prefix in prefixes)
        {
            for (int i = 1; i <= 254; i++)
            {
                hosts.Add($"{prefix}.{i}");
            }
        }

        await Parallel.ForEachAsync(
            hosts,
            new ParallelOptions { MaxDegreeOfParallelism = 48, CancellationToken = ct },
            async (ip, token) =>
            {
                // Probe 4 ports concurrently (4x faster on dead hosts)
                Task<bool> t9021 = TcpPortOpenAsync(ip, 9021, 180, token);
                Task<bool> t9020 = TcpPortOpenAsync(ip, 9020, 180, token);
                Task<bool> tNotify = TcpPortOpenAsync(ip, notifyPort, 180, token);
                Task<bool> t8084 = TcpPortOpenAsync(ip, 8084, 180, token);
                await Task.WhenAll(t9021, t9020, tNotify, t8084).ConfigureAwait(false);

                bool p9021 = await t9021.ConfigureAwait(false);
                bool p9020 = await t9020.ConfigureAwait(false);
                bool pNotify = await tNotify.ConfigureAwait(false);
                bool p8084 = await t8084.ConfigureAwait(false);

                if (!p9021 && !p9020 && !pNotify && !p8084)
                {
                    return;
                }

                bool p2121 = await TcpPortOpenAsync(ip, 2121, 200, token).ConfigureAwait(false);
                lock (gate)
                {
                    if (!found.TryGetValue(ip, out DiscoveredConsole? dc))
                    {
                        dc = new DiscoveredConsole(ip);
                        found[ip] = dc;
                    }
                    dc.Elf9021Open |= p9021;
                    dc.Elf9020Open |= p9020;
                    dc.Notify6969Open |= pNotify;
                    dc.PayloadMgr8084Open |= p8084;
                    if (p2121)
                    {
                        dc.FtpOpen = true;
                        dc.FtpPort = 2121;
                    }
                }
            }).ConfigureAwait(false);
    }

    private static DiscoveredConsole? ParseDdpResponse(string remoteIp, string text)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.Contains("host-", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var dc = new DiscoveredConsole(remoteIp) { HasDdp = true };
        string[] lines = text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length > 0)
        {
            if (lines[0].StartsWith("HTTP/1.1 200", StringComparison.OrdinalIgnoreCase)) dc.PowerState = "Awake";
            else if (lines[0].StartsWith("HTTP/1.1 620", StringComparison.OrdinalIgnoreCase)) dc.PowerState = "Standby";
        }

        foreach (string line in lines.Skip(1))
        {
            int idx = line.IndexOf(':');
            if (idx <= 0) continue;
            string key = line[..idx].Trim().ToLowerInvariant();
            string val = line[(idx + 1)..].Trim();
            if (key == "host-name") dc.Name = SecurityGuard.SanitizeText(val, 64);
            else if (key == "host-id") dc.HostId = SecurityGuard.SanitizeText(val, 64);
            else if (key == "host-type") dc.HostType = SecurityGuard.SanitizeText(val, 24);
            else if (key == "system-version") dc.SystemVersion = FormatSystemVersion(val);
        }
        return dc;
    }

    private static string FormatSystemVersion(string raw)
    {
        if (raw.Length >= 4 && raw.All(char.IsAsciiDigit))
        {
            return $"{raw[..2]}.{raw[2..4]}";
        }
        return SecurityGuard.SanitizeText(raw, 24);
    }

    private static bool IsPhysicalLanInterface(NetworkInterface nic)
    {
        if (nic.OperationalStatus != OperationalStatus.Up ||
            nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
        {
            return false;
        }
        string name = nic.Name.ToLowerInvariant();
        return !IgnoredLinuxNicPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static List<IPAddress> GetDirectedBroadcastAddresses()
    {
        var set = new HashSet<IPAddress>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces().Where(IsPhysicalLanInterface))
            {
                foreach (UnicastIPAddressInformation ua in nic.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null)
                    {
                        continue;
                    }
                    byte[] mask = ua.IPv4Mask.GetAddressBytes();
                    if (mask.All(b => b == 0)) continue;
                    byte[] ip = ua.Address.GetAddressBytes();
                    byte[] bcast = new byte[4];
                    for (int i = 0; i < 4; i++)
                    {
                        bcast[i] = (byte)(ip[i] | (mask[i] ^ 0xFF));
                    }
                    set.Add(new IPAddress(bcast));
                }
            }
        }
        catch { }
        return [.. set];
    }

    private static List<string> GetLocalIpv4Slash24Prefixes()
    {
        var prefixes = new List<string>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces().Where(IsPhysicalLanInterface))
            {
                foreach (UnicastIPAddressInformation ua in nic.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }
                    if (!SecurityGuard.IsHomeNetworkAddress(ua.Address, allowDocumentationTestNet: false))
                    {
                        continue;
                    }
                    byte[] b = ua.Address.GetAddressBytes();
                    string p = $"{b[0]}.{b[1]}.{b[2]}";
                    if (!prefixes.Contains(p))
                    {
                        prefixes.Add(p);
                    }
                }
            }
        }
        catch { }
        return prefixes;
    }
}
