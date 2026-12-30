using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.Core;
using PS5DebugToast.WinUI.Services;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly DispatcherQueue _dispatcher;
    private readonly List<string> _logLines = [];
    private readonly Lock _logLock = new();
    private CancellationTokenSource? _probeCts;
    private long _probeGeneration;
    private const int MaxLogLines = 200;

    public LocService Loc { get; } = new();
    public AppSettings Settings { get; }
    public PresetDeckViewModel PresetDeck { get; }
    public ToastStudioViewModel Studio { get; }
    public SequenceDirectorViewModel Sequences { get; }
    public ConsoleHubViewModel Hub { get; }
    public SettingsViewModel SettingsVm { get; }

    public ObservableCollection<SavedConsoleEntry> SavedConsoles { get; } = [];
    public ObservableCollection<TransportOptionVm> TransportOptions { get; } =
    [
        new("auto", "Auto (Smart)", "ps5_toastd :6969 -> ELF :9021 -> PS5Upload fallback", "\uE945"),
        new("daemon", "Daemon :6969", "Fastest (<10 ms) · Native icons + Interactive buttons", "\uE756"),
        new("elfldr", "Direct ELF :9021", "One-shot ET_DYN ELF · Native cxml:// icons", "\uE950"),
        new("ps5upload", "PS5Upload Bridge", "Optional HTTP :19113 · Text-only fallback", "\uE753")
    ];

    [ObservableProperty]
    public partial string SelectedHost { get; set; }

    [ObservableProperty]
    public partial string SelectedConsoleName { get; set; }

    [ObservableProperty]
    public partial string TransportMode { get; set; }

    [ObservableProperty]
    public partial int ElfLoaderPort { get; set; }

    [ObservableProperty]
    public partial int TcpNotifyPort { get; set; }

    [ObservableProperty]
    public partial string EngineUrl { get; set; }

    [ObservableProperty]
    public partial bool AllowLanEngine { get; set; }

    [ObservableProperty]
    public partial string ConnectionStatusText { get; set; } = "Probing...";

    [ObservableProperty]
    public partial string ConnectionDetailText { get; set; } = "Checking PS5 services";

    [ObservableProperty]
    public partial ConsoleConnectionState ConnectionState { get; set; } = ConsoleConnectionState.NoHost;

    [ObservableProperty]
    public partial string ActiveElfStatusText { get; set; } = "Not checked yet";

    [ObservableProperty]
    public partial string LastProbedText { get; set; } = "Not checked yet";

    [ObservableProperty]
    public partial bool IsNativeIconReady { get; set; }

    [ObservableProperty]
    public partial bool IsDaemonOnline { get; set; }

    [ObservableProperty]
    public partial bool IsBridgeOnlyFallback { get; set; }

    [ObservableProperty]
    public partial bool IsProbing { get; set; }

    [ObservableProperty]
    public partial bool IsInfoBarOpen { get; set; }

    [ObservableProperty]
    public partial string InfoBarTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string InfoBarMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial InfoBarSeverity InfoBarSeverity { get; set; } = InfoBarSeverity.Informational;

    [ObservableProperty]
    public partial bool IsLogOpen { get; set; }

    [ObservableProperty]
    public partial string LogText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int LogCount { get; set; }

    [ObservableProperty]
    public partial bool ReduceMotion { get; set; }

    [ObservableProperty]
    public partial double ContentFontSize { get; set; } = 14.0;

    [ObservableProperty]
    public partial bool HighContrastFocus { get; set; }

    [ObservableProperty]
    public partial bool ShowKeyboardHints { get; set; } = true;

    public string LogButtonLabel => LogCount > 0 ? Loc.Format("LogWithCount", LogCount) : Loc["Log"];

    public event Action<string>? ThemeChanged;
    public event Action<bool>? HighContrastFocusChanged;

    [ObservableProperty]
    public partial string FooterStatus { get; set; } = "Ready";

    [ObservableProperty]
    public partial string FooterTransportBadge { get; set; } = "Auto";

    [ObservableProperty]
    public partial int SelectedNavIndex { get; set; }

    public ConsoleHealthReport? LastHealth { get; private set; }

    public string TransportFidelityBadge =>
        IsDaemonOnline ? $"Connected · ELF :{TcpNotifyPort} (Native + Interactive)"
        : IsBridgeOnlyFallback ? "PS5Upload · Text-Only Fallback"
        : IsNativeIconReady ? $"ELF Loader :{ElfLoaderPort} · Native Icons"
        : "Offline · Check PS5";

    public event Action<int>? NavigationRequested;

    public MainViewModel(AppSettings settings, DispatcherQueue dispatcher)
    {
        Settings = settings;
        _dispatcher = dispatcher;
        Loc.SetLanguage(settings.Language, notifyEvenIfSame: true);

        ReduceMotion = settings.ReduceMotion;
        ContentFontSize = 14.0 * (settings.TextScalePercent is 100 or 115 or 130 ? settings.TextScalePercent : 100) / 100.0;
        HighContrastFocus = settings.HighContrastFocus;
        ShowKeyboardHints = settings.ShowKeyboardHints;

        SelectedHost = settings.SelectedConsoleHost;
        SelectedConsoleName = settings.SelectedConsoleName;
        ElfLoaderPort = settings.ElfLoaderPort;
        TcpNotifyPort = settings.TcpNotifyPort;
        EngineUrl = settings.EngineUrl;
        AllowLanEngine = settings.AllowLanEngine;

        EnsureConsoleInSaved(SelectedHost, SelectedConsoleName, "saved");
        foreach (SavedConsoleEntry sc in Settings.SavedConsoles)
        {
            SavedConsoles.Add(sc);
        }

        PresetDeck = new PresetDeckViewModel(this);
        Studio = new ToastStudioViewModel(this);
        Sequences = new SequenceDirectorViewModel(this);
        Hub = new ConsoleHubViewModel(this);
        SettingsVm = new SettingsViewModel(this);

        FooterStatus = Loc["Ready"];
        ConnectionStatusText = Loc["StatusOffline"];
        Loc.LanguageChanged += _ => RefreshLocalizedDynamicStrings();

        TransportMode = settings.TransportMode;
        FooterTransportBadge = ToastRouter.ModeDisplayName(TransportMode);
        PayloadFileInfo? daemonElf = PayloadLocator.TryLoadDaemonElf();
        Log($"PS5 Debug Toast V1.0.1 initialized · Sidecar ps5_toastd.elf ({daemonElf?.SizeFormatted ?? "missing"})");
    }

    public void ApplyThemeMode(string mode) => ThemeChanged?.Invoke(mode);

    public void ApplyHighContrastFocus(bool enabled)
    {
        HighContrastFocus = enabled;
        HighContrastFocusChanged?.Invoke(enabled);
    }

    public void RefreshLocalizedDynamicStrings()
    {
        OnPropertyChanged(nameof(LogButtonLabel));
        ConnectionStatusText = ConnectionState switch
        {
            ConsoleConnectionState.DaemonActive => Loc.Format("StatusConnectedElf", LastHealth?.DaemonVersion is { Length: > 0 } dv ? dv : "?"),
            ConsoleConnectionState.GenericListener => Loc.Format("StatusConnectedNotify", TcpNotifyPort),
            ConsoleConnectionState.ElfLoaderReady => Loc["StatusPs5OnlineNoElf"],
            ConsoleConnectionState.BridgeOnly => Loc["StatusBridgeOnly"],
            ConsoleConnectionState.NoHost => Loc["StatusEnterIp"],
            ConsoleConnectionState.Probing => Loc["StatusProbing"],
            ConsoleConnectionState.Error => LastHealth?.HostValidationError.Length > 0 ? Loc["StatusInvalidIp"] : Loc["StatusProbeError"],
            _ => Loc["StatusOffline"]
        };
        Hub.RefreshLocalizedLabels();
    }

    partial void OnSelectedHostChanged(string value)
    {
        if (SecurityGuard.ValidateConsoleHost(value, out string clean, out _))
        {
            Settings.SelectedConsoleHost = clean;
            SettingsStore.SaveSettings(Settings);
        }
    }

    partial void OnTransportModeChanged(string value)
    {
        Settings.TransportMode = value;
        FooterTransportBadge = ToastRouter.ModeDisplayName(value);
        if (Studio == null) return;
        SettingsStore.SaveSettings(Settings);
        OnPropertyChanged(nameof(TransportFidelityBadge));
        Studio.RefreshPreviewFidelity();
    }

    partial void OnElfLoaderPortChanged(int value)
    {
        if (value is >= 1 and <= 65535)
        {
            Settings.ElfLoaderPort = value;
            SettingsStore.SaveSettings(Settings);
        }
    }

    partial void OnTcpNotifyPortChanged(int value)
    {
        if (value is >= 1 and <= 65535)
        {
            Settings.TcpNotifyPort = value;
            SettingsStore.SaveSettings(Settings);
        }
    }

    partial void OnEngineUrlChanged(string value)
    {
        Settings.EngineUrl = value;
        SettingsStore.SaveSettings(Settings);
    }

    partial void OnAllowLanEngineChanged(bool value)
    {
        Settings.AllowLanEngine = value;
        SettingsStore.SaveSettings(Settings);
    }

    public void RequestNavigate(int index)
    {
        SelectedNavIndex = index;
        NavigationRequested?.Invoke(index);
    }

    public void ApplyIdleNoProbeState()
    {
        ConnectionState = string.IsNullOrWhiteSpace(SelectedHost) ? ConsoleConnectionState.NoHost : ConsoleConnectionState.Offline;
        ConnectionStatusText = string.IsNullOrWhiteSpace(SelectedHost) ? Loc["StatusEnterIp"] : Loc["StatusOffline"];
        ConnectionDetailText = "Auto-probe disabled in Settings. Click Re-Probe when ready.";
        ActiveElfStatusText = "Not probed yet";
        FooterStatus = Loc["Ready"];
        Hub.ApplyIdleSkippedProbeState();
    }

    public void SelectConsole(string host, string? name = null, string source = "manual")
    {
        if (!SecurityGuard.ValidateConsoleHost(host, out string clean, out string err))
        {
            ShowBanner("Invalid console address", err, InfoBarSeverity.Warning);
            return;
        }
        SelectedHost = clean;
        SelectedConsoleName = SecurityGuard.SanitizeText(name, 64);
        Settings.SelectedConsoleName = SelectedConsoleName;
        EnsureConsoleInSaved(clean, SelectedConsoleName, source);
        SettingsStore.SaveSettings(Settings);
        _ = ProbeAsync();
    }

    private void EnsureConsoleInSaved(string host, string? name, string source)
    {
        if (string.IsNullOrWhiteSpace(host)) return;
        SavedConsoleEntry? existing = Settings.SavedConsoles.FirstOrDefault(c =>
            string.Equals(c.Host, host, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            if (!string.IsNullOrEmpty(name)) existing.Name = name;
            return;
        }
        var entry = new SavedConsoleEntry { Host = host, Name = name ?? string.Empty, Source = source };
        Settings.SavedConsoles.Insert(0, entry);
        if (Settings.SavedConsoles.Count > 16)
        {
            Settings.SavedConsoles.RemoveAt(Settings.SavedConsoles.Count - 1);
        }
        Enqueue(() =>
        {
            if (!SavedConsoles.Any(c => string.Equals(c.Host, entry.Host, StringComparison.OrdinalIgnoreCase)))
            {
                SavedConsoles.Insert(0, entry);
            }
        });
    }

    partial void OnLogCountChanged(int value) => OnPropertyChanged(nameof(LogButtonLabel));

    public void CommitHostAndProbe(string? rawHost, bool forceProbe = false)
    {
        string trimmed = (rawHost ?? string.Empty).Trim();
        string previous = (SelectedHost ?? string.Empty).Trim();
        bool changed = !string.Equals(trimmed, previous, StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrEmpty(trimmed))
        {
            if (changed)
            {
                SelectedHost = string.Empty;
            }
            if (changed || forceProbe)
            {
                _ = ProbeAsync();
            }
            return;
        }

        if (!SecurityGuard.ValidateConsoleHost(trimmed, out string clean, out string err))
        {
            if (changed || forceProbe)
            {
                ShowBanner("Invalid console address", err, InfoBarSeverity.Warning);
                Log($"HOST INVALID '{trimmed}': {err}");
            }
            return;
        }

        if (changed)
        {
            SelectedHost = clean;
            EnsureConsoleInSaved(clean, SelectedConsoleName, "manual");
            SettingsStore.SaveSettings(Settings);
        }

        if (changed || forceProbe || ConnectionState is ConsoleConnectionState.NoHost or ConsoleConnectionState.Offline or ConsoleConnectionState.Error)
        {
            _ = ProbeAsync();
        }
    }

    public void Enqueue(Action action)
    {
        if (_dispatcher.HasThreadAccess) action();
        else _dispatcher.TryEnqueue(() => action());
    }

    public Task EnqueueAsync(Action action)
    {
        if (_dispatcher.HasThreadAccess)
        {
            action();
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool enqueued = _dispatcher.TryEnqueue(() =>
        {
            try
            {
                action();
                tcs.TrySetResult();
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
        if (!enqueued)
        {
            tcs.TrySetResult();
        }
        return tcs.Task;
    }

    public void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        Enqueue(() =>
        {
            lock (_logLock)
            {
                _logLines.Add(line);
                if (_logLines.Count > MaxLogLines)
                {
                    _logLines.RemoveAt(0);
                }
                LogCount = _logLines.Count;
                LogText = string.Join(Environment.NewLine, _logLines);
            }
        });
    }

    public void ShowBanner(string title, string message, InfoBarSeverity severity)
    {
        Enqueue(() =>
        {
            InfoBarTitle = title;
            InfoBarMessage = message;
            InfoBarSeverity = severity;
            IsInfoBarOpen = true;
        });
    }

    [RelayCommand]
    public void ToggleLog() => IsLogOpen = !IsLogOpen;

    [RelayCommand]
    public void ClearLog()
    {
        Enqueue(() =>
        {
            lock (_logLock)
            {
                _logLines.Clear();
                LogCount = 0;
                LogText = string.Empty;
            }
        });
    }

    public void ApplyVerifiedDaemon(DaemonStatus daemon, string sourceNote)
    {
        Enqueue(() =>
        {
            string ver = string.IsNullOrWhiteSpace(daemon.Version) ? "?" : daemon.Version;
            string nowText = $"Checked {DateTime.Now:HH:mm:ss}";

            IsDaemonOnline = true;
            IsNativeIconReady = true;
            IsBridgeOnlyFallback = false;
            ConnectionState = ConsoleConnectionState.DaemonActive;
            ConnectionStatusText = $"Connected · ELF v{ver}";
            ActiveElfStatusText = $"ps5_toastd.elf ACTIVE (v{ver} · :{TcpNotifyPort})";
            ConnectionDetailText = daemon.SupportsInteractive
                ? $"ps5_toastd v{ver} online on :{TcpNotifyPort} · Native icons + Interactive buttons ({daemon.LatencyMs} ms)"
                : $"ps5_toastd v{ver} online on :{TcpNotifyPort} · Native icons ({daemon.LatencyMs} ms)";
            LastProbedText = nowText;
            FooterStatus = ConnectionDetailText;
            OnPropertyChanged(nameof(TransportFidelityBadge));

            Hub.ApplyDaemonPing(daemon, nowText);
            Studio.RefreshPreviewFidelity();
            Log($"DAEMON ACTIVE ({sourceNote}) {SelectedHost}:{TcpNotifyPort} -> v{ver} ({daemon.LatencyMs} ms, fw={(string.IsNullOrEmpty(daemon.FwVersion) ? "unknown" : daemon.FwVersion)}, pid={daemon.Pid})");
        });
    }

    public string BuildDiagnosticReport()
    {
        PayloadFileInfo? elf = PayloadLocator.TryLoadDaemonElf();
        CultureInfo inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("=== PS5 Debug Toast Diagnostics ===");
        sb.AppendLine(inv, $"Captured: {DateTimeOffset.Now:O}");
        sb.AppendLine("App Version: V1.0.1 (WinUI 3)");
        sb.AppendLine(inv, $"Target Host: {(string.IsNullOrWhiteSpace(SelectedHost) ? "(empty)" : SelectedHost)}");
        sb.AppendLine(inv, $"Console Name: {(string.IsNullOrWhiteSpace(SelectedConsoleName) ? "(unknown)" : SelectedConsoleName)}");
        sb.AppendLine(inv, $"Transport Mode: {TransportMode} | ELF Port: {ElfLoaderPort} | Notify/Daemon Port: {TcpNotifyPort}");
        sb.AppendLine(inv, $"Engine URL: {EngineUrl} | Allow LAN Engine: {AllowLanEngine}");
        sb.AppendLine(inv, $"Sidecar ELF: {(elf != null ? $"{elf.FileName} ({elf.SizeFormatted}, SHA-256={elf.ShortSha256}..., Path={elf.FullPath})" : "MISSING")}");
        sb.AppendLine(inv, $"UI State: {ConnectionState} | Pill='{ConnectionStatusText}' | IsProbing={IsProbing} | HubBusy={Hub.IsBusy} | DaemonBadge='{Hub.DaemonBadgeText}'");
        sb.AppendLine(inv, $"Active ELF: {ActiveElfStatusText}");
        sb.AppendLine(inv, $"Last Probed: {LastProbedText}");
        sb.AppendLine(inv, $"Daemon Telemetry: FW={Hub.DaemonFirmwareText} | PID={Hub.DaemonPidText} | RestMode={Hub.DaemonRestModeText} | Resumes={Hub.DaemonResumesText} | kstuff={Hub.DaemonKstuffText} | Gate={Hub.DaemonKstuffGateText} | ShadowMount={Hub.DaemonShadowMountText}");
        sb.AppendLine(inv, $"Companions: {Hub.DaemonCompanionsText}");
        if (Hub.HasDaemonConflicts)
        {
            sb.AppendLine(inv, $"Conflicts: {Hub.DaemonConflictsText}");
        }
        sb.AppendLine();
        sb.AppendLine("--- Service Health Matrix ---");
        if (LastHealth != null)
        {
            foreach (ServiceProbeResult s in LastHealth.Services)
            {
                sb.AppendLine(inv, $"  [{(s.Online ? "OPEN" : "DOWN")}] {s.Label} ({s.PortText}): {s.StatusText} — {s.Detail}");
            }
            if (LastHealth.Diagnostics.Count > 0)
            {
                sb.AppendLine("Probe Diagnostics:");
                foreach (string d in LastHealth.Diagnostics)
                {
                    sb.AppendLine(inv, $"  - {d}");
                }
            }
        }
        else
        {
            sb.AppendLine("  (No completed health report yet)");
        }
        sb.AppendLine();
        sb.AppendLine("--- Recent Activity Log ---");
        lock (_logLock)
        {
            foreach (string line in _logLines.TakeLast(60))
            {
                sb.AppendLine(line);
            }
        }
        return sb.ToString();
    }

    [RelayCommand]
    public async Task ProbeAsync()
    {
        long myGen = Interlocked.Increment(ref _probeGeneration);
        CancellationTokenSource? prev = Interlocked.Exchange(ref _probeCts, null);
        if (prev != null)
        {
            try { prev.Cancel(); } catch { }
            prev.Dispose();
        }
        var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _probeCts, cts);
        CancellationToken ct = cts.Token;

        try
        {
            string host = string.Empty;
            int elfPort = 9021;
            int notifyPort = 6969;
            string eng = string.Empty;
            bool allowLan = false;

            await EnqueueAsync(() =>
            {
                host = (SelectedHost ?? string.Empty).Trim();
                elfPort = ElfLoaderPort;
                notifyPort = TcpNotifyPort;
                eng = EngineUrl;
                allowLan = AllowLanEngine;

                IsProbing = true;
                ConnectionState = ConsoleConnectionState.Probing;
                ConnectionStatusText = "Probing...";
                ConnectionDetailText = string.IsNullOrEmpty(host) ? "No PS5 IP configured" : $"Checking {host}...";
            }).ConfigureAwait(false);

            if (ct.IsCancellationRequested || myGen != Volatile.Read(ref _probeGeneration))
            {
                return;
            }

            ConsoleHealthReport report = await Ps5LanDiscovery
                .ProbeConsoleHealthAsync(host, elfPort, notifyPort, eng, allowLan, ct)
                .ConfigureAwait(false);

            if (ct.IsCancellationRequested || myGen != Volatile.Read(ref _probeGeneration))
            {
                return;
            }

            await EnqueueAsync(() =>
            {
                if (myGen != Volatile.Read(ref _probeGeneration)) return;

                string nowText = $"Checked {DateTime.Now:HH:mm:ss}";
                LastHealth = report;
                LastProbedText = nowText;
                if (!string.IsNullOrEmpty(report.ConsoleName))
                {
                    SelectedConsoleName = report.ConsoleName;
                }

                IsDaemonOnline = report.DaemonOnline;
                IsNativeIconReady = report.SupportsNativeIcons;
                IsBridgeOnlyFallback = !report.SupportsNativeIcons && !report.Notify6969Open && report.Ps5UploadOnline;

                if (string.IsNullOrWhiteSpace(host))
                {
                    ConnectionState = ConsoleConnectionState.NoHost;
                    ConnectionStatusText = "Enter PS5 IP";
                    ActiveElfStatusText = "No PS5 IP configured";
                }
                else if (!string.IsNullOrEmpty(report.HostValidationError))
                {
                    ConnectionState = ConsoleConnectionState.Error;
                    ConnectionStatusText = "Invalid PS5 IP";
                    ActiveElfStatusText = report.HostValidationError;
                }
                else if (report.DaemonOnline)
                {
                    ConnectionState = ConsoleConnectionState.DaemonActive;
                    ConnectionStatusText = $"Connected · ELF v{report.DaemonVersion}";
                    ActiveElfStatusText = $"ps5_toastd.elf ACTIVE (v{report.DaemonVersion} · :{notifyPort})";
                }
                else if (report.Notify6969Open)
                {
                    ConnectionState = ConsoleConnectionState.GenericListener;
                    ConnectionStatusText = $"Connected · Notify :{notifyPort}";
                    ActiveElfStatusText = $"No ps5_toastd.elf active (generic listener on :{notifyPort})";
                }
                else if (report.ElfPrimaryOpen || report.Elf9021Open || report.Elf9020Open)
                {
                    int openElfPort = report.Elf9021Open ? 9021 : (report.ElfPrimaryOpen ? elfPort : 9020);
                    ConnectionState = ConsoleConnectionState.ElfLoaderReady;
                    ConnectionStatusText = "PS5 Online · ELF Inactive";
                    ActiveElfStatusText = $"No .elf active (elfldr :{openElfPort} ready to deploy)";
                }
                else if (report.Ps5UploadOnline)
                {
                    ConnectionState = ConsoleConnectionState.BridgeOnly;
                    ConnectionStatusText = "Bridge Only · No ELF";
                    ActiveElfStatusText = "No .elf active (PS5Upload text-only fallback)";
                }
                else
                {
                    ConnectionState = ConsoleConnectionState.Offline;
                    ConnectionStatusText = "Offline";
                    ActiveElfStatusText = "No .elf active (Console unreachable)";
                }

                ConnectionDetailText = report.Summary;
                FooterStatus = report.Summary;
                OnPropertyChanged(nameof(TransportFidelityBadge));

                if (string.IsNullOrWhiteSpace(host))
                {
                    Hub.ApplyNoHostState(report, nowText);
                }
                else
                {
                    Hub.ApplyHealthReport(report, nowText);
                }
                Studio.RefreshPreviewFidelity();

                Log($"Probe {(string.IsNullOrEmpty(host) ? "(empty)" : host)}: {report.Summary}");
                foreach (string d in report.Diagnostics)
                {
                    Log($"  • {d}");
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer ProbeAsync call.
        }
        catch (Exception ex)
        {
            await EnqueueAsync(() =>
            {
                if (myGen != Volatile.Read(ref _probeGeneration)) return;
                ConnectionState = ConsoleConnectionState.Error;
                ConnectionStatusText = "Probe Error";
                ConnectionDetailText = ex.Message;
                ActiveElfStatusText = "Probe failed — see Activity Log";
                LastProbedText = $"Error {DateTime.Now:HH:mm:ss}";
                Log($"Probe error: {ex.Message}");
            }).ConfigureAwait(false);
        }
        finally
        {
            if (myGen == Volatile.Read(ref _probeGeneration))
            {
                await EnqueueAsync(() =>
                {
                    if (myGen == Volatile.Read(ref _probeGeneration))
                    {
                        IsProbing = false;
                    }
                }).ConfigureAwait(false);
            }
            if (ReferenceEquals(Volatile.Read(ref _probeCts), cts))
            {
                Interlocked.CompareExchange(ref _probeCts, null, cts);
                cts.Dispose();
            }
        }
    }

    public async Task<ToastResult> DispatchToastAsync(
        string title,
        string? subtitle,
        string? iconKey,
        string? iconUri,
        bool isInteractive = false,
        string? interactiveIcon = null,
        string interactiveIconType = "Predefined",
        string? actionName = null,
        string? actionUrl = null,
        string channelType = "Downloads",
        bool isNativeTrophy = false,
        string trophyGrade = "gold",
        int trophyProgress = 100,
        bool isNativeTemplate = false,
        string nativeTemplate = "custom_a",
        string extraMessage = "",
        string nativeIcon = "",
        string soundEffect = "default",
        int indicatorValue = 75,
        string deviceType = "game",
        string batteryState = "",
        CancellationToken ct = default)
    {
        var opts = new ToastRequestOptions
        {
            Host = SelectedHost,
            ConsoleName = SelectedConsoleName,
            Mode = TransportMode,
            ElfLoaderPort = ElfLoaderPort,
            TcpNotifyPort = TcpNotifyPort,
            EngineUrl = EngineUrl,
            AllowLanEngine = AllowLanEngine,
            Title = title,
            Subtitle = subtitle ?? string.Empty,
            IconUri = iconUri ?? string.Empty,
            IsInteractive = isInteractive,
            InteractiveIcon = interactiveIcon ?? "download",
            InteractiveIconType = interactiveIconType,
            ActionName = actionName ?? string.Empty,
            ActionUrl = actionUrl ?? string.Empty,
            ChannelType = channelType,
            IsNativeTrophy = isNativeTrophy,
            TrophyGrade = trophyGrade,
            TrophyProgress = trophyProgress,
            IsNativeTemplate = isNativeTemplate,
            NativeTemplate = nativeTemplate,
            ExtraMessage = extraMessage,
            NativeIcon = nativeIcon,
            SoundEffect = soundEffect,
            IndicatorValue = indicatorValue,
            DeviceType = deviceType,
            BatteryState = batteryState
        };

        ToastResult res = await ToastRouter.SendAsync(opts, ct).ConfigureAwait(false);

        var entry = new SendHistoryEntry
        {
            Timestamp = DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.CurrentCulture),
            ConsoleHost = SelectedHost,
            Transport = res.TransportUsed,
            LatencyMs = res.LatencyMs,
            Ok = res.Ok,
            Title = title,
            Subtitle = subtitle ?? string.Empty,
            IconKey = iconKey ?? "default",
            IconUri = iconUri ?? string.Empty,
            Detail = res.Ok ? (string.IsNullOrEmpty(res.IconWarning) ? "Delivered" : res.IconWarning) : res.Err,
            IsInteractive = isInteractive,
            InteractiveIconType = isInteractive ? interactiveIconType : string.Empty,
            IsNativeTrophy = isNativeTrophy,
            TrophyGrade = isNativeTrophy ? SecurityGuard.NormalizeTrophyGrade(trophyGrade) : string.Empty,
            IsNativeTemplate = isNativeTemplate,
            NativeTemplate = isNativeTemplate ? SecurityGuard.NormalizeNativeTemplate(nativeTemplate) : string.Empty,
            NativeIcon = isNativeTemplate ? SecurityGuard.SanitizeText(nativeIcon, 64) : string.Empty,
            IndicatorValue = Math.Clamp(indicatorValue, 0, 100),
            DeviceType = isNativeTemplate ? deviceType : string.Empty,
            BatteryState = isNativeTemplate ? batteryState : string.Empty,
            ChannelType = SecurityGuard.NormalizeChannelType(channelType),
            SoundEffect = SecurityGuard.NormalizeSoundEffect(soundEffect),
            ExtraMessage = isNativeTemplate ? SecurityGuard.SanitizeText(extraMessage, SecurityGuard.MaxSubtitleLength) : string.Empty,
            ActionName = actionName ?? string.Empty,
            ActionUrl = actionUrl ?? string.Empty
        };

        Enqueue(() =>
        {
            Studio.RecordHistory(entry);
            if (res.Ok)
            {
                FooterStatus = $"Sent via {res.TransportUsed} ({res.LatencyMs} ms): {title}";
                Log($"SENT [{res.TransportUsed}] {res.LatencyMs}ms — {title}");
                if (!string.IsNullOrEmpty(res.IconWarning))
                {
                    ShowBanner("Sent with notice", res.IconWarning, InfoBarSeverity.Warning);
                }
                else
                {
                    IsInfoBarOpen = false;
                }

                if (res.TransportUsed.StartsWith("Daemon:", StringComparison.OrdinalIgnoreCase) && !IsDaemonOnline)
                {
                    IsDaemonOnline = true;
                    IsNativeIconReady = true;
                    IsBridgeOnlyFallback = false;
                    ConnectionState = ConsoleConnectionState.DaemonActive;
                    ConnectionStatusText = $"Connected · ELF (:{TcpNotifyPort})";
                    ActiveElfStatusText = $"ps5_toastd.elf responding on :{TcpNotifyPort} — verifying...";
                    OnPropertyChanged(nameof(TransportFidelityBadge));
                    Studio.RefreshPreviewFidelity();
                    _ = ProbeAsync();
                }
                else if (res.TransportUsed.StartsWith("ELF:", StringComparison.OrdinalIgnoreCase) &&
                         ConnectionState is ConsoleConnectionState.Offline or ConsoleConnectionState.NoHost or ConsoleConnectionState.Error)
                {
                    IsNativeIconReady = true;
                    IsBridgeOnlyFallback = false;
                    ConnectionState = ConsoleConnectionState.ElfLoaderReady;
                    ConnectionStatusText = "PS5 Online · ELF Inactive";
                    ActiveElfStatusText = $"One-shot ELF delivered — checking :{ElfLoaderPort}...";
                    OnPropertyChanged(nameof(TransportFidelityBadge));
                    Studio.RefreshPreviewFidelity();
                    _ = ProbeAsync();
                }
            }
            else
            {
                FooterStatus = $"Send failed: {res.Err}";
                Log($"FAIL [{res.TransportUsed}] — {res.Err}");
                ShowBanner("Toast failed", res.Err, InfoBarSeverity.Error);
            }
        });
        return res;
    }
}
