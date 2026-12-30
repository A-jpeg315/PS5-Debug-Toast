using System.Net;
using System.Net.Sockets;
using System.Text;
using PS5DebugToast.Core;
using Xunit;

namespace PS5DebugToast.Tests;

public sealed class MockDaemonAndRouterTests
{
    private static int GetUnusedPort()
    {
        using var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    [Fact]
    public async Task PingAsync_ReturnsOfflineOnClosedPortWithoutThrowing()
    {
        int closedPort = GetUnusedPort();
        DaemonStatus st = await Ps5ToastDaemonClient.PingAsync("127.0.0.1", closedPort, 400);
        Assert.False(st.Online);
    }

    [Fact]
    public async Task DaemonClient_HandlesFragmentedReply_PingToastInteractiveAndShutdown()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int port = ((IPEndPoint)server.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task serverTask = Task.Run(async () =>
        {
            for (int i = 0; i < 4; i++)
            {
                using TcpClient cli = await server.AcceptTcpClientAsync(cts.Token);
                using NetworkStream ns = cli.GetStream();
                using var reader = new StreamReader(ns, Encoding.UTF8);
                string? line = await reader.ReadLineAsync(cts.Token);
                string reply = line switch
                {
                    not null when line.Contains("\"ping\"") => "{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.0\",\"capabilities\":[\"orbis_icon\",\"interactive_toast\",\"shutdown\"]}\n",
                    not null when line.Contains("\"interactive\"") => "{\"ok\":true,\"mode\":\"interactive\",\"id\":\"123456789\",\"ret\":0}\n",
                    not null when line.Contains("\"shutdown\"") => "{\"ok\":true,\"status\":\"stopping\"}\n",
                    _ => "{\"ok\":true,\"mode\":\"orbis\",\"icon\":true,\"ret\":0}\n"
                };
                // Send fragmented across two TCP writes
                byte[] b = Encoding.UTF8.GetBytes(reply);
                int mid = b.Length / 2;
                await ns.WriteAsync(b.AsMemory(0, mid), cts.Token);
                await ns.FlushAsync(cts.Token);
                await Task.Delay(25, cts.Token);
                await ns.WriteAsync(b.AsMemory(mid), cts.Token);
                await ns.FlushAsync(cts.Token);
            }
        }, cts.Token);

        DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync("127.0.0.1", port);
        Assert.True(ping.Online);
        Assert.True(ping.SupportsInteractive);
        Assert.Equal("1.0.0", ping.Version);

        ToastResult toast = await Ps5ToastDaemonClient.SendToastAsync("127.0.0.1", port, "Hello", "Sub", PresetCatalog.UriTrophy);
        Assert.True(toast.Ok);
        Assert.True(toast.SupportsNativeIcon);

        ToastResult inter = await Ps5ToastDaemonClient.SendInteractiveToastAsync(
            "127.0.0.1", port, "Inter", "Body", "download", "Predefined", "Open", "pssettings:play?function=debug_settings");
        Assert.True(inter.Ok);
        Assert.True(inter.IsInteractive);

        ToastResult stop = await Ps5ToastDaemonClient.StopDaemonAsync("127.0.0.1", port);
        Assert.True(stop.Ok);

        await serverTask;
    }

    [Fact]
    public async Task DeployDaemonElfAsync_SucceedsWhenNotifyPortInitiallyClosed()
    {
        using var elfldr = new TcpListener(IPAddress.Loopback, 0);
        elfldr.Start();
        int elfPort = ((IPEndPoint)elfldr.LocalEndpoint).Port;
        int notifyPort = GetUnusedPort();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));

