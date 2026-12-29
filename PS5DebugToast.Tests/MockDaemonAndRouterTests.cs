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
}
