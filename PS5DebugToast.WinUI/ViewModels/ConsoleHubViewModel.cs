using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class ConsoleHubViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public ObservableCollection<ServiceProbeVm> HealthServices { get; } = [];
    public ObservableCollection<DiscoveredConsoleVm> DiscoveredConsoles { get; } = [];

    public PayloadFileInfo? ElfInfo => PayloadLocator.TryLoadDaemonElf();
    public string EmbeddedElfSummary => ElfInfo != null
        ? $"ps5_toastd.elf · {ElfInfo.SizeFormatted} · ET_DYN · 0x4000 aligned"
        : "ps5_toastd.elf missing (check payloads/ folder)";
    public string EmbeddedElfHash => ElfInfo != null
        ? $"{ElfInfo.SizeFormatted} · GPL-3.0-or-later sidecar · ET_DYN · SHA-256: {ElfInfo.ShortSha256}..."
        : "Sidecar payloads/ps5_toastd.elf not found.";

    [ObservableProperty]
    public partial string DaemonBadgeText { get; set; } = "Not Deployed";

    [ObservableProperty]
    public partial string DaemonDetailText { get; set; } = "Deploy ps5_toastd.elf for <10 ms dispatch, native cxml:// icons, and InteractiveToastTemplateB buttons.";

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    public partial string ScanStatusText { get; set; } = "Ready to scan LAN (UDP :9302 DDP + /24 sweep)";

    [ObservableProperty]
    public partial bool HasDiscovered { get; set; }

    [ObservableProperty]
    public partial string HealthSummaryText { get; set; } = "Run Re-Probe to inspect console services.";

    public ConsoleHubViewModel(MainViewModel main)
    {
        _main = main;
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("daemon", "ps5_toastd / Notify", $"TCP :{main.TcpNotifyPort}", false, 0, "Not probed yet")));
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("elf_p", "ELF Loader (Primary)", $"TCP :{main.ElfLoaderPort}", false, 0, "Not probed yet")));
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("ddp", "PS5 DDP Discovery", "UDP :9302", false, 0, "Not probed yet")));
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("bridge", "PS5Upload Bridge", "HTTP :19113", false, 0, "Optional fallback")));
    }

    public void ApplyHealthReport(ConsoleHealthReport report)
    {
        HealthSummaryText = report.Summary;
        HealthServices.Clear();
        foreach (ServiceProbeResult s in report.Services)
        {
            HealthServices.Add(new ServiceProbeVm(s));
        }

        if (report.DaemonOnline)
        {
            DaemonBadgeText = $"Live v{report.DaemonVersion}";
            DaemonDetailText = report.DaemonInteractive
                ? $"Running on :{ _main.TcpNotifyPort } with full Orbis icons + InteractiveToastTemplateB support."
                : $"Running on :{ _main.TcpNotifyPort } with native Orbis icons.";
        }
        else if (report.Elf9021Open || report.Elf9020Open)
        {
            DaemonBadgeText = "Ready to Deploy";
            DaemonDetailText = $"elfldr is reachable on {_main.SelectedHost}. Click Deploy to start ps5_toastd.elf.";
        }
        else
        {
            DaemonBadgeText = "Offline";
            DaemonDetailText = "Power on PS5 with elfldr (:9021/:9020) active, then deploy or export ps5_toastd.elf.";
        }
    }

    [RelayCommand]
    public async Task DeployDaemonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        DaemonBadgeText = "Deploying...";
        try
        {
            ToastResult res = await Ps5ToastDaemonClient
                .DeployDaemonElfAsync(_main.SelectedHost, _main.ElfLoaderPort, _main.TcpNotifyPort)
                .ConfigureAwait(false);

            _main.Enqueue(() =>
            {
                if (res.Ok)
                {
                    _main.Log($"DEPLOY OK [{res.TransportUsed}] {res.LatencyMs}ms — {res.RawBody}");
                    _main.ShowBanner("ps5_toastd.elf deployed",
                        string.IsNullOrEmpty(res.IconWarning) ? res.RawBody : res.IconWarning,
                        string.IsNullOrEmpty(res.IconWarning) ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
                }
                else
                {
                    DaemonBadgeText = "Deploy Failed";
                    _main.Log($"DEPLOY FAIL — {res.Err}");
                    _main.ShowBanner("Deploy failed", res.Err, InfoBarSeverity.Error);
                }
            });
            await _main.ProbeAsync().ConfigureAwait(false);
        }
        finally
        {
            _main.Enqueue(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task InstallToPayloadManagerAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            ToastResult res = await Ps5ToastDaemonClient
                .InstallToPayloadManagerAsync(_main.SelectedHost, Ps5ToastDaemonClient.DefaultPayloadManagerPort)
                .ConfigureAwait(false);

            _main.Enqueue(() =>
            {
                if (res.Ok)
                {
                    _main.Log($"PLDMGR OK [{res.TransportUsed}] {res.LatencyMs}ms — {res.RawBody}");
                    _main.ShowBanner("Saved to Payload Manager", res.RawBody, InfoBarSeverity.Success);
                }
                else
                {
                    _main.Log($"PLDMGR FAIL — {res.Err}");
                    _main.ShowBanner("Payload Manager upload failed", res.Err, InfoBarSeverity.Error);
                }
            });
            await _main.ProbeAsync().ConfigureAwait(false);
        }
        finally
        {
            _main.Enqueue(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task PingDaemonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(_main.SelectedHost, _main.TcpNotifyPort, 1000).ConfigureAwait(false);
            _main.Enqueue(() =>
            {
                if (ping.Online)
                {
                    DaemonBadgeText = $"Live v{ping.Version}";
                    _main.ShowBanner("Daemon online",
                        $"ps5_toastd v{ping.Version} responded in {ping.LatencyMs} ms (interactive={ping.SupportsInteractive}).",
                        InfoBarSeverity.Success);
                }
                else
                {
                    _main.ShowBanner("Daemon unreachable",
                        $"No ps5_toastd ping response on {_main.SelectedHost}:{_main.TcpNotifyPort}.",
                        InfoBarSeverity.Warning);
                }
            });
        }
        finally
        {
            _main.Enqueue(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task StopDaemonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            ToastResult res = await Ps5ToastDaemonClient.StopDaemonAsync(_main.SelectedHost, _main.TcpNotifyPort).ConfigureAwait(false);
            _main.Enqueue(() =>
            {
                _main.ShowBanner(
                    res.Ok ? "Daemon stopped" : "Stop failed",
                    res.Ok ? "ps5_toastd exited cleanly." : res.Err,
                    res.Ok ? InfoBarSeverity.Informational : InfoBarSeverity.Warning);
            });
            await _main.ProbeAsync().ConfigureAwait(false);
        }
        finally
        {
            _main.Enqueue(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task ScanLanAsync()
    {
        if (IsScanning) return;
        IsScanning = true;
        var progress = new Progress<string>(msg => ScanStatusText = msg);
        try
        {
            List<DiscoveredConsole> found = await Ps5LanDiscovery
                .DiscoverAllAsync(_main.EngineUrl, _main.AllowLanEngine, _main.TcpNotifyPort, progress)
                .ConfigureAwait(false);

            _main.Enqueue(() =>
            {
                DiscoveredConsoles.Clear();
                foreach (DiscoveredConsole dc in found)
                {
                    DiscoveredConsoles.Add(new DiscoveredConsoleVm(dc));
                }
                HasDiscovered = DiscoveredConsoles.Count > 0;
                ScanStatusText = found.Count == 0
                    ? "No PS5 consoles responded on the LAN."
                    : $"Found {found.Count} console(s). Select one to target it.";
            });
        }
        catch (Exception ex)
        {
            _main.Enqueue(() => ScanStatusText = $"Scan error: {ex.Message}");
        }
        finally
        {
            _main.Enqueue(() => IsScanning = false);
        }
    }

    [RelayCommand]
    public void UseDiscoveredConsole(DiscoveredConsoleVm? item)
    {
        if (item == null) return;
        _main.SelectConsole(item.Console.Host, item.Console.Name, "discovered");
    }

    [RelayCommand]
    public async Task SendTestOrbisAsync()
    {
        await _main.DispatchToastAsync(
            "You have earned a trophy!",
            $"PS5 Debug Toast V1.0 · Native cxml:// test ({_main.SelectedHost})",
            "trophy",
            PresetCatalog.UriTrophy);
    }

    [RelayCommand]
    public async Task SendTestNativeTrophyAsync()
    {
        await _main.DispatchToastAsync(
            "Touch Grass",
            "PS5 Debug Toast V1.0",
            "trophy",
            PresetCatalog.UriTrophy,
            isNativeTrophy: true,
            trophyGrade: "platinum",
            trophyProgress: 100);
    }

    [RelayCommand]
    public async Task SendTestInteractiveAsync()
    {
        await _main.DispatchToastAsync(
            "ps5_toastd Interactive Test",
            "Press button to open PS5 Debug Settings",
            "system",
            PresetCatalog.UriSystem,
            isInteractive: true,
            interactiveIcon: "system",
            interactiveIconType: "Predefined",
            actionName: "Open Debug Settings",
            actionUrl: "pssettings:play?function=debug_settings");
    }

    public void ExportElf(string path)
    {
        if (ElfInfo == null)
        {
            _main.ShowBanner("Payload missing", "Sidecar payloads/ps5_toastd.elf not found.", InfoBarSeverity.Error);
            return;
        }
        File.WriteAllBytes(path, ElfInfo.Bytes);
        _main.ShowBanner("Exported ps5_toastd.elf", $"Saved {ElfInfo.SizeFormatted} to {Path.GetFileName(path)}.", InfoBarSeverity.Success);
    }

    public void ExportCSource(string path)
    {
        string? src = PayloadLocator.LoadSourceText(PayloadLocator.DaemonSourceName);
        if (string.IsNullOrEmpty(src))
        {
            _main.ShowBanner("Source missing", "Sidecar payloads/ps5_toastd.c not found.", InfoBarSeverity.Warning);
            return;
        }
        File.WriteAllText(path, src);
        _main.ShowBanner("Exported ps5_toastd.c", $"Saved source to {Path.GetFileName(path)}.", InfoBarSeverity.Success);
    }

    public void ExportJsListener(string path)
    {
        File.WriteAllText(path, CompanionPayloads.BuildCustomPsNotifyPlusJs(_main.TcpNotifyPort));
        _main.ShowBanner("Exported customPSNotify_plus.js", $"Saved listener for TCP :{_main.TcpNotifyPort}.", InfoBarSeverity.Success);
    }
}