        TcpListener? spawnedDaemon = null;
        Task loaderTask = Task.Run(async () =>
        {
            using TcpClient cli = await elfldr.AcceptTcpClientAsync(cts.Token);
            using NetworkStream ns = cli.GetStream();
            using var ms = new MemoryStream();
            await ns.CopyToAsync(ms, cts.Token);
            Assert.True(ms.Length > 10_000);

            // Simulate ps5_toastd starting up on notifyPort
            spawnedDaemon = new TcpListener(IPAddress.Loopback, notifyPort);
            spawnedDaemon.Start();
            byte[] ready = Encoding.UTF8.GetBytes("{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.0\"}\n");
            await ns.WriteAsync(ready, cts.Token);
            await ns.FlushAsync(cts.Token);

            using TcpClient pingCli = await spawnedDaemon.AcceptTcpClientAsync(cts.Token);
            using NetworkStream pns = pingCli.GetStream();
            using var reader = new StreamReader(pns, Encoding.UTF8);
            _ = await reader.ReadLineAsync(cts.Token);
            byte[] pong = Encoding.UTF8.GetBytes("{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.0\",\"capabilities\":[\"orbis_icon\",\"interactive_toast\",\"shutdown\"]}\n");
            await pns.WriteAsync(pong, cts.Token);
            await pns.FlushAsync(cts.Token);
        }, cts.Token);

