using System.Collections.ObjectModel;
using System.Diagnostics;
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
    public partial DaemonBadgeState DaemonState { get; set; } = DaemonBadgeState.Unknown;

    [ObservableProperty]
    public partial string DaemonBadgeText { get; set; } = "Not Checked";

    [ObservableProperty]
    public partial string DaemonDetailText { get; set; } = "Deploy ps5_toastd.elf for <10 ms dispatch, native cxml:// icons, and InteractiveToastTemplateB buttons.";

    [ObservableProperty]
    public partial string ActiveElfHeadline { get; set; } = "Checking PS5 connection...";

    [ObservableProperty]
    public partial string ActiveElfSubline { get; set; } = "Run Re-Probe or Deploy to PS5 to verify whether ps5_toastd.elf is active.";

    [ObservableProperty]
    public partial string LastProbedText { get; set; } = "Not checked yet";

    [ObservableProperty]
    public partial string BusyStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ToasterState ToasterState { get; set; } = ToasterState.Sleeping;

    [ObservableProperty]
    public partial int ToasterPopNonce { get; set; }

    [ObservableProperty]
    public partial string ToasterStatusChip { get; set; } = "Sleeping · Idle";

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

    [ObservableProperty]
    public partial bool HasDaemonTelemetry { get; set; }

    [ObservableProperty]
    public partial string DaemonFirmwareText { get; set; } = "—";

    [ObservableProperty]
    public partial string DaemonPidText { get; set; } = "—";

    [ObservableProperty]
    public partial string DaemonRestModeText { get; set; } = "—";

    [ObservableProperty]
    public partial string DaemonResumesText { get; set; } = "0";

    [ObservableProperty]
    public partial string DaemonKstuffText { get; set; } = "Off";

    [ObservableProperty]
    public partial Microsoft.UI.Xaml.Media.Brush DaemonKstuffBrush { get; set; } = Converters.ColorHexHelper.BrushFromHex("#708096");

    [ObservableProperty]
    public partial string DaemonKstuffGateText { get; set; } = "N/A";

    [ObservableProperty]
    public partial Microsoft.UI.Xaml.Media.Brush DaemonKstuffGateBrush { get; set; } = Converters.ColorHexHelper.BrushFromHex("#708096");

    [ObservableProperty]
    public partial string DaemonShadowMountText { get; set; } = "Off";

    [ObservableProperty]
    public partial Microsoft.UI.Xaml.Media.Brush DaemonShadowMountBrush { get; set; } = Converters.ColorHexHelper.BrushFromHex("#708096");

    [ObservableProperty]
    public partial string DaemonCompanionsText { get; set; } = "None detected";

    [ObservableProperty]
    public partial bool HasDaemonConflicts { get; set; }

    [ObservableProperty]
    public partial string DaemonConflictsText { get; set; } = string.Empty;

    public ConsoleHubViewModel(MainViewModel main)
    {
        _main = main;
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("daemon", "ps5_toastd / Notify", $"TCP :{main.TcpNotifyPort}", false, 0, "Not probed yet")));
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("elf_p", "ELF Loader (Primary)", $"TCP :{main.ElfLoaderPort}", false, 0, "Not probed yet")));
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("ddp", "PS5 DDP Discovery", "UDP :9302", false, 0, "Not probed yet")));
        HealthServices.Add(new ServiceProbeVm(new ServiceProbeResult("bridge", "PS5Upload Bridge", "HTTP :19113", false, 0, "Optional fallback")));
    }

    public void ApplyIdleSkippedProbeState()
    {
        DaemonState = DaemonBadgeState.Unknown;
        DaemonBadgeText = _main.Loc["BadgeOffline"];
        ActiveElfHeadline = "Auto-probe paused on startup";
        ActiveElfSubline = "Click Re-Probe or Deploy to PS5 to check connection status.";
        ToasterState = ToasterState.Sleeping;
        ToasterStatusChip = _main.Loc["ToasterSleeping"];
    }

    public void RefreshLocalizedLabels()
    {
        DaemonBadgeText = DaemonState switch
        {
            DaemonBadgeState.Active => _main.Loc.Format("BadgeElfActive", _main.LastHealth?.DaemonVersion is { Length: > 0 } dv ? dv : "?"),
            DaemonBadgeState.ReadyToDeploy => _main.Loc["BadgeElfNotActive"],
            DaemonBadgeState.Busy => _main.Loc["BadgeDeploying"],
            DaemonBadgeState.Failed => _main.Loc["BadgeDeployFailed"],
            DaemonBadgeState.Offline => _main.Loc["BadgeOffline"],
            _ => DaemonBadgeText
        };
        ToasterStatusChip = ToasterState switch
        {
            ToasterState.Cooking => _main.Loc["ToasterCooking"],
            ToasterState.Popped => _main.Loc["ToasterPopped"],
            ToasterState.Burnt => _main.Loc["ToasterBurnt"],
            _ => _main.Loc["ToasterSleeping"]
        };
    }

    public void ApplyNoHostState(ConsoleHealthReport report, string checkedAtText)
    {
        LastProbedText = checkedAtText;
        HealthSummaryText = report.Summary;
        HealthServices.Clear();
        foreach (ServiceProbeResult s in report.Services)
        {
            HealthServices.Add(new ServiceProbeVm(s));
        }
        HasDaemonTelemetry = false;
        HasDaemonConflicts = false;
        DaemonState = DaemonBadgeState.Offline;
        DaemonBadgeText = "No PS5 IP";
        ActiveElfHeadline = "No PS5 IP configured";
        ActiveElfSubline = "Enter your PS5 IP in the top bar or click Scan LAN below.";
        DaemonDetailText = "Set a target PS5 IP before deploying ps5_toastd.elf.";
        ToasterState = ToasterState.Sleeping;
        ToasterStatusChip = "Sleeping · Waiting for PS5 IP";
    }

    public void ApplyHealthReport(ConsoleHealthReport report, string? checkedAtText = null)
    {
        if (!string.IsNullOrEmpty(checkedAtText))
        {
            LastProbedText = checkedAtText;
        }
        HealthSummaryText = report.Summary;
        HealthServices.Clear();
        foreach (ServiceProbeResult s in report.Services)
        {
            HealthServices.Add(new ServiceProbeVm(s));
        }

        if (!string.IsNullOrEmpty(report.HostValidationError))
        {
            HasDaemonTelemetry = false;
            HasDaemonConflicts = false;
            DaemonState = DaemonBadgeState.Failed;
            DaemonBadgeText = "Invalid Host";
            ActiveElfHeadline = "Invalid PS5 address";
            ActiveElfSubline = report.HostValidationError;
            DaemonDetailText = report.HostValidationError;
            ToasterState = ToasterState.Burnt;
            ToasterStatusChip = "Burnt · Invalid PS5 address";
        }
        else if (report.DaemonOnline)
        {
            string ver = string.IsNullOrWhiteSpace(report.DaemonVersion) ? "?" : report.DaemonVersion;
            DaemonState = DaemonBadgeState.Active;
            DaemonBadgeText = $"ELF Active · v{ver}";
            ActiveElfHeadline = $"ps5_toastd.elf is ACTIVE (v{ver})";
            ActiveElfSubline = report.DaemonInteractive
                ? $"Connected to {_main.SelectedHost}:{_main.TcpNotifyPort} · Native icons + Interactive buttons · FW {(string.IsNullOrEmpty(report.DaemonFwVersion) ? "unknown" : report.DaemonFwVersion)}"
                : $"Connected to {_main.SelectedHost}:{_main.TcpNotifyPort} · Native Orbis icons · FW {(string.IsNullOrEmpty(report.DaemonFwVersion) ? "unknown" : report.DaemonFwVersion)}";
            DaemonDetailText = report.DaemonInteractive
                ? $"Running on :{_main.TcpNotifyPort} with full Orbis icons + InteractiveToastTemplateB support."
                : $"Running on :{_main.TcpNotifyPort} with native Orbis icons.";
            ToasterState = ToasterState.Popped;
            ToasterPopNonce++;
            ToasterStatusChip = $"Click! Cooked & Active (v{ver})";
            ApplyTelemetry(
                report.DaemonFwVersion, report.DaemonPid, report.DaemonRestMode,
                report.DaemonResumes, report.DaemonKstuffLoaded, report.DaemonKstuffResumeGate,
                report.DaemonShadowMountLoaded, report.DaemonCompanions, report.DaemonConflicts);
        }
        else if (report.Notify6969Open)
        {
            HasDaemonTelemetry = false;
            HasDaemonConflicts = false;
            DaemonState = DaemonBadgeState.GenericListener;
            DaemonBadgeText = "No ELF · Generic";
            ActiveElfHeadline = $"TCP :{_main.TcpNotifyPort} open — no ps5_toastd.elf active";
            ActiveElfSubline = "A generic listener answered TCP connect, not ps5_toastd.elf. Deploy ps5_toastd.elf for native icons & interactive buttons.";
            DaemonDetailText = $"Generic TCP listener on :{_main.TcpNotifyPort}. Deploy ps5_toastd.elf for full features.";
            if (ToasterState != ToasterState.Burnt)
            {
                ToasterState = ToasterState.Sleeping;
                ToasterStatusChip = "Sleeping · Waiting for ELF";
            }
        }
        else if (report.ElfPrimaryOpen || report.Elf9021Open || report.Elf9020Open)
        {
            HasDaemonTelemetry = false;
            HasDaemonConflicts = false;
            int openPort = report.Elf9021Open ? 9021 : (report.ElfPrimaryOpen ? _main.ElfLoaderPort : 9020);
            DaemonState = DaemonBadgeState.ReadyToDeploy;
            DaemonBadgeText = "ELF Not Active";
            ActiveElfHeadline = "PS5 Online — No .elf Active";
            ActiveElfSubline = $"elfldr is listening on {_main.SelectedHost}:{openPort}, but ps5_toastd.elf is not running on :{_main.TcpNotifyPort}. Click Deploy to PS5 to activate it.";
            DaemonDetailText = $"elfldr is reachable on {_main.SelectedHost}:{openPort}. Click Deploy to start ps5_toastd.elf.";
            if (ToasterState != ToasterState.Burnt)
            {
                ToasterState = ToasterState.Sleeping;
                ToasterStatusChip = "Sleeping · Ready to Cook";
            }
        }
        else if (report.Ps5UploadOnline)
        {
            HasDaemonTelemetry = false;
            HasDaemonConflicts = false;
            DaemonState = DaemonBadgeState.Offline;
            DaemonBadgeText = "Bridge Only";
            ActiveElfHeadline = "PS5Upload bridge only — No .elf Active";
            ActiveElfSubline = $"Direct PS5 ports on {_main.SelectedHost} are closed. PS5Upload v{report.Ps5UploadVersion} is available as text-only fallback.";
            DaemonDetailText = "Direct PS5 ports closed. Power on PS5 with elfldr active to deploy ps5_toastd.elf.";
            if (ToasterState != ToasterState.Burnt)
            {
                ToasterState = ToasterState.Sleeping;
                ToasterStatusChip = "Sleeping · Bridge Only";
            }
        }
        else
        {
            HasDaemonTelemetry = false;
            HasDaemonConflicts = false;
            DaemonState = DaemonBadgeState.Offline;
            DaemonBadgeText = "Offline";
            ActiveElfHeadline = "Console Offline — No .elf Active";
            ActiveElfSubline = $"No PS5 services reachable on {_main.SelectedHost}. Power on PS5 with elfldr (:{_main.ElfLoaderPort}) active, or check your IP / firewall.";
            DaemonDetailText = "Power on PS5 with elfldr (:9021/:9020) active, then deploy or export ps5_toastd.elf.";
            if (ToasterState != ToasterState.Burnt)
            {
                ToasterState = ToasterState.Sleeping;
                ToasterStatusChip = "Sleeping · Idle";
            }
        }
    }

    public void ApplyDaemonPing(DaemonStatus ping, string checkedAtText)
    {
        string ver = string.IsNullOrWhiteSpace(ping.Version) ? "?" : ping.Version;
        LastProbedText = checkedAtText;
        DaemonState = DaemonBadgeState.Active;
        DaemonBadgeText = $"ELF Active · v{ver}";
        ActiveElfHeadline = $"ps5_toastd.elf is ACTIVE (v{ver})";
        ActiveElfSubline = ping.SupportsInteractive
            ? $"Connected to {_main.SelectedHost}:{_main.TcpNotifyPort} · Native icons + Interactive buttons · {ping.LatencyMs} ms"
            : $"Connected to {_main.SelectedHost}:{_main.TcpNotifyPort} · Native Orbis icons · {ping.LatencyMs} ms";
        DaemonDetailText = ping.SupportsInteractive
            ? $"Running on :{_main.TcpNotifyPort} with full Orbis icons + InteractiveToastTemplateB support."
            : $"Running on :{_main.TcpNotifyPort} with native Orbis icons.";
        ToasterState = ToasterState.Popped;
        ToasterPopNonce++;
        ToasterStatusChip = $"Click! Cooked & Active (v{ver})";
        ApplyTelemetry(
            ping.FwVersion, ping.Pid, ping.RestMode, ping.Resumes,
            ping.KstuffLoaded, ping.KstuffResumeGate, ping.ShadowMountLoaded,
            ping.Companions, ping.Conflicts);

        string detail = ping.SupportsInteractive
            ? $"ps5_toastd v{ver} · Native + Interactive"
            : $"ps5_toastd v{ver} · Native icons";
        if (!string.IsNullOrEmpty(ping.FwVersion) && ping.FwVersion != "unknown")
        {
            detail += $" · FW {ping.FwVersion}";
        }
        var updatedDaemonRow = new ServiceProbeVm(
            new ServiceProbeResult("daemon", "ps5_toastd / Notify", $"TCP :{_main.TcpNotifyPort}", true, ping.LatencyMs, detail));
        int existingIdx = -1;
        for (int i = 0; i < HealthServices.Count; i++)
        {
            if (string.Equals(HealthServices[i].Label, updatedDaemonRow.Label, StringComparison.OrdinalIgnoreCase))
            {
                existingIdx = i;
                break;
            }
        }
        if (existingIdx >= 0) HealthServices[existingIdx] = updatedDaemonRow;
        else HealthServices.Insert(0, updatedDaemonRow);
    }

    private void ApplyTelemetry(
        string fw, int pid, string restMode, int resumes,
        bool kstuff, bool kstuffGate, bool shadowMount,
        List<string> companions, List<string> conflicts)
    {
        HasDaemonTelemetry = true;
        DaemonFirmwareText = string.IsNullOrWhiteSpace(fw) ? "unknown" : fw;
        DaemonPidText = pid > 0 ? pid.ToString(System.Globalization.CultureInfo.InvariantCulture) : "—";
        DaemonRestModeText = string.IsNullOrWhiteSpace(restMode) ? "unknown" : restMode;
        DaemonResumesText = resumes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        DaemonKstuffText = kstuff ? "Active" : "Off";
        DaemonKstuffBrush = Converters.ColorHexHelper.BrushFromHex(kstuff ? "#22C55E" : "#708096");
        DaemonKstuffGateText = kstuffGate ? "Present" : (kstuff ? "Legacy" : "N/A");
        DaemonKstuffGateBrush = Converters.ColorHexHelper.BrushFromHex(kstuffGate ? "#22C55E" : (kstuff ? "#F59E0B" : "#708096"));
        DaemonShadowMountText = shadowMount ? "Active" : "Off";
        DaemonShadowMountBrush = Converters.ColorHexHelper.BrushFromHex(shadowMount ? "#22C55E" : "#708096");
        DaemonCompanionsText = companions.Count > 0 ? string.Join(", ", companions) : "None detected";
        HasDaemonConflicts = conflicts.Count > 0;
        DaemonConflictsText = conflicts.Count > 0 ? string.Join(", ", conflicts) : string.Empty;
    }

    [RelayCommand]
    public async Task DeployDaemonAsync()
    {
        if (IsBusy) return;

        string host = string.Empty;
        int elfPort = 9021;
        int notifyPort = 6969;

        await _main.EnqueueAsync(() =>
        {
            host = (_main.SelectedHost ?? string.Empty).Trim();
            elfPort = _main.ElfLoaderPort;
            notifyPort = _main.TcpNotifyPort;
        }).ConfigureAwait(false);

        if (!SecurityGuard.ValidateConsoleHost(host, out string cleanHost, out string validationErr))
        {
            _main.Enqueue(() =>
            {
                DaemonState = DaemonBadgeState.Failed;
                DaemonBadgeText = "Invalid Host";
                ActiveElfHeadline = "Cannot deploy — check PS5 IP";
                ActiveElfSubline = validationErr;
            });
            _main.Log($"DEPLOY ABORTED: {validationErr}");
            _main.ShowBanner("Cannot deploy", validationErr, InfoBarSeverity.Warning);
            return;
        }

        await _main.EnqueueAsync(() =>
        {
            IsBusy = true;
            DaemonState = DaemonBadgeState.Busy;
            DaemonBadgeText = "Deploying...";
            ActiveElfHeadline = $"Deploying ps5_toastd.elf to {cleanHost}...";
            ActiveElfSubline = $"Sending payload to :{elfPort} and verifying daemon on :{notifyPort}...";
            BusyStatusText = "Starting deploy...";
            ToasterState = ToasterState.Cooking;
            ToasterStatusChip = "Cooking · Deploying ELF...";
        }).ConfigureAwait(false);

        var cookSw = Stopwatch.StartNew();
        try
        {
            ToastResult res = await Ps5ToastDaemonClient
                .DeployDaemonElfAsync(
                    cleanHost, elfPort, notifyPort, true,
                    msg => _main.Enqueue(() =>
                    {
                        BusyStatusText = msg;
                        _main.Log($"DEPLOY · {msg}");
                    }))
                .ConfigureAwait(false);

            if (cookSw.ElapsedMilliseconds < 450)
            {
                await Task.Delay((int)(450 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }

            if (res.Ok && res.VerifiedDaemon is { Online: true } live)
            {
                _main.ApplyVerifiedDaemon(live, "deploy");
                _main.Enqueue(() =>
                {
                    _main.Log($"DEPLOY OK [{res.TransportUsed}] {res.LatencyMs}ms — {res.RawBody}");
                    _main.ShowBanner("ps5_toastd.elf active",
                        string.IsNullOrEmpty(res.IconWarning) ? res.RawBody : res.IconWarning,
                        string.IsNullOrEmpty(res.IconWarning) ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
                });
                await _main.ProbeAsync().ConfigureAwait(false);
            }
            else if (res.Ok)
            {
                await _main.EnqueueAsync(() =>
                {
                    DaemonState = DaemonBadgeState.PushedUnverified;
                    DaemonBadgeText = "Pushed · Unverified";
                    ActiveElfHeadline = "Payload sent — waiting for daemon reply";
                    ActiveElfSubline = string.IsNullOrEmpty(res.IconWarning) ? res.RawBody : res.IconWarning;
                    DaemonDetailText = ActiveElfSubline;
                    ToasterState = ToasterState.Burnt;
                    ToasterStatusChip = "Burnt · Ping Unverified";
                    _main.Log($"DEPLOY UNVERIFIED [{res.TransportUsed}] {res.LatencyMs}ms — {res.IconWarning}");
                    _main.ShowBanner("Payload sent (unverified)", ActiveElfSubline, InfoBarSeverity.Warning);
                }).ConfigureAwait(false);
                await _main.ProbeAsync().ConfigureAwait(false);
            }
            else
            {
                await _main.EnqueueAsync(() =>
                {
                    DaemonState = DaemonBadgeState.Failed;
                    DaemonBadgeText = "Deploy Failed";
                    ActiveElfHeadline = "Deploy failed";
                    ActiveElfSubline = res.Err;
                    DaemonDetailText = res.Err;
                    ToasterState = ToasterState.Burnt;
                    ToasterStatusChip = "Burnt · Deploy Failed";
                    _main.Log($"DEPLOY FAIL [{res.TransportUsed}] — {res.Err}");
                    _main.ShowBanner("Deploy failed", res.Err, InfoBarSeverity.Error);
                }).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            await _main.EnqueueAsync(() =>
            {
                DaemonState = DaemonBadgeState.Failed;
                DaemonBadgeText = "Deploy Failed";
                ActiveElfHeadline = "Deploy error";
                ActiveElfSubline = ex.Message;
                DaemonDetailText = ex.Message;
                ToasterState = ToasterState.Burnt;
                ToasterStatusChip = "Burnt · Deploy Error";
                _main.Log($"DEPLOY EXCEPTION — {ex.Message}");
                _main.ShowBanner("Deploy failed", ex.Message, InfoBarSeverity.Error);
            }).ConfigureAwait(false);
        }
        finally
        {
            await _main.EnqueueAsync(() =>
            {
                IsBusy = false;
                BusyStatusText = string.Empty;
            }).ConfigureAwait(false);
        }
    }

    [RelayCommand]
    public async Task InstallToPayloadManagerAsync()
    {
        if (IsBusy) return;
        string host = string.Empty;
        await _main.EnqueueAsync(() =>
        {
            host = _main.SelectedHost;
            IsBusy = true;
            BusyStatusText = "Uploading to Payload Manager (:8084)...";
            ToasterState = ToasterState.Cooking;
            ToasterStatusChip = "Cooking · Uploading ELF...";
        }).ConfigureAwait(false);

        var cookSw = Stopwatch.StartNew();
        try
        {
            ToastResult res = await Ps5ToastDaemonClient
                .InstallToPayloadManagerAsync(host, Ps5ToastDaemonClient.DefaultPayloadManagerPort)
                .ConfigureAwait(false);

            if (cookSw.ElapsedMilliseconds < 400)
            {
                await Task.Delay((int)(400 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }

            await _main.EnqueueAsync(() =>
            {
                if (res.Ok)
                {
                    ToasterState = ToasterState.Popped;
                    ToasterPopNonce++;
                    ToasterStatusChip = "Click! Saved to Payload Mgr";
                    _main.Log($"PLDMGR OK [{res.TransportUsed}] {res.LatencyMs}ms — {res.RawBody}");
                    _main.ShowBanner("Saved to Payload Manager", res.RawBody, InfoBarSeverity.Success);
                }
                else
                {
                    ToasterState = ToasterState.Burnt;
                    ToasterStatusChip = "Burnt · Upload Failed";
                    _main.Log($"PLDMGR FAIL — {res.Err}");
                    _main.ShowBanner("Payload Manager upload failed", res.Err, InfoBarSeverity.Error);
                }
            }).ConfigureAwait(false);
            await _main.ProbeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _main.EnqueueAsync(() =>
            {
                ToasterState = ToasterState.Burnt;
                ToasterStatusChip = "Burnt · Upload Error";
                _main.Log($"PLDMGR EXCEPTION — {ex.Message}");
                _main.ShowBanner("Payload Manager upload failed", ex.Message, InfoBarSeverity.Error);
            }).ConfigureAwait(false);
        }
        finally
        {
            await _main.EnqueueAsync(() =>
            {
                IsBusy = false;
                BusyStatusText = string.Empty;
            }).ConfigureAwait(false);
        }
    }

    [RelayCommand]
    public async Task PingDaemonAsync()
    {
        if (IsBusy) return;
        string host = string.Empty;
        int notifyPort = 6969;
        await _main.EnqueueAsync(() =>
        {
            host = _main.SelectedHost;
            notifyPort = _main.TcpNotifyPort;
            IsBusy = true;
            BusyStatusText = $"Pinging {host}:{notifyPort}...";
            ToasterState = ToasterState.Cooking;
            ToasterStatusChip = "Cooking · Pinging daemon...";
        }).ConfigureAwait(false);

        var cookSw = Stopwatch.StartNew();
        try
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(host, notifyPort, 1200).ConfigureAwait(false);
            if (cookSw.ElapsedMilliseconds < 400)
            {
                await Task.Delay((int)(400 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }
            if (ping.Online)
            {
                _main.ApplyVerifiedDaemon(ping, "ping");
                _main.Enqueue(() =>
                {
                    string fw = string.IsNullOrWhiteSpace(ping.FwVersion) ? "unknown" : ping.FwVersion;
                    _main.ShowBanner("Daemon online",
                        $"ps5_toastd v{ping.Version} responded in {ping.LatencyMs} ms (FW {fw}, interactive={ping.SupportsInteractive}).",
                        ping.Conflicts.Count > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
                });
            }
            else
            {
                string diag = string.IsNullOrWhiteSpace(ping.Diagnostic) ? ping.RawMessage : ping.Diagnostic;
                await _main.EnqueueAsync(() =>
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = ping.TcpConnected ? DaemonBadgeState.GenericListener : DaemonBadgeState.Offline;
                    DaemonBadgeText = ping.TcpConnected ? "No ELF · Generic" : "Offline";
                    ActiveElfHeadline = ping.TcpConnected
                        ? $"TCP :{notifyPort} open — not ps5_toastd.elf"
                        : "ps5_toastd.elf not responding";
                    ActiveElfSubline = $"Ping {host}:{notifyPort} failed ({ping.LatencyMs} ms): {diag}";
                    ToasterState = ToasterState.Burnt;
                    ToasterStatusChip = "Burnt · Ping Failed";
                    _main.Log($"PING FAIL {host}:{notifyPort} ({ping.LatencyMs} ms, tcp={ping.TcpConnected}): {diag}");
                    _main.ShowBanner("Daemon unreachable",
                        $"No ps5_toastd ping response on {host}:{notifyPort} ({diag}).",
                        InfoBarSeverity.Warning);
                }).ConfigureAwait(false);
                await _main.ProbeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            await _main.EnqueueAsync(() =>
            {
                ToasterState = ToasterState.Burnt;
                ToasterStatusChip = "Burnt · Ping Error";
                _main.Log($"PING EXCEPTION — {ex.Message}");
                _main.ShowBanner("Ping error", ex.Message, InfoBarSeverity.Error);
            }).ConfigureAwait(false);
        }
        finally
        {
            await _main.EnqueueAsync(() =>
            {
                IsBusy = false;
                BusyStatusText = string.Empty;
            }).ConfigureAwait(false);
        }
    }

    [RelayCommand]
    public async Task StopDaemonAsync()
    {
        if (IsBusy) return;
        string host = string.Empty;
        int notifyPort = 6969;
        await _main.EnqueueAsync(() =>
        {
            host = _main.SelectedHost;
            notifyPort = _main.TcpNotifyPort;
            IsBusy = true;
            BusyStatusText = $"Stopping daemon on {host}:{notifyPort}...";
            ToasterState = ToasterState.Cooking;
            ToasterStatusChip = "Stopping daemon...";
        }).ConfigureAwait(false);

        try
        {
            ToastResult res = await Ps5ToastDaemonClient.StopDaemonAsync(host, notifyPort).ConfigureAwait(false);
            await _main.EnqueueAsync(() =>
            {
                if (res.Ok)
                {
                    ToasterState = ToasterState.Sleeping;
                    ToasterStatusChip = "Sleeping · Daemon Stopped";
                }
                else
                {
                    ToasterState = ToasterState.Burnt;
                    ToasterStatusChip = "Burnt · Stop Failed";
                }
                _main.Log(res.Ok ? $"STOP OK {host}:{notifyPort}" : $"STOP FAIL {host}:{notifyPort} — {res.Err}");
                _main.ShowBanner(
                    res.Ok ? "Daemon stopped" : "Stop failed",
                    res.Ok ? "ps5_toastd exited cleanly." : res.Err,
                    res.Ok ? InfoBarSeverity.Informational : InfoBarSeverity.Warning);
            }).ConfigureAwait(false);
            await _main.ProbeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _main.EnqueueAsync(() =>
            {
                ToasterState = ToasterState.Burnt;
                ToasterStatusChip = "Burnt · Stop Error";
                _main.Log($"STOP EXCEPTION — {ex.Message}");
                _main.ShowBanner("Stop failed", ex.Message, InfoBarSeverity.Error);
            }).ConfigureAwait(false);
        }
        finally
        {
            await _main.EnqueueAsync(() =>
            {
                IsBusy = false;
                BusyStatusText = string.Empty;
            }).ConfigureAwait(false);
        }
    }

    [RelayCommand]
    public async Task ScanLanAsync()
    {
        if (IsScanning) return;
        await _main.EnqueueAsync(() => IsScanning = true).ConfigureAwait(false);
        var progress = new Progress<string>(msg => _main.Enqueue(() => ScanStatusText = msg));
        try
        {
            List<DiscoveredConsole> found = await Ps5LanDiscovery
                .DiscoverAllAsync(_main.EngineUrl, _main.AllowLanEngine, _main.TcpNotifyPort, progress)
                .ConfigureAwait(false);

            await _main.EnqueueAsync(() =>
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
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _main.EnqueueAsync(() => ScanStatusText = $"Scan error: {ex.Message}").ConfigureAwait(false);
        }
        finally
        {
            await _main.EnqueueAsync(() => IsScanning = false).ConfigureAwait(false);
        }
    }

    [RelayCommand]
    public void UseDiscoveredConsole(DiscoveredConsoleVm? item)
    {
        if (item == null) return;
        _main.SelectConsole(item.Console.Host, item.Console.Name, "discovered");
    }

    private async Task RunTestToastWithToasterAsync(Func<Task<ToastResult>> action)
    {
        await _main.EnqueueAsync(() =>
        {
            ToasterState = ToasterState.Cooking;
            ToasterStatusChip = "Cooking · Sending toast...";
        }).ConfigureAwait(false);

        var cookSw = Stopwatch.StartNew();
        try
        {
            ToastResult res = await action().ConfigureAwait(false);
            if (cookSw.ElapsedMilliseconds < 400)
            {
                await Task.Delay((int)(400 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }
            await _main.EnqueueAsync(() =>
            {
                if (res.Ok)
                {
                    ToasterState = ToasterState.Popped;
                    ToasterPopNonce++;
                    ToasterStatusChip = "Click! Toast Delivered";
                }
                else
                {
                    ToasterState = ToasterState.Burnt;
                    ToasterStatusChip = "Burnt · Send Failed";
                }
            }).ConfigureAwait(false);
        }
        catch
        {
            await _main.EnqueueAsync(() =>
            {
                ToasterState = ToasterState.Burnt;
                ToasterStatusChip = "Burnt · Send Error";
            }).ConfigureAwait(false);
            throw;
        }
    }

    [RelayCommand]
    public Task SendTestOrbisAsync() =>
        RunTestToastWithToasterAsync(() => _main.DispatchToastAsync(
            "You have earned a trophy!",
            $"PS5 Debug Toast V1.0.1 · Native cxml:// test ({_main.SelectedHost})",
            "trophy",
            PresetCatalog.UriTrophy));

    [RelayCommand]
    public Task SendTestNativeTrophyAsync() =>
        RunTestToastWithToasterAsync(() => _main.DispatchToastAsync(
            "Touch Grass",
            "PS5 Debug Toast V1.0.1",
            "trophy",
            PresetCatalog.UriTrophy,
            isNativeTrophy: true,
            trophyGrade: "platinum",
            trophyProgress: 100));

    [RelayCommand]
    public Task SendTestInteractiveAsync() =>
        RunTestToastWithToasterAsync(() => _main.DispatchToastAsync(
            "ps5_toastd Interactive Test",
            "Press button to open PS5 Debug Settings",
            "system",
            PresetCatalog.UriSystem,
            isInteractive: true,
            interactiveIcon: "system",
            interactiveIconType: "Predefined",
            actionName: "Open Debug Settings",
            actionUrl: "pssettings:play?function=debug_settings"));

    public void ExportElf(string path)
    {
        if (ElfInfo == null)
        {
            _main.ShowBanner("Payload missing", "Sidecar payloads/ps5_toastd.elf not found.", InfoBarSeverity.Error);
            return;
        }
        try
        {
            File.WriteAllBytes(path, ElfInfo.Bytes);
            _main.ShowBanner("Exported ps5_toastd.elf", $"Saved {ElfInfo.SizeFormatted} to {Path.GetFileName(path)}.", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            _main.ShowBanner("Export failed", ex.Message, InfoBarSeverity.Error);
        }
    }

    public void ExportCSource(string path)
    {
        string? src = PayloadLocator.LoadSourceText(PayloadLocator.DaemonSourceName);
        if (string.IsNullOrEmpty(src))
        {
            _main.ShowBanner("Source missing", "Sidecar payloads/ps5_toastd.c not found.", InfoBarSeverity.Warning);
            return;
        }
        try
        {
            File.WriteAllText(path, src);
            _main.ShowBanner("Exported ps5_toastd.c", $"Saved source to {Path.GetFileName(path)}.", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            _main.ShowBanner("Export failed", ex.Message, InfoBarSeverity.Error);
        }
    }

    public void ExportJsListener(string path)
    {
        try
        {
            File.WriteAllText(path, CompanionPayloads.BuildCustomPsNotifyPlusJs(_main.TcpNotifyPort));
            _main.ShowBanner("Exported customPSNotify_plus.js", $"Saved listener for TCP :{_main.TcpNotifyPort}.", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            _main.ShowBanner("Export failed", ex.Message, InfoBarSeverity.Error);
        }
    }
}
