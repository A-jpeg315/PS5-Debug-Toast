using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly DispatcherQueue _dispatcher;
    private readonly List<string> _logLines = [];
    private const int MaxLogLines = 200;

    public AppSettings Settings { get; }
    public PresetDeckViewModel PresetDeck { get; }
    public ToastStudioViewModel Studio { get; }
    public SequenceDirectorViewModel Sequences { get; }
    public ConsoleHubViewModel Hub { get; }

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
    public partial bool IsNativeIconReady { get; set; } = true;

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
    public partial string FooterStatus { get; set; } = "Ready";

    [ObservableProperty]
    public partial string FooterTransportBadge { get; set; } = "Auto";

    [ObservableProperty]
    public partial int SelectedNavIndex { get; set; }

    public ConsoleHealthReport? LastHealth { get; private set; }

    public string TransportFidelityBadge =>
        IsDaemonOnline ? $"Daemon :{TcpNotifyPort} · Native + Interactive"
        : IsBridgeOnlyFallback ? "PS5Upload · Text-Only Fallback"
        : IsNativeIconReady ? $"ELF :{ElfLoaderPort} · Native Icons"
        : "Offline · Check PS5";

    public event Action<int>? NavigationRequested;

    public MainViewModel(AppSettings settings, DispatcherQueue dispatcher)
    {
        Settings = settings;
        _dispatcher = dispatcher;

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

        TransportMode = settings.TransportMode;
        FooterTransportBadge = ToastRouter.ModeDisplayName(TransportMode);
        PayloadFileInfo? daemonElf = PayloadLocator.TryLoadDaemonElf();
        Log($"PS5 Debug Toast V1.0.1 initialized · Sidecar ps5_toastd.elf ({daemonElf?.SizeFormatted ?? "missing"})");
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

    public void Enqueue(Action action)
    {
        if (_dispatcher.HasThreadAccess) action();
        else _dispatcher.TryEnqueue(() => action());
    }

    public void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        Enqueue(() =>
        {
            _logLines.Add(line);
            if (_logLines.Count > MaxLogLines)
            {
                _logLines.RemoveAt(0);
            }
            LogText = string.Join(Environment.NewLine, _logLines);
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
        _logLines.Clear();
        LogText = string.Empty;
    }

    [RelayCommand]
    public async Task ProbeAsync()
    {
        if (IsProbing) return;
        IsProbing = true;
        ConnectionStatusText = "Probing...";
        try
        {
            string host = SelectedHost;
            int elfPort = ElfLoaderPort;
            int notifyPort = TcpNotifyPort;
            string eng = EngineUrl;
            bool allowLan = AllowLanEngine;

            ConsoleHealthReport report = await Ps5LanDiscovery
                .ProbeConsoleHealthAsync(host, elfPort, notifyPort, eng, allowLan)
                .ConfigureAwait(false);

            Enqueue(() =>
            {
                LastHealth = report;
                if (!string.IsNullOrEmpty(report.ConsoleName))
                {
                    SelectedConsoleName = report.ConsoleName;
                }

                IsDaemonOnline = report.DaemonOnline;
                IsNativeIconReady = report.SupportsNativeIcons;
                IsBridgeOnlyFallback = !report.SupportsNativeIcons && !report.Notify6969Open && report.Ps5UploadOnline;
                ConnectionStatusText = report.RecommendedTransport;
                ConnectionDetailText = report.Summary;
                FooterStatus = report.Summary;
                OnPropertyChanged(nameof(TransportFidelityBadge));

                Hub.ApplyHealthReport(report);
                Studio.RefreshPreviewFidelity();
                Log($"Probe {host}: {report.Summary}");
            });
        }
        catch (Exception ex)
        {
            Enqueue(() =>
            {
                ConnectionStatusText = "Probe Error";
                ConnectionDetailText = ex.Message;
                Log($"Probe error: {ex.Message}");
            });
        }
        finally
        {
            Enqueue(() => IsProbing = false);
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