        try
        {
            ToastResult deploy = await Ps5ToastDaemonClient.DeployDaemonElfAsync("127.0.0.1", elfPort, notifyPort, cts.Token);
            Assert.True(deploy.Ok);
            Assert.Contains("Deployed ps5_toastd", deploy.RawBody);
            await loaderTask;
        }
        finally
        {
            spawnedDaemon?.Stop();
        }
    }

    [Fact]
    public async Task ToastRouter_BlocksUnsafeInteractiveUrlIcon()
    {
        var opts = new ToastRequestOptions
        {
            Host = "127.0.0.1",
            Title = "Test",
            IsInteractive = true,
            InteractiveIconType = "Url",
            InteractiveIcon = "file:///system/priv/secret.png"
        };
        ToastResult res = await ToastRouter.SendAsync(opts);
        Assert.False(res.Ok);
        Assert.Equal("Validation", res.TransportUsed);
    }

    [Fact]
    public async Task ToastRouter_AutoFallsBackFromClosedDaemonToElfLoader()
    {
        int closedNotify = GetUnusedPort();
        using var elfldr = new TcpListener(IPAddress.Loopback, 0);
        elfldr.Start();
        int elfPort = ((IPEndPoint)elfldr.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task elfTask = Task.Run(async () =>
        {
            using TcpClient cli = await elfldr.AcceptTcpClientAsync(cts.Token);
            using NetworkStream ns = cli.GetStream();
            using var ms = new MemoryStream();
            await ns.CopyToAsync(ms, cts.Token);
            Ps5ElfBuilder.ValidatePatchedOneShotElf(ms.ToArray(), "Auto Fallback", PresetCatalog.UriTrophy);
            byte[] ack = Encoding.UTF8.GetBytes("{\"ok\":true,\"mode\":\"elfldr_oneshot\",\"icon\":true}\n");
            await ns.WriteAsync(ack, cts.Token);
            await ns.FlushAsync(cts.Token);
        }, cts.Token);

        ToastResult res = await ToastRouter.SendAsync(new ToastRequestOptions
        {
            Host = "127.0.0.1",
            Mode = "auto",
            ElfLoaderPort = elfPort,
            TcpNotifyPort = closedNotify,
            EngineUrl = string.Empty,
            Title = "Auto Fallback",
            Subtitle = "Works!",
            IconUri = PresetCatalog.UriTrophy
        }, cts.Token);

        Assert.True(res.Ok);
        Assert.Equal($"ELF:{elfPort}", res.TransportUsed);
        await elfTask;
    }

    [Fact]
    public async Task InstallToPayloadManagerAsync_UploadsRawElf_WithNewAndReplaceModes()
    {
        byte[] expectedElf = PayloadLocator.LoadDaemonElf().Bytes;
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int port = ((IPEndPoint)server.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var seenRequests = new List<string>();
        var seenMarkers = new List<string>();
        var uploadedBodies = new List<byte[]>();
        var uploadedContentTypes = new List<string>();

        Task serverTask = Task.Run(async () =>
        {
            for (int i = 0; i < 6; i++)
            {
                using TcpClient cli = await server.AcceptTcpClientAsync(cts.Token);
                using NetworkStream ns = cli.GetStream();

                // Read HTTP headers up to \r\n\r\n
                using var headerMs = new MemoryStream();
                byte[] one = new byte[1];
                int state = 0;
                while (headerMs.Length < 16384)
                {
                    int n = await ns.ReadAsync(one, cts.Token);
                    if (n == 0) break;
                    byte b = one[0];
                    headerMs.WriteByte(b);
                    state = (state, b) switch
                    {
                        (0, (byte)'\r') => 1,
                        (1, (byte)'\n') => 2,
                        (2, (byte)'\r') => 3,
                        (3, (byte)'\n') => 4,
                        (_, (byte)'\r') => 1,
                        _ => 0
                    };
                    if (state == 4) break;
                }

                string headerText = Encoding.ASCII.GetString(headerMs.ToArray());
                string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                string requestLine = lines.Length > 0 ? lines[0] : string.Empty;
                seenRequests.Add(requestLine);

                int contentLength = 0;
                string contentType = string.Empty;
                string marker = string.Empty;
                foreach (string h in lines.Skip(1))
                {
                    if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!int.TryParse(h["Content-Length:".Length..].Trim(), out contentLength))
                            contentLength = 0;
                    }
                    else if (h.StartsWith("Content-Type:", StringComparison.OrdinalIgnoreCase))
                        contentType = h["Content-Type:".Length..].Trim();
                    else if (h.StartsWith("X-PLDMGR-Request:", StringComparison.OrdinalIgnoreCase))
                        marker = h["X-PLDMGR-Request:".Length..].Trim();
                }
                seenMarkers.Add(marker);

                byte[] body = new byte[contentLength];
                int read = 0;
                while (read < contentLength)
                {
                    int n = await ns.ReadAsync(body.AsMemory(read, contentLength - read), cts.Token);
                    if (n == 0) break;
                    read += n;
                }

                string respBody;
                if (requestLine.StartsWith("GET /manage:check", StringComparison.Ordinal))
                {
                    bool exists = i >= 3;
                    respBody = exists ? "{\"existing\":true,\"folder_exists\":true}" : "{\"existing\":false,\"file_exists\":false}";
                }
                else if (requestLine.StartsWith("POST /manage:upload", StringComparison.Ordinal))
                {
                    uploadedContentTypes.Add(contentType);
                    uploadedBodies.Add(body);
                    respBody = "{\"ok\":true}";
                }
                else if (requestLine.StartsWith("GET /list_payloads", StringComparison.Ordinal))
                {
                    respBody = "{\"items\":[{\"kind\":\"local\",\"filename\":\"ps5_toastd.elf\"}]}";
                }
                else
                {
                    respBody = "{\"ok\":false}";
                }

                byte[] respBytes = Encoding.UTF8.GetBytes(respBody);
                string httpResp =
                    $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {respBytes.Length}\r\nConnection: close\r\n\r\n";
                await ns.WriteAsync(Encoding.ASCII.GetBytes(httpResp), cts.Token);
                await ns.WriteAsync(respBytes, cts.Token);
                await ns.FlushAsync(cts.Token);
            }
        }, cts.Token);

        ToastResult first = await Ps5ToastDaemonClient.InstallToPayloadManagerAsync("127.0.0.1", port, cts.Token);
        ToastResult second = await Ps5ToastDaemonClient.InstallToPayloadManagerAsync("127.0.0.1", port, cts.Token);
        await serverTask;

        Assert.True(first.Ok, first.Err);
        Assert.Contains("mode=new", first.RawBody);
        Assert.Contains("verified", first.RawBody);

        Assert.True(second.Ok, second.Err);
        Assert.Contains("mode=replace", second.RawBody);
        Assert.Contains("verified", second.RawBody);

        Assert.Equal(6, seenRequests.Count);
        Assert.StartsWith("GET /manage:check?filename=ps5_toastd.elf", seenRequests[0]);
        Assert.StartsWith("POST /manage:upload?filename=ps5_toastd.elf&mode=new", seenRequests[1]);
        Assert.StartsWith("GET /list_payloads", seenRequests[2]);
        Assert.StartsWith("GET /manage:check?filename=ps5_toastd.elf", seenRequests[3]);
        Assert.StartsWith("POST /manage:upload?filename=ps5_toastd.elf&mode=replace", seenRequests[4]);
        Assert.StartsWith("GET /list_payloads", seenRequests[5]);

        Assert.All(seenMarkers, m => Assert.Equal("1", m));
        Assert.All(uploadedContentTypes, ct => Assert.Equal("application/octet-stream", ct));
        Assert.Equal(expectedElf, uploadedBodies[0]);
        Assert.Equal(expectedElf, uploadedBodies[1]);
    }

    [Fact]
    public async Task PingAsync_ParsesEnrichedTelemetryFields()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int port = ((IPEndPoint)server.LocalEndpoint).Port;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task serverTask = Task.Run(async () =>
        {
            using TcpClient cli = await server.AcceptTcpClientAsync(cts.Token);
            using NetworkStream ns = cli.GetStream();
            using var reader = new StreamReader(ns, Encoding.UTF8);
            _ = await reader.ReadLineAsync(cts.Token);
            string json =
                "{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.1\",\"port\":6969," +
                "\"fw\":\"13.60\",\"pid\":2048,\"restMode\":\"event_flag+sigcont\",\"resumes\":3," +
                "\"kstuff\":true,\"kstuffResumeGate\":true,\"shadowmount\":true," +
                "\"companions\":[\"kstuff\",\"shadowmount\",\"pldmgr\"],\"conflicts\":[\"custompsnotify\"]," +
                "\"capabilities\":[\"orbis_icon\",\"interactive_toast\",\"native_trophy\",\"native_templates\",\"shutdown\"]}\n";
            byte[] b = Encoding.UTF8.GetBytes(json);
            await ns.WriteAsync(b, cts.Token);
            await ns.FlushAsync(cts.Token);
        }, cts.Token);

        DaemonStatus st = await Ps5ToastDaemonClient.PingAsync("127.0.0.1", port, 1000, cts.Token);
        await serverTask;

        Assert.True(st.Online);
        Assert.Equal("1.0.1", st.Version);
        Assert.Equal("13.60", st.FwVersion);
        Assert.Equal(2048, st.Pid);
        Assert.Equal("event_flag+sigcont", st.RestMode);
        Assert.Equal(3, st.Resumes);
        Assert.True(st.KstuffLoaded);
        Assert.True(st.KstuffResumeGate);
        Assert.True(st.ShadowMountLoaded);
        Assert.Equal(["kstuff", "shadowmount", "pldmgr"], st.Companions);
        Assert.Equal(["custompsnotify"], st.Conflicts);
        Assert.True(st.SupportsNativeTrophy);
        Assert.True(st.SupportsNativeTemplates);
    }

    [Fact]
    public void SendHistoryEntry_RoundTripsNativeAndInteractiveFields()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"ps5dt_hist_{Guid.NewGuid():N}.json");
        try
        {
            var entries = new[]
            {
                new SendHistoryEntry
                {
                    Timestamp = "12:34:56",
                    ConsoleHost = "192.168.50.10",
                    Transport = "Daemon:6969",
                    LatencyMs = 42,
                    Ok = true,
                    Title = "Audio Volume",
                    Subtitle = "Level updated",
                    IconKey = "sound",
                    IconUri = PresetCatalog.UriSystem,
                    IsInteractive = true,
                    InteractiveIconType = "Url",
                    IsNativeTemplate = true,
                    NativeTemplate = "volume",
                    NativeIcon = "sound_speaking",
                    IndicatorValue = 68,
                    DeviceType = "psmove",
                    BatteryState = "low",
                    ChannelType = "SystemFeedback",
                    SoundEffect = "default",
                    ExtraMessage = "Extra line",
                    ActionName = "Open Settings",
                    ActionUrl = "pssettings:play?function=debug_settings"
                }
            };
            SettingsStore.SaveHistory(entries, tmp);
            List<SendHistoryEntry> loaded = SettingsStore.LoadHistory(tmp);

            Assert.Single(loaded);
            SendHistoryEntry h = loaded[0];
            Assert.Equal("Url", h.InteractiveIconType);
            Assert.Equal("volume", h.NativeTemplate);
            Assert.Equal("sound_speaking", h.NativeIcon);
            Assert.Equal(68, h.IndicatorValue);
            Assert.Equal("psmove", h.DeviceType);
            Assert.Equal("low", h.BatteryState);
            Assert.Equal("SystemFeedback", h.ChannelType);
            Assert.Equal("default", h.SoundEffect);
            Assert.Equal("Extra line", h.ExtraMessage);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
        }
    }

    [Fact]
    public async Task DeployDaemonElfAsync_PopulatesVerifiedDaemonAndDiagnosticTrace()
    {
        using var elfldr = new TcpListener(IPAddress.Loopback, 0);
        elfldr.Start();
        int elfPort = ((IPEndPoint)elfldr.LocalEndpoint).Port;
        int notifyPort = GetUnusedPort();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        TcpListener? spawnedDaemon = null;
        Task loaderTask = Task.Run(async () =>
        {
            using TcpClient cli = await elfldr.AcceptTcpClientAsync(cts.Token);
            using NetworkStream ns = cli.GetStream();
            using var ms = new MemoryStream();
            await ns.CopyToAsync(ms, cts.Token);

            spawnedDaemon = new TcpListener(IPAddress.Loopback, notifyPort);
            spawnedDaemon.Start();
            byte[] ready = Encoding.UTF8.GetBytes("{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.1\"}\n");
            await ns.WriteAsync(ready, cts.Token);
            await ns.FlushAsync(cts.Token);

            using TcpClient pingCli = await spawnedDaemon.AcceptTcpClientAsync(cts.Token);
            using NetworkStream pns = pingCli.GetStream();
            using var reader = new StreamReader(pns, Encoding.UTF8);
            _ = await reader.ReadLineAsync(cts.Token);
            byte[] pong = Encoding.UTF8.GetBytes(
                "{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.1\",\"fw\":\"14.40\",\"pid\":9001," +
                "\"capabilities\":[\"orbis_icon\",\"interactive_toast\",\"native_trophy\",\"shutdown\"]}\n");
            await pns.WriteAsync(pong, cts.Token);
            await pns.FlushAsync(cts.Token);
        }, cts.Token);

        try
        {
            var progressLines = new List<string>();
            ToastResult deploy = await Ps5ToastDaemonClient.DeployDaemonElfAsync(
                "127.0.0.1", elfPort, notifyPort, false, progressLines.Add, cts.Token);

            Assert.True(deploy.Ok, deploy.Err);
            Assert.NotNull(deploy.VerifiedDaemon);
            Assert.True(deploy.VerifiedDaemon!.Online);
            Assert.Equal("1.0.1", deploy.VerifiedDaemon.Version);
            Assert.Equal("14.40", deploy.VerifiedDaemon.FwVersion);
            Assert.Equal(9001, deploy.VerifiedDaemon.Pid);
            Assert.NotEmpty(deploy.DiagnosticTrace);
            Assert.NotEmpty(progressLines);
            Assert.Contains(deploy.DiagnosticTrace, l => l.Contains("Ping #1", StringComparison.Ordinal));
            await loaderTask;
        }
        finally
        {
            spawnedDaemon?.Stop();
        }
    }

    [Fact]
    public async Task DeployDaemonElfAsync_WhenNotifyStaysClosed_ReportsUnverifiedWithTrace()
    {
        using var elfldr = new TcpListener(IPAddress.Loopback, 0);
        elfldr.Start();
        int elfPort = ((IPEndPoint)elfldr.LocalEndpoint).Port;
        int closedNotifyPort = GetUnusedPort();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        Task loaderTask = Task.Run(async () =>
        {
            using TcpClient cli = await elfldr.AcceptTcpClientAsync(cts.Token);
            using NetworkStream ns = cli.GetStream();
            using var ms = new MemoryStream();
            await ns.CopyToAsync(ms, cts.Token);
        }, cts.Token);

        ToastResult deploy = await Ps5ToastDaemonClient.DeployDaemonElfAsync(
            "127.0.0.1", elfPort, closedNotifyPort, false, null, cts.Token);
        await loaderTask;

        Assert.True(deploy.Ok);
        Assert.Null(deploy.VerifiedDaemon);
        Assert.False(string.IsNullOrWhiteSpace(deploy.RawBody));
        Assert.Contains("Last ping:", deploy.IconWarning);
        Assert.Contains(deploy.DiagnosticTrace, l => l.Contains("failed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task DeployDaemonElfAsync_InvalidHost_ReturnsFailureWithoutThrowing()
    {
        ToastResult res = await Ps5ToastDaemonClient.DeployDaemonElfAsync("8.8.8.8", 9021, 6969, false);
        Assert.False(res.Ok);
        Assert.False(string.IsNullOrWhiteSpace(res.Err));
        Assert.NotEmpty(res.DiagnosticTrace);
    }

    [Fact]
    public async Task ProbeConsoleHealthAsync_PingsDaemonInSingleConnection_AndPopulatesTelemetry()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int notifyPort = ((IPEndPoint)server.LocalEndpoint).Port;
        int closedElfPort = GetUnusedPort();
        int acceptCount = 0;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task serverTask = Task.Run(async () =>
        {
            using TcpClient cli = await server.AcceptTcpClientAsync(cts.Token);
            Interlocked.Increment(ref acceptCount);
            using NetworkStream ns = cli.GetStream();
            using var reader = new StreamReader(ns, Encoding.UTF8);
            string? line = await reader.ReadLineAsync(cts.Token);
            Assert.NotNull(line);
            Assert.Contains("\"ping\"", line);
            string json =
                "{\"ok\":true,\"daemon\":\"ps5_toastd\",\"version\":\"1.0.1\",\"port\":" + notifyPort + "," +
                "\"fw\":\"13.60\",\"pid\":4242,\"restMode\":\"event_flag+sigcont\",\"resumes\":2," +
                "\"kstuff\":true,\"kstuffResumeGate\":true,\"shadowmount\":false," +
                "\"companions\":[\"kstuff\"],\"conflicts\":[]," +
                "\"capabilities\":[\"orbis_icon\",\"interactive_toast\",\"native_trophy\",\"shutdown\"]}\n";
            byte[] b = Encoding.UTF8.GetBytes(json);
            await ns.WriteAsync(b, cts.Token);
            await ns.FlushAsync(cts.Token);
        }, cts.Token);

        ConsoleHealthReport report = await Ps5LanDiscovery.ProbeConsoleHealthAsync(
            "127.0.0.1", closedElfPort, notifyPort, string.Empty, false, cts.Token);
        await serverTask;

        Assert.Equal(1, acceptCount);
        Assert.True(report.DaemonOnline);
        Assert.True(report.Notify6969Open);
        Assert.True(report.SupportsNativeIcons);
        Assert.Equal("1.0.1", report.DaemonVersion);
        Assert.Equal("13.60", report.DaemonFwVersion);
        Assert.Equal(4242, report.DaemonPid);
        Assert.True(report.DaemonInteractive);
        Assert.NotEmpty(report.Diagnostics);
    }

    [Fact]
    public async Task ProbeConsoleHealthAsync_CustomElfPort_MarksElfPrimaryOpenAndNativeReady()
    {
        using var elfldr = new TcpListener(IPAddress.Loopback, 0);
        elfldr.Start();
        int customElfPort = ((IPEndPoint)elfldr.LocalEndpoint).Port;
        int closedNotifyPort = GetUnusedPort();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task acceptTask = Task.Run(async () =>
        {
            using TcpClient cli = await elfldr.AcceptTcpClientAsync(cts.Token);
        }, cts.Token);

        ConsoleHealthReport report = await Ps5LanDiscovery.ProbeConsoleHealthAsync(
            "127.0.0.1", customElfPort, closedNotifyPort, string.Empty, false, cts.Token);
        await acceptTask;

        Assert.True(report.ElfPrimaryOpen);
        Assert.True(report.SupportsNativeIcons);
        Assert.False(report.DaemonOnline);
    }

    [Fact]
    public async Task ProbeConsoleHealthAsync_GenericTcpListener_ReportsTcpOpenButDaemonOffline()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int notifyPort = ((IPEndPoint)server.LocalEndpoint).Port;
        int closedElfPort = GetUnusedPort();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        Task acceptTask = Task.Run(async () =>
        {
            using TcpClient cli = await server.AcceptTcpClientAsync(cts.Token);
            // Close immediately without replying (simulates stock CustomPSNotify or unrelated TCP service).
        }, cts.Token);

        ConsoleHealthReport report = await Ps5LanDiscovery.ProbeConsoleHealthAsync(
            "127.0.0.1", closedElfPort, notifyPort, string.Empty, false, cts.Token);
        await acceptTask;

        Assert.True(report.Notify6969Open);
        Assert.False(report.DaemonOnline);
        ServiceProbeResult daemonRow = Assert.Single(report.Services, s => s.Key == "daemon");
        Assert.Contains("Generic TCP listener", daemonRow.Detail);
    }

    [Fact]
    public async Task ProbeConsoleHealthAsync_EmptyOrInvalidHost_ReturnsHostValidationError()
    {
        ConsoleHealthReport empty = await Ps5LanDiscovery.ProbeConsoleHealthAsync("", 9021, 6969, string.Empty, false);
        Assert.False(string.IsNullOrEmpty(empty.HostValidationError));
        Assert.Equal("Enter PS5 IP", empty.RecommendedTransport);
        Assert.False(empty.DaemonOnline);

        ConsoleHealthReport invalid = await Ps5LanDiscovery.ProbeConsoleHealthAsync("8.8.8.8", 9021, 6969, string.Empty, false);
        Assert.False(string.IsNullOrEmpty(invalid.HostValidationError));
        Assert.Equal("Invalid Host", invalid.RecommendedTransport);
        Assert.False(invalid.DaemonOnline);
    }

    [Fact]
    public async Task ProbeConsoleHealthAsync_ClosedPorts_IncludesRealDiagnosticReason()
    {
        int closedNotify = GetUnusedPort();
        int closedElf = GetUnusedPort();

        ConsoleHealthReport report = await Ps5LanDiscovery.ProbeConsoleHealthAsync(
            "127.0.0.1", closedElf, closedNotify, string.Empty, false);

        Assert.False(report.DaemonOnline);
        Assert.False(report.Notify6969Open);
        Assert.False(report.ElfPrimaryOpen);
        ServiceProbeResult daemonRow = Assert.Single(report.Services, s => s.Key == "daemon");
        ServiceProbeResult elfRow = Assert.Single(report.Services, s => s.Key == "elf_p");
        Assert.NotEqual("Closed", daemonRow.Detail);
        Assert.NotEqual("Closed", elfRow.Detail);
        Assert.NotEmpty(daemonRow.Detail);
        Assert.NotEmpty(elfRow.Detail);
    }
}
