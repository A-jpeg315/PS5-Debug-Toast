using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PS5DebugToast
{
    internal sealed class DiscoveredConsole
    {
        public string Host;
        public string Name;
        public string HostId;
        public string HostType;
        public string SystemVersion;
        public string PowerState;
        public bool HasDdp;
        public bool Elf9021Open;
        public bool Elf9020Open;
        public bool Notify6969Open;
        public bool PayloadMgr8084Open;
        public bool FtpOpen;
        public int FtpPort;
        public bool FromPs5Upload;

        public DiscoveredConsole(string host)
        {
            Host = host ?? "";
            Name = "";
            HostId = "";
            HostType = "PS5";
            SystemVersion = "";
            PowerState = "Unknown";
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

        public string ServicesSummary
        {
            get
            {
                List<string> parts = new List<string>();
                if (HasDdp) { parts.Add("DDP:" + PowerState); }
                if (Notify6969Open) { parts.Add("Notify:6969"); }
                if (Elf9021Open) { parts.Add("elfldr:9021"); }
                if (Elf9020Open) { parts.Add("elfldr:9020"); }
                if (PayloadMgr8084Open) { parts.Add("PldMgr:8084"); }
                if (FtpOpen) { parts.Add("FTP:" + FtpPort.ToString()); }
                if (FromPs5Upload) { parts.Add("PS5Upload"); }
                return parts.Count > 0 ? string.Join("  ·  ", parts.ToArray()) : "No active services detected";
            }
        }
    }

    internal sealed class ServiceProbeResult
    {
        public string Key;
        public string Label;
        public string PortText;
        public bool Online;
        public int LatencyMs;
        public string Detail;

        public ServiceProbeResult(string key, string label, string portText, bool online, int latencyMs, string detail)
        {
            Key = key;
            Label = label;
            PortText = portText;
            Online = online;
            LatencyMs = latencyMs;
            Detail = detail ?? "";
        }
    }

    internal sealed class ConsoleHealthReport
    {
        public string Host;
        public string ConsoleName;
        public string PowerState;
        public string SystemVersion;
        public bool DdpAwake;
        public bool Elf9021Open;
        public bool Elf9020Open;
        public bool Notify6969Open;
        public bool PayloadMgr8084Open;
        public bool FtpOpen;
        public bool Ps5UploadOnline;
        public string Ps5UploadVersion;
        public string RecommendedTransport;
        public string Summary;
        public List<ServiceProbeResult> Services = new List<ServiceProbeResult>();
    }

    internal static class Ps5LanDiscovery
    {
        private const int DdpPort = 9302;
        private const string DdpSearchPacket = "SRCH * HTTP/1.1\r\ndevice-discovery-protocol-version:00030010\r\n\r\n";

        public static List<DiscoveredConsole> DiscoverAll(string engineUrl, bool allowLanEngine, bool includeSubnetSweep, Action<string> progress)
        {
            Dictionary<string, DiscoveredConsole> found = new Dictionary<string, DiscoveredConsole>(StringComparer.OrdinalIgnoreCase);
            object foundLock = new object();

            if (progress != null) { progress("Sending PS5 DDP UDP :9302 broadcast..."); }
            List<DiscoveredConsole> ddpList = DiscoverViaDdp(900);
            lock (foundLock)
            {
                for (int i = 0; i < ddpList.Count; i++)
                {
                    DiscoveredConsole dc = ddpList[i];
                    found[dc.Host] = dc;
                }
            }

            if (includeSubnetSweep)
            {
                List<string> prefixes = GetLocalIpv4Slash24Prefixes();
                if (prefixes.Count > 0)
                {
                    if (progress != null)
                    {
                        progress(string.Format("Sweeping {0} subnet(s) for :9021 / :9020 / :6969 / :8084...", prefixes.Count));
                    }
                    SweepSubnetsForPs5Ports(prefixes, found, foundLock);
                }
            }

            // Enrich any DDP-discovered hosts with open TCP ports
            List<string> ddpHosts = new List<string>();
            lock (foundLock)
            {
                foreach (KeyValuePair<string, DiscoveredConsole> kv in found)
                {
                    if (kv.Value.HasDdp && !kv.Value.Elf9021Open && !kv.Value.Elf9020Open && !kv.Value.Notify6969Open)
                    {
                        ddpHosts.Add(kv.Key);
                    }
                }
            }
            for (int i = 0; i < ddpHosts.Count; i++)
            {
                string h = ddpHosts[i];
                int dummy;
                bool p9021 = TcpPortOpen(h, 9021, 300, out dummy);
                bool p9020 = TcpPortOpen(h, 9020, 300, out dummy);
                bool p6969 = TcpPortOpen(h, 6969, 300, out dummy);
                bool p8084 = TcpPortOpen(h, 8084, 300, out dummy);
                bool p2121 = TcpPortOpen(h, 2121, 250, out dummy);
                bool p1337 = !p2121 && TcpPortOpen(h, 1337, 250, out dummy);
                lock (foundLock)
                {
                    DiscoveredConsole dc;
                    if (found.TryGetValue(h, out dc))
                    {
                        dc.Elf9021Open = p9021;
                        dc.Elf9020Open = p9020;
                        dc.Notify6969Open = p6969;
                        dc.PayloadMgr8084Open = p8084;
                        if (p2121) { dc.FtpOpen = true; dc.FtpPort = 2121; }
                        else if (p1337) { dc.FtpOpen = true; dc.FtpPort = 1337; }
                    }
                }
            }

            // Optional enrichment from PS5Upload engine if reachable (never required)
            if (!string.IsNullOrEmpty(engineUrl))
            {
                try
                {
                    List<SavedConsoleEntry> bridgeList = Ps5UploadBridgeTransport.GetConsoles(engineUrl, allowLanEngine, 1200);
                    lock (foundLock)
                    {
                        for (int i = 0; i < bridgeList.Count; i++)
                        {
                            SavedConsoleEntry sc = bridgeList[i];
                            DiscoveredConsole dc;
                            if (!found.TryGetValue(sc.Host, out dc))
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
                catch
                {
                    // Completely optional — ignore when PS5Upload is not running.
                }
            }

            List<DiscoveredConsole> results = new List<DiscoveredConsole>(found.Values);
            results.Sort(delegate(DiscoveredConsole a, DiscoveredConsole b)
            {
                int scoreA = (a.Notify6969Open ? 100 : 0) + (a.Elf9021Open ? 80 : 0) + (a.Elf9020Open ? 60 : 0) + (a.HasDdp ? 40 : 0) + (a.FromPs5Upload ? 20 : 0);
                int scoreB = (b.Notify6969Open ? 100 : 0) + (b.Elf9021Open ? 80 : 0) + (b.Elf9020Open ? 60 : 0) + (b.HasDdp ? 40 : 0) + (b.FromPs5Upload ? 20 : 0);
                if (scoreA != scoreB)
                {
                    return scoreB.CompareTo(scoreA);
                }
                return string.Compare(a.Host, b.Host, StringComparison.OrdinalIgnoreCase);
            });
            return results;
        }

        public static List<DiscoveredConsole> DiscoverViaDdp(int listenMs)
        {
            Dictionary<string, DiscoveredConsole> map = new Dictionary<string, DiscoveredConsole>(StringComparer.OrdinalIgnoreCase);
            byte[] packet = Encoding.ASCII.GetBytes(DdpSearchPacket);

            UdpClient udp = null;
            try
            {
                udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                udp.EnableBroadcast = true;
                udp.Client.ReceiveTimeout = 200;

                // Send global broadcast
                TrySendUdp(udp, packet, IPAddress.Broadcast, DdpPort);

                // Send directed broadcast on every active IPv4 NIC
                List<IPAddress> broadcasts = GetDirectedBroadcastAddresses();
                for (int i = 0; i < broadcasts.Count; i++)
                {
                    TrySendUdp(udp, packet, broadcasts[i], DdpPort);
                }

                Stopwatch sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < listenMs)
                {
                    try
                    {
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] resp = udp.Receive(ref remote);
                        if (resp != null && resp.Length > 0 && remote != null)
                        {
                            string text = Encoding.UTF8.GetString(resp);
                            DiscoveredConsole parsed = ParseDdpResponse(remote.Address.ToString(), text);
                            if (parsed != null)
                            {
                                map[parsed.Host] = parsed;
                            }
                        }
                    }
                    catch (SocketException)
                    {
                        // Timeout slice expired; continue until listenMs elapsed.
                    }
                }
            }
            catch
            {
                // Ignore network errors if UDP broadcast is unavailable.
            }
            finally
            {
                if (udp != null)
                {
                    try { udp.Close(); } catch { }
                }
            }

            return new List<DiscoveredConsole>(map.Values);
        }

        public static DiscoveredConsole ProbeDdpUnicast(string host, int timeoutMs, out int latencyMs)
        {
            latencyMs = 0;
            IPAddress ip;
            if (!IPAddress.TryParse(host, out ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            {
                try
                {
                    IPAddress[] addrs = Dns.GetHostAddresses(host);
                    for (int i = 0; i < addrs.Length; i++)
                    {
                        if (addrs[i].AddressFamily == AddressFamily.InterNetwork)
                        {
                            ip = addrs[i];
                            break;
                        }
                    }
                }
                catch
                {
                    return null;
                }
            }
            if (ip == null)
            {
                return null;
            }

            byte[] packet = Encoding.ASCII.GetBytes(DdpSearchPacket);
            UdpClient udp = null;
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                udp.Client.ReceiveTimeout = timeoutMs;
                udp.Send(packet, packet.Length, new IPEndPoint(ip, DdpPort));
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte[] resp = udp.Receive(ref remote);
                sw.Stop();
                latencyMs = (int)sw.ElapsedMilliseconds;
                if (resp != null && resp.Length > 0)
                {
                    return ParseDdpResponse(ip.ToString(), Encoding.UTF8.GetString(resp));
                }
            }
            catch
            {
                // No DDP answer
            }
            finally
            {
                if (udp != null)
                {
                    try { udp.Close(); } catch { }
                }
            }
            return null;
        }

        public static ConsoleHealthReport ProbeConsoleHealth(string host, int elfPort, int notifyPort, string engineUrl, bool allowLanEngine)
        {
            ConsoleHealthReport report = new ConsoleHealthReport();
            report.Host = host;
            report.ConsoleName = "";
            report.PowerState = "Unknown";
            report.SystemVersion = "";
            report.Ps5UploadVersion = "";

            string cleanHost, err;
            if (!SecurityGuard.ValidateConsoleHost(host, out cleanHost, out err))
            {
                report.Summary = err;
                report.RecommendedTransport = "none";
                return report;
            }
            report.Host = cleanHost;

            int ddpMs = 0, pElfMs = 0, p9020Ms = 0, pNotifyMs = 0, p8084Ms = 0, pFtpMs = 0, pBridgeMs = 0;
            DiscoveredConsole ddpInfo = null;
            bool elfPrimaryOpen = false;
            bool elfAltOpen = false;
            bool notifyOpen = false;
            bool pmOpen = false;
            bool ftpOpen = false;
            int ftpFoundPort = 2121;
            bool bridgeOnline = false;
            string bridgeVer = "";
            string bridgeDetail = "Not running (optional)";

            int altElfPort = (elfPort == 9020) ? 9021 : 9020;
            int remaining = 7;
            ManualResetEvent done = new ManualResetEvent(false);

            Action tickDone = delegate()
            {
                if (Interlocked.Decrement(ref remaining) == 0)
                {
                    done.Set();
                }
            };

            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try { ddpInfo = ProbeDdpUnicast(cleanHost, 650, out ddpMs); } catch { }
                tickDone();
            });
            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try { elfPrimaryOpen = TcpPortOpen(cleanHost, elfPort, 550, out pElfMs); } catch { }
                tickDone();
            });
            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try { elfAltOpen = TcpPortOpen(cleanHost, altElfPort, 550, out p9020Ms); } catch { }
                tickDone();
            });
            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try { notifyOpen = TcpPortOpen(cleanHost, notifyPort, 550, out pNotifyMs); } catch { }
                tickDone();
            });
            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try { pmOpen = TcpPortOpen(cleanHost, 8084, 550, out p8084Ms); } catch { }
                tickDone();
            });
            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                try
                {
                    if (TcpPortOpen(cleanHost, 2121, 500, out pFtpMs))
                    {
                        ftpOpen = true;
                        ftpFoundPort = 2121;
                    }
                    else if (TcpPortOpen(cleanHost, 1337, 500, out pFtpMs))
                    {
                        ftpOpen = true;
                        ftpFoundPort = 1337;
                    }
                }
                catch { }
                tickDone();
            });
            ThreadPool.QueueUserWorkItem(delegate(object s)
            {
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    bridgeVer = Ps5UploadBridgeTransport.GetVersion(engineUrl, allowLanEngine, 1200);
                    bridgeOnline = true;
                    bridgeDetail = "v" + bridgeVer + " (text-only fallback)";
                }
                catch (Exception ex)
                {
                    bridgeDetail = SecurityGuard.SanitizeText(ex.Message, 80);
                }
                sw.Stop();
                pBridgeMs = (int)sw.ElapsedMilliseconds;
                tickDone();
            });

            done.WaitOne(2200);
            done.Dispose();

            if (ddpInfo != null)
            {
                report.ConsoleName = ddpInfo.Name;
                report.PowerState = ddpInfo.PowerState;
                report.SystemVersion = ddpInfo.SystemVersion;
                report.DdpAwake = string.Equals(ddpInfo.PowerState, "Awake", StringComparison.OrdinalIgnoreCase);
            }

            report.Elf9021Open = (elfPort == 9021 && elfPrimaryOpen) || (altElfPort == 9021 && elfAltOpen);
            report.Elf9020Open = (elfPort == 9020 && elfPrimaryOpen) || (altElfPort == 9020 && elfAltOpen);
            report.Notify6969Open = notifyOpen;
            report.PayloadMgr8084Open = pmOpen;
            report.FtpOpen = ftpOpen;
            report.Ps5UploadOnline = bridgeOnline;
            report.Ps5UploadVersion = bridgeVer;

            report.Services.Add(new ServiceProbeResult(
                "ddp",
                "PS5 Discovery (DDP)",
                "UDP 9302",
                ddpInfo != null,
                ddpMs,
                ddpInfo != null
                    ? string.Format("{0}{1}", ddpInfo.PowerState, string.IsNullOrEmpty(ddpInfo.SystemVersion) ? "" : " · FW " + ddpInfo.SystemVersion)
                    : "No UDP response"));

            report.Services.Add(new ServiceProbeResult(
                "notify",
                "Persistent Notify",
                "TCP " + notifyPort.ToString(),
                notifyOpen,
                pNotifyMs,
                notifyOpen ? "Fastest (<10ms) · JSON listener" : "Not loaded (optional)"));

            report.Services.Add(new ServiceProbeResult(
                "elf_primary",
                "ELF Loader (Primary)",
                "TCP " + elfPort.ToString(),
                elfPrimaryOpen,
                pElfMs,
                elfPrimaryOpen ? "Ready · Native cxml:// icons!" : "Closed (run jailbreak / elfldr)"));

            report.Services.Add(new ServiceProbeResult(
                "elf_alt",
                "ELF Loader (Alt)",
                "TCP " + altElfPort.ToString(),
                elfAltOpen,
                p9020Ms,
                elfAltOpen ? "Ready · Fallback loader" : "Closed"));

            report.Services.Add(new ServiceProbeResult(
                "pldmgr",
                "Payload Manager",
                "TCP 8084",
                pmOpen,
                p8084Ms,
                pmOpen ? "Web UI reachable" : "Not running"));

            report.Services.Add(new ServiceProbeResult(
                "ftp",
                "FTP Server",
                ftpOpen ? ("TCP " + ftpFoundPort.ToString()) : "2121/1337",
                ftpOpen,
                pFtpMs,
                ftpOpen ? "Online" : "Closed"));

            report.Services.Add(new ServiceProbeResult(
                "ps5upload",
                "PS5Upload Engine",
                "HTTP 19113",
                bridgeOnline,
                pBridgeMs,
                bridgeDetail));

            if (notifyOpen)
            {
                report.RecommendedTransport = "tcp_notify";
                report.Summary = string.Format("Standalone Notify :{0} online on {1}", notifyPort, cleanHost);
            }
            else if (elfPrimaryOpen || elfAltOpen)
            {
                int readyPort = elfPrimaryOpen ? elfPort : altElfPort;
                report.RecommendedTransport = "elfldr";
                report.Summary = string.Format("Standalone ELF :{0} ready on {1} (native icons!)", readyPort, cleanHost);
            }
            else if (bridgeOnline)
            {
                report.RecommendedTransport = "ps5upload";
                report.Summary = string.Format("Direct ports closed; PS5Upload v{0} fallback ready (text-only)", bridgeVer);
            }
            else if (ddpInfo != null && string.Equals(ddpInfo.PowerState, "Standby", StringComparison.OrdinalIgnoreCase))
            {
                report.RecommendedTransport = "none";
                report.Summary = string.Format("{0} is in Rest Mode (Standby)", string.IsNullOrEmpty(ddpInfo.Name) ? cleanHost : ddpInfo.Name);
            }
            else
            {
                report.RecommendedTransport = "none";
                report.Summary = string.Format("PS5 {0} unreachable (enable elfldr :9021 or Notify :6969)", cleanHost);
            }

            return report;
        }

        public static bool TcpPortOpen(string host, int port, int timeoutMs, out int latencyMs)
        {
            latencyMs = 0;
            TcpClient client = new TcpClient();
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                bool signaled = ar.AsyncWaitHandle.WaitOne(timeoutMs, false);
                if (!signaled || !client.Connected)
                {
                    return false;
                }
                client.EndConnect(ar);
                sw.Stop();
                latencyMs = (int)sw.ElapsedMilliseconds;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static DiscoveredConsole ParseDdpResponse(string host, string responseText)
        {
            if (string.IsNullOrEmpty(responseText))
            {
                return null;
            }
            DiscoveredConsole dc = new DiscoveredConsole(host);
            dc.HasDdp = true;

            string[] lines = responseText.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 0)
            {
                string status = lines[0];
                if (status.IndexOf("200", StringComparison.Ordinal) >= 0)
                {
                    dc.PowerState = "Awake";
                }
                else if (status.IndexOf("620", StringComparison.Ordinal) >= 0)
                {
                    dc.PowerState = "Standby";
                }
            }
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                string k = lines[i].Substring(0, colon).Trim().ToLowerInvariant();
                string v = SecurityGuard.SanitizeText(lines[i].Substring(colon + 1).Trim(), 64);
                if (k == "host-name") { dc.Name = v; }
                else if (k == "host-id") { dc.HostId = v; }
                else if (k == "host-type") { dc.HostType = v; }
                else if (k == "system-version") { dc.SystemVersion = FormatPs5Fw(v); }
            }
            if (dc.HostType.IndexOf("PS4", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return null;
            }
            return dc;
        }

        private static string FormatPs5Fw(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }
            // Sony sends e.g. 09600000 -> 9.60
            if (raw.Length >= 4)
            {
                int major, minor;
                if (int.TryParse(raw.Substring(0, 2), out major) && int.TryParse(raw.Substring(2, 2), out minor))
                {
                    return string.Format("{0}.{1:00}", major, minor);
                }
            }
            return raw;
        }

        private static void SweepSubnetsForPs5Ports(List<string> prefixes, Dictionary<string, DiscoveredConsole> found, object foundLock)
        {
            List<string> targets = new List<string>();
            for (int p = 0; p < prefixes.Count; p++)
            {
                string prefix = prefixes[p];
                for (int i = 1; i <= 254; i++)
                {
                    targets.Add(prefix + "." + i.ToString());
                }
            }
            if (targets.Count == 0)
            {
                return;
            }

            const int MaxConcurrency = 48;
            int nextIndex = -1;
            ManualResetEvent allDone = new ManualResetEvent(false);
            int activeWorkers = Math.Min(MaxConcurrency, targets.Count);

            for (int w = 0; w < activeWorkers; w++)
            {
                ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    try
                    {
                        while (true)
                        {
                            int idx = Interlocked.Increment(ref nextIndex);
                            if (idx >= targets.Count)
                            {
                                break;
                            }
                            string ip = targets[idx];
                            int ms;
                            bool p9021 = TcpPortOpen(ip, 9021, 240, out ms);
                            bool p6969 = TcpPortOpen(ip, 6969, 240, out ms);
                            bool p9020 = false;
                            bool p8084 = false;
                            if (p9021 || p6969)
                            {
                                p9020 = TcpPortOpen(ip, 9020, 220, out ms);
                                p8084 = TcpPortOpen(ip, 8084, 220, out ms);
                            }
                            else
                            {
                                p9020 = TcpPortOpen(ip, 9020, 180, out ms);
                                if (p9020)
                                {
                                    p8084 = TcpPortOpen(ip, 8084, 220, out ms);
                                }
                            }
                            if (p9021 || p9020 || p6969 || p8084)
                            {
                                lock (foundLock)
                                {
                                    DiscoveredConsole dc;
                                    if (!found.TryGetValue(ip, out dc))
                                    {
                                        dc = new DiscoveredConsole(ip);
                                        found[ip] = dc;
                                    }
                                    dc.Elf9021Open = dc.Elf9021Open || p9021;
                                    dc.Elf9020Open = dc.Elf9020Open || p9020;
                                    dc.Notify6969Open = dc.Notify6969Open || p6969;
                                    dc.PayloadMgr8084Open = dc.PayloadMgr8084Open || p8084;
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref activeWorkers) == 0)
                        {
                            allDone.Set();
                        }
                    }
                });
            }

            allDone.WaitOne(12000);
            allDone.Dispose();
        }

        private static List<string> GetLocalIpv4Slash24Prefixes()
        {
            List<string> prefixes = new List<string>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }
                    IPInterfaceProperties props = nic.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        IPAddress addr = props.UnicastAddresses[j].Address;
                        if (addr.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }
                        byte[] b = addr.GetAddressBytes();
                        // Only scan RFC1918 LAN ranges
                        bool isLan = (b[0] == 192 && b[1] == 168) ||
                                     (b[0] == 10) ||
                                     (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
                        if (!isLan)
                        {
                            continue;
                        }
                        string prefix = string.Format("{0}.{1}.{2}", b[0], b[1], b[2]);
                        if (!prefixes.Contains(prefix) && prefixes.Count < 2)
                        {
                            prefixes.Add(prefix);
                        }
                    }
                }
            }
            catch
            {
                // Ignore NIC enumeration errors.
            }
            return prefixes;
        }

        private static List<IPAddress> GetDirectedBroadcastAddresses()
        {
            List<IPAddress> list = new List<IPAddress>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    IPInterfaceProperties props = nic.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        UnicastIPAddressInformation uni = props.UnicastAddresses[j];
                        if (uni.Address.AddressFamily != AddressFamily.InterNetwork || uni.IPv4Mask == null)
                        {
                            continue;
                        }
                        byte[] ipBytes = uni.Address.GetAddressBytes();
                        byte[] maskBytes = uni.IPv4Mask.GetAddressBytes();
                        byte[] bcast = new byte[4];
                        for (int k = 0; k < 4; k++)
                        {
                            bcast[k] = (byte)(ipBytes[k] | (byte)~maskBytes[k]);
                        }
                        IPAddress bAddr = new IPAddress(bcast);
                        if (!list.Contains(bAddr))
                        {
                            list.Add(bAddr);
                        }
                    }
                }
            }
            catch
            {
                // Ignore broadcast calculation errors.
            }
            return list;
        }

        private static void TrySendUdp(UdpClient udp, byte[] data, IPAddress target, int port)
        {
            try
            {
                udp.Send(data, data.Length, new IPEndPoint(target, port));
            }
            catch
            {
                // Ignore individual interface send errors.
            }
        }
    }
}
