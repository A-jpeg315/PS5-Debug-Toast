using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PS5DebugToast.Core;

namespace PS5DebugToast.Desktop.ViewModels;

public static class BrushHelper
{
    public static IBrush FromHex(string? hex)
    {
        if (!string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out Color c))
        {
            return new SolidColorBrush(c);
        }
        return new SolidColorBrush(Color.Parse("#FF2E8BFF"));
    }

    public static IBrush TintFromHex(string? hex, byte alpha = 0x28)
    {
        if (!string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out Color c))
        {
            return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        }
        return new SolidColorBrush(Color.FromArgb(alpha, 0x2E, 0x8B, 0xFF));
    }

    public static Geometry? Geo(string key) =>
        Application.Current is { } app && app.TryFindResource(key, out object? res) ? res as Geometry : null;

    public static string IconResourceKey(string? lucideKey) => lucideKey switch
    {
        "trophy" => "IconTrophy",
        "star" => "IconStar",
        "download" => "IconDownload",
        "terminal" => "IconTerminal",
        "cpu" => "IconCpu",
        "ban" => "IconBan",
        "cloud" => "IconCloud",
        "users" => "IconUsers",
        "video" => "IconVideo",
        "mic" => "IconMic",
        "wifi" => "IconWifi",
        "shield-x" => "IconShieldX",
        "sparkles" => "IconSparkles",
        "gamepad-2" => "IconGamepad",
        "list-ordered" => "IconList",
        "send" => "IconSend",
        "play" => "IconPlay",
        "square" => "IconStop",
        "refresh-cw" => "IconRefresh",
        _ => "IconBell"
    };
}

public sealed partial class DesktopCategoryVm : ObservableObject
{
    public string Name { get; }
    public string IconKey { get; }
    public IBrush AccentBrush { get; }

    [ObservableProperty] public partial int Count { get; set; }
    [ObservableProperty] public partial bool IsSelected { get; set; }

    public string DisplayLabel => $"{Name} ({Count})";

    public DesktopCategoryVm(string name, int count, bool isSelected)
    {
        Name = name;
        IconKey = BrushHelper.IconResourceKey(PresetCatalog.CategoryIconKey(name));
        AccentBrush = BrushHelper.FromHex(PresetCatalog.CategoryColorHex(name));
        Count = count;
        IsSelected = isSelected;
    }

    partial void OnCountChanged(int value) => OnPropertyChanged(nameof(DisplayLabel));
}

public sealed partial class DesktopPresetCardVm : ObservableObject
{
    public PresetItem Item { get; }
    public string Title => Item.Title;
    public string Subtitle => Item.Subtitle;
    public string Category => Item.Category;
    public string IconKey { get; }
    public Geometry? IconGeometry => BrushHelper.Geo(IconKey);
    public IBrush AccentBrush { get; }
    public IBrush AccentBgBrush { get; }

    [ObservableProperty] public partial bool IsFavorite { get; set; }
    [ObservableProperty] public partial string HotkeyLabel { get; set; } = string.Empty;

    public DesktopPresetCardVm(PresetItem item, bool isFavorite)
    {
        Item = item;
        Ps5IconOption opt = PresetCatalog.FindIconByKey(item.IconKey);
        string hex = item.IconKey != "default" ? opt.AccentHex : PresetCatalog.CategoryColorHex(item.Category);
        string lucide = item.IconKey != "default" ? opt.LucideKey : PresetCatalog.CategoryIconKey(item.Category);
        IconKey = BrushHelper.IconResourceKey(lucide);
        AccentBrush = BrushHelper.FromHex(hex);
        AccentBgBrush = BrushHelper.TintFromHex(hex, 0x2A);
        IsFavorite = isFavorite;
    }
}

public sealed class DesktopIconTileVm
{
    public Ps5IconOption Option { get; }
    public string Key => Option.Key;
    public string ShortLabel => Option.ShortLabel;
    public string Label => Option.Label;
    public string Uri => Option.Uri;
    public string IconKey => BrushHelper.IconResourceKey(Option.LucideKey);
    public IBrush AccentBrush { get; }
    public IBrush AccentBgBrush { get; }

    public DesktopIconTileVm(Ps5IconOption option)
    {
        Option = option;
        AccentBrush = BrushHelper.FromHex(option.AccentHex);
        AccentBgBrush = BrushHelper.TintFromHex(option.AccentHex, 0x28);
    }
}

public sealed partial class DesktopSequenceStepVm : ObservableObject
{
    public int Index { get; }
    public int DisplayIndex => Index + 1;
    public SequenceStep Step { get; }
    public string Title => Step.Title;
    public string Subtitle => Step.Subtitle;
    public string DelayBadge => Step.DelaySecondsOverride > 0 ? $"{Step.DelaySecondsOverride:0.0}s" : "default";
    [ObservableProperty] public partial bool IsActive { get; set; }

    public DesktopSequenceStepVm(int index, SequenceStep step)
    {
        Index = index;
        Step = step;
    }
}

public sealed class DesktopTransportOption
{
    public string Key { get; }
    public string Title { get; }
    public DesktopTransportOption(string key, string title) { Key = key; Title = title; }
    public override string ToString() => Title;
}

public sealed partial class DesktopMainViewModel : ObservableObject, IDisposable
{
    private readonly List<PresetItem> _customPresets = [];
    private readonly List<string> _logLines = [];
    private CancellationTokenSource? _seqCts;
    private bool _isInitializing = true;

    public AppSettings Settings { get; }

    public ObservableCollection<DesktopCategoryVm> Categories { get; } = [];
    public ObservableCollection<DesktopPresetCardVm> VisiblePresets { get; } = [];
    public ObservableCollection<DesktopIconTileVm> IconTiles { get; } = [];
    public ObservableCollection<SendHistoryEntry> History { get; } = [];
    public ObservableCollection<SequencePreset> SequencePresets { get; } = [];
    public ObservableCollection<DesktopSequenceStepVm> SequenceSteps { get; } = [];
    public ObservableCollection<ServiceProbeResult> HealthServices { get; } = [];
    public ObservableCollection<DiscoveredConsole> DiscoveredConsoles { get; } = [];
    public ObservableCollection<DesktopTransportOption> TransportOptions { get; } =
    [
        new("auto", "Auto (Smart)"),
        new("daemon", "Daemon :6969"),
        new("elfldr", "Direct ELF :9021"),
        new("ps5upload", "PS5Upload Bridge")
    ];

    public string DaemonElfSummary { get; } = PayloadLocator.TryLoadDaemonElf() is { } info
        ? $"ps5_toastd.elf · {info.SizeFormatted} · SHA-256: {info.ShortSha256}..."
        : "ps5_toastd.elf missing (check payloads/ folder)";

    // Navigation & global chrome
    [ObservableProperty] public partial int ActiveTabIndex { get; set; }
    [ObservableProperty] public partial string SelectedHost { get; set; }
    [ObservableProperty] public partial string SelectedConsoleName { get; set; }
    [ObservableProperty] public partial string TransportMode { get; set; }
    [ObservableProperty] public partial int ElfLoaderPort { get; set; }
    [ObservableProperty] public partial int TcpNotifyPort { get; set; }
    [ObservableProperty] public partial string EngineUrl { get; set; }
    [ObservableProperty] public partial bool AllowLanEngine { get; set; }
    [ObservableProperty] public partial bool ClickToSend { get; set; }
    [ObservableProperty] public partial string ConnectionBadge { get; set; } = "Not probed";
    [ObservableProperty] public partial string HealthSummary { get; set; } = "Run Re-Probe to inspect console services.";
    [ObservableProperty] public partial string DaemonBadge { get; set; } = "Unknown";
    [ObservableProperty] public partial string StatusBannerText { get; set; } = "Ready";
    [ObservableProperty] public partial string ScanStatusText { get; set; } = "Ready to scan LAN (UDP :9302 DDP + /24 sweep)";
    [ObservableProperty] public partial bool IsProbing { get; set; }
    [ObservableProperty] public partial bool IsScanning { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool IsLogOpen { get; set; }
    [ObservableProperty] public partial string LogText { get; set; } = string.Empty;

    // Preset Deck
    [ObservableProperty] public partial string ActiveCategory { get; set; } = PresetCatalog.CatAll;
    [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;

    // Toast Studio
    [ObservableProperty] public partial string StudioTitle { get; set; } = "You have earned a trophy!";
    [ObservableProperty] public partial string StudioSubtitle { get; set; } = "Platinum - Touch Grass (Ultra Rare 0.01%)";
    [ObservableProperty] public partial string StudioIconKey { get; set; } = "trophy";
    [ObservableProperty] public partial string StudioCustomUri { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsInteractiveMode { get; set; }
    [ObservableProperty] public partial string ActionName { get; set; } = "Open Debug Settings";
    [ObservableProperty] public partial string ActionUrl { get; set; } = "pssettings:play?function=debug_settings";
    [ObservableProperty] public partial string PreviewFidelityBadge { get; set; } = "Auto · Native cxml:// Icons";

    // Sequence Director
    [ObservableProperty] public partial SequencePreset? SelectedSequence { get; set; }
    [ObservableProperty] public partial string SequenceScript { get; set; } = string.Empty;
    [ObservableProperty] public partial double SequenceDelay { get; set; } = 2.5;
    [ObservableProperty] public partial bool SequenceLoop { get; set; }
    [ObservableProperty] public partial bool IsSequenceRunning { get; set; }
    [ObservableProperty] public partial string SequenceStatusText { get; set; } = "Idle";

    public bool IsPresetsTab => ActiveTabIndex == 0;
    public bool IsStudioTab => ActiveTabIndex == 1;
    public bool IsSequencesTab => ActiveTabIndex == 2;
    public bool IsHubTab => ActiveTabIndex == 3;
    public string PreviewDisplayTitle => string.IsNullOrWhiteSpace(StudioTitle) ? "Notification Title" : StudioTitle;
    public string PreviewDisplaySubtitle => string.IsNullOrWhiteSpace(StudioSubtitle) ? "Subtitle preview appears here" : StudioSubtitle;

    public DesktopMainViewModel(AppSettings settings)
    {
        Settings = settings;
        SelectedHost = settings.SelectedConsoleHost;
        SelectedConsoleName = settings.SelectedConsoleName;
        TransportMode = settings.TransportMode;
        ElfLoaderPort = settings.ElfLoaderPort;
        TcpNotifyPort = settings.TcpNotifyPort;
        EngineUrl = settings.EngineUrl;
        AllowLanEngine = settings.AllowLanEngine;
        ClickToSend = settings.ClickToSend;

        _customPresets.AddRange(SettingsStore.LoadCustomPresets());
        foreach (SendHistoryEntry h in SettingsStore.LoadHistory()) History.Add(h);
        foreach (Ps5IconOption opt in PresetCatalog.IconOptions) IconTiles.Add(new DesktopIconTileVm(opt));
        foreach (string cat in PresetCatalog.Categories) Categories.Add(new DesktopCategoryVm(cat, 0, cat == ActiveCategory));
        foreach (SequencePreset sp in PresetCatalog.SequencePresets.Concat(SettingsStore.LoadCustomSequences())) SequencePresets.Add(sp);

        SelectedSequence = SequencePresets.FirstOrDefault();
        RefreshPresetDeck();
        _isInitializing = false;
        Log($"PS5 Debug Toast Desktop V1.0 ready · {DaemonElfSummary}");
    }

    partial void OnActiveTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsPresetsTab));
        OnPropertyChanged(nameof(IsStudioTab));
        OnPropertyChanged(nameof(IsSequencesTab));
        OnPropertyChanged(nameof(IsHubTab));
    }

    partial void OnSearchTextChanged(string value) => RefreshPresetDeck();
    partial void OnStudioTitleChanged(string value) => OnPropertyChanged(nameof(PreviewDisplayTitle));
    partial void OnStudioSubtitleChanged(string value) => OnPropertyChanged(nameof(PreviewDisplaySubtitle));
    partial void OnSelectedSequenceChanged(SequencePreset? value)
    {
        if (value == null) return;
        SequenceScript = value.Script;
        SequenceDelay = (double)value.DelaySeconds;
        SequenceLoop = value.Loop;
    }
    partial void OnSequenceScriptChanged(string value) => RebuildTimeline(-1);

    partial void OnSelectedHostChanged(string value) { PersistSettings(); }
    partial void OnTransportModeChanged(string value) { PersistSettings(); }
    partial void OnElfLoaderPortChanged(int value) { PersistSettings(); }
    partial void OnTcpNotifyPortChanged(int value) { PersistSettings(); }
    partial void OnEngineUrlChanged(string value) { PersistSettings(); }
    partial void OnAllowLanEngineChanged(bool value) { PersistSettings(); }
    partial void OnClickToSendChanged(bool value) { PersistSettings(); }

    public void PersistSettings()
    {
        if (_isInitializing) return;
        if (SecurityGuard.ValidateConsoleHost(SelectedHost, out string clean, out _)) Settings.SelectedConsoleHost = clean;
        Settings.SelectedConsoleName = SelectedConsoleName;
        Settings.TransportMode = TransportMode;
        Settings.ElfLoaderPort = Math.Clamp(ElfLoaderPort, 1, 65535);
        Settings.TcpNotifyPort = Math.Clamp(TcpNotifyPort, 1, 65535);
        Settings.EngineUrl = EngineUrl;
        Settings.AllowLanEngine = AllowLanEngine;
        Settings.ClickToSend = ClickToSend;
        SettingsStore.SaveSettings(Settings);
    }

    [RelayCommand] public void SelectTab(string indexStr) { if (int.TryParse(indexStr, out int i)) ActiveTabIndex = Math.Clamp(i, 0, 3); }
    [RelayCommand] public void ToggleLog() => IsLogOpen = !IsLogOpen;
    [RelayCommand] public void ClearLog() { _logLines.Clear(); LogText = string.Empty; }

    [RelayCommand]
    public void SelectCategory(DesktopCategoryVm? cat)
    {
        if (cat == null) return;
        ActiveCategory = cat.Name;
        foreach (DesktopCategoryVm c in Categories) c.IsSelected = c.Name == ActiveCategory;
        RefreshPresetDeck();
    }

    [RelayCommand]
    public void ToggleFavorite(DesktopPresetCardVm? card)
    {
        if (card == null) return;
        string key = card.Item.UniqueKey;
        if (Settings.FavoriteKeys.Remove(key))
        {
            card.IsFavorite = false;
        }
        else
        {
            Settings.FavoriteKeys.Add(key);
            card.IsFavorite = true;
        }
        SettingsStore.SaveSettings(Settings);
        RefreshPresetDeck();
    }

    [RelayCommand]
    public async Task ClickPresetAsync(DesktopPresetCardVm? card)
    {
        if (card == null) return;
        LoadIntoStudio(card.Item);
        if (ClickToSend)
        {
            await DispatchAsync(card.Title, card.Subtitle, card.Item.IconKey, card.Item.IconUri).ConfigureAwait(false);
        }
        else
        {
            ActiveTabIndex = 1;
        }
    }

    [RelayCommand]
    public void EditPreset(DesktopPresetCardVm? card)
    {
        if (card == null) return;
        LoadIntoStudio(card.Item);
        ActiveTabIndex = 1;
    }

    [RelayCommand]
    public async Task FireRandomPresetAsync()
    {
        if (VisiblePresets.Count == 0) return;
        DesktopPresetCardVm pick = VisiblePresets[Random.Shared.Next(VisiblePresets.Count)];
        await ClickPresetAsync(pick).ConfigureAwait(false);
    }

    [RelayCommand]
    public void SelectIconTile(DesktopIconTileVm? tile)
    {
        if (tile == null) return;
        StudioIconKey = tile.Key;
        if (!tile.Option.IsCustomUri) StudioCustomUri = tile.Uri;
    }

    [RelayCommand]
    public void InsertToken(string token) => StudioSubtitle = (StudioSubtitle + " " + token).Trim();

    [RelayCommand]
    public void ApplyTrophyTier(string tier)
    {
        StudioTitle = "You have earned a trophy!";
        StudioIconKey = "trophy";
        StudioCustomUri = PresetCatalog.UriTrophy;
        StudioSubtitle = tier switch
        {
            "Platinum" => "Platinum - Legend Status (Ultra Rare 0.1%)",
            "Gold" => "Gold - Clean Execution (4.2%)",
            "Silver" => "Silver - Getting There (18.4%)",
            _ => "Bronze - First Step (84.2%)"
        };
    }

    [RelayCommand]
    public async Task SendStudioAsync()
    {
        Ps5IconOption opt = PresetCatalog.FindIconByKey(StudioIconKey);
        string uri = StudioIconKey == "custom" ? StudioCustomUri : opt.Uri;
        await DispatchAsync(
            StudioTitle, StudioSubtitle, StudioIconKey, uri,
            IsInteractiveMode, opt.PredefinedName, "Predefined", ActionName, ActionUrl).ConfigureAwait(false);
    }

    [RelayCommand]
    public void SaveStudioAsPreset()
    {
        string t = SecurityGuard.SanitizeText(StudioTitle, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(t)) return;
        string s = SecurityGuard.SanitizeText(StudioSubtitle, SecurityGuard.MaxSubtitleLength);
        Ps5IconOption opt = PresetCatalog.FindIconByKey(StudioIconKey);
        string uri = StudioIconKey == "custom" ? StudioCustomUri : opt.Uri;
        _customPresets.Add(new PresetItem(PresetCatalog.CatCustom, t, s, opt.Key, uri, true));
        SettingsStore.SaveCustomPresets(_customPresets);
        RefreshPresetDeck();
        StatusBannerText = $"Saved custom preset: {t}";
    }

    [RelayCommand]
    public async Task RefireHistoryAsync(SendHistoryEntry? entry)
    {
        if (entry == null) return;
        await DispatchAsync(
            entry.Title, entry.Subtitle, entry.IconKey, entry.IconUri,
            entry.IsInteractive, "download", "Predefined", entry.ActionName, entry.ActionUrl).ConfigureAwait(false);
    }

    [RelayCommand]
    public async Task RunSequenceAsync()
    {
        if (IsSequenceRunning) return;
        List<SequenceStep> steps = PresetCatalog.ParseSequence(SequenceScript);
        if (steps.Count == 0)
        {
            SequenceStatusText = "No valid steps found.";
            return;
        }
        IsSequenceRunning = true;
        _seqCts = new CancellationTokenSource();
        CancellationToken ct = _seqCts.Token;
        try
        {
            do
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    int idx = i;
                    Dispatcher.UIThread.Post(() =>
                    {
                        RebuildTimeline(idx);
                        SequenceStatusText = $"Playing {idx + 1}/{steps.Count}: {steps[idx].Title}";
                    });
                    await DispatchAsync(steps[i].Title, steps[i].Subtitle, steps[i].IconKey, steps[i].IconUri, ct: ct).ConfigureAwait(false);
                    if (i < steps.Count - 1 || SequenceLoop)
                    {
                        decimal waitSec = steps[i].DelaySecondsOverride > 0 ? steps[i].DelaySecondsOverride : (decimal)SequenceDelay;
                        int waitMs = Math.Max(ToastRouter.MinimumSequenceIntervalMs, (int)(waitSec * 1000m));
                        await Task.Delay(waitMs, ct).ConfigureAwait(false);
                    }
                }
            } while (SequenceLoop && !ct.IsCancellationRequested);
            Dispatcher.UIThread.Post(() => { SequenceStatusText = "Sequence finished"; RebuildTimeline(-1); });
        }
        catch (OperationCanceledException)
        {
            Dispatcher.UIThread.Post(() => { SequenceStatusText = "Stopped"; RebuildTimeline(-1); });
        }
        finally
        {
            _seqCts?.Dispose();
            _seqCts = null;
            Dispatcher.UIThread.Post(() => IsSequenceRunning = false);
        }
    }

    [RelayCommand] public void StopSequence() => _seqCts?.Cancel();

    public void Dispose()
    {
        _seqCts?.Cancel();
        _seqCts?.Dispose();
        _seqCts = null;
    }

    private static void PostUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }

    [RelayCommand]
    public async Task ProbeAsync()
    {
        if (IsProbing) return;
        string host = SelectedHost;
        int elfPort = ElfLoaderPort;
        int notifyPort = TcpNotifyPort;
        string engineUrl = EngineUrl;
        bool allowLan = AllowLanEngine;
        if (string.IsNullOrWhiteSpace(host))
        {
            PostUi(() =>
            {
                ConnectionBadge = "Enter PS5 IP";
                HealthSummary = "Enter your PS5 IP or run Scan LAN below.";
            });
            return;
        }
        PostUi(() =>
        {
            IsProbing = true;
            ConnectionBadge = "Probing...";
        });
        try
        {
            ConsoleHealthReport report = await Ps5LanDiscovery
                .ProbeConsoleHealthAsync(host, elfPort, notifyPort, engineUrl, allowLan)
                .ConfigureAwait(false);
            PostUi(() =>
            {
                ConnectionBadge = report.RecommendedTransport;
                HealthSummary = report.Summary;
                HealthServices.Clear();
                foreach (ServiceProbeResult s in report.Services) HealthServices.Add(s);
                if (report.DaemonOnline)
                {
                    DaemonBadge = $"Live v{report.DaemonVersion}";
                    PreviewFidelityBadge = report.DaemonInteractive
                        ? $"Daemon :{notifyPort} · Native + Interactive"
                        : $"Daemon :{notifyPort} · Native Icons";
                }
                else if (report.Elf9021Open || report.Elf9020Open)
                {
                    DaemonBadge = "Ready to Deploy";
                    PreviewFidelityBadge = "ELF · Native cxml:// Icons";
                }
                else if (report.Ps5UploadOnline)
                {
                    DaemonBadge = "Offline";
                    PreviewFidelityBadge = "Text-Only (Bridge Fallback)";
                }
                else
                {
                    DaemonBadge = "Offline";
                    PreviewFidelityBadge = "Offline (Unverified)";
                }
                Log($"PROBE {host} -> {report.Summary}");
            });
        }
        catch (Exception ex)
        {
            PostUi(() => { ConnectionBadge = "Probe error"; StatusBannerText = ex.Message; });
        }
        finally
        {
            PostUi(() => IsProbing = false);
        }
    }

    [RelayCommand]
    public async Task DeployDaemonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        DaemonBadge = "Deploying...";
        try
        {
            ToastResult res = await Ps5ToastDaemonClient.DeployDaemonElfAsync(SelectedHost, ElfLoaderPort, TcpNotifyPort).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                StatusBannerText = res.Ok ? (string.IsNullOrEmpty(res.IconWarning) ? res.RawBody : res.IconWarning) : res.Err;
                Log(res.Ok ? $"DEPLOY OK {res.RawBody}" : $"DEPLOY FAIL {res.Err}");
            });
            await ProbeAsync().ConfigureAwait(false);
        }
        finally
        {
            Dispatcher.UIThread.Post(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task PingDaemonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(SelectedHost, TcpNotifyPort).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                DaemonBadge = ping.Online ? $"Live v{ping.Version}" : "Offline";
                StatusBannerText = ping.Online
                    ? $"ps5_toastd v{ping.Version} online ({ping.LatencyMs} ms, interactive={ping.SupportsInteractive})"
                    : $"No ps5_toastd reply on {SelectedHost}:{TcpNotifyPort} ({ping.RawMessage})";
            });
        }
        finally
        {
            Dispatcher.UIThread.Post(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task StopDaemonAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            ToastResult res = await Ps5ToastDaemonClient.StopDaemonAsync(SelectedHost, TcpNotifyPort).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() => StatusBannerText = res.Ok ? "ps5_toastd stopped cleanly." : res.Err);
            await ProbeAsync().ConfigureAwait(false);
        }
        finally
        {
            Dispatcher.UIThread.Post(() => IsBusy = false);
        }
    }

    [RelayCommand]
    public async Task ScanLanAsync()
    {
        if (IsScanning) return;
        IsScanning = true;
        var prog = new Progress<string>(m => Dispatcher.UIThread.Post(() => ScanStatusText = m));
        try
        {
            List<DiscoveredConsole> found = await Ps5LanDiscovery
                .DiscoverAllAsync(EngineUrl, AllowLanEngine, TcpNotifyPort, prog)
                .ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                DiscoveredConsoles.Clear();
                foreach (DiscoveredConsole dc in found) DiscoveredConsoles.Add(dc);
                ScanStatusText = found.Count == 0 ? "No PS5 consoles found on LAN." : $"Found {found.Count} console(s).";
            });
        }
        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() => ScanStatusText = $"Scan error: {ex.Message}");
        }
        finally
        {
            Dispatcher.UIThread.Post(() => IsScanning = false);
        }
    }

    [RelayCommand]
    public void UseDiscoveredConsole(DiscoveredConsole? dc)
    {
        if (dc == null) return;
        SelectedHost = dc.Host;
        SelectedConsoleName = dc.Name;
        StatusBannerText = $"Selected {dc.DisplayText}";
        _ = ProbeAsync();
    }

    [RelayCommand]
    public Task SendTestOrbisAsync() =>
        DispatchAsync("You have earned a trophy!", "PS5 Debug Toast V1.0 · Native cxml:// test", "trophy", PresetCatalog.UriTrophy);

    [RelayCommand]
    public Task SendTestInteractiveAsync() =>
        DispatchAsync("ps5_toastd Interactive Test", "Press button to open PS5 Debug Settings", "system", PresetCatalog.UriSystem,
            true, "system", "Predefined", "Open Debug Settings", "pssettings:play?function=debug_settings");

    private void LoadIntoStudio(PresetItem item)
    {
        StudioTitle = item.Title;
        StudioSubtitle = item.Subtitle;
        StudioIconKey = item.IconKey;
        StudioCustomUri = item.IconUri;
    }

    private void RebuildTimeline(int activeIdx)
    {
        SequenceSteps.Clear();
        List<SequenceStep> steps = PresetCatalog.ParseSequence(SequenceScript);
        for (int i = 0; i < steps.Count; i++)
        {
            var vm = new DesktopSequenceStepVm(i, steps[i]) { IsActive = i == activeIdx };
            SequenceSteps.Add(vm);
        }
    }

    private void RefreshPresetDeck()
    {
        IEnumerable<PresetItem> all = PresetCatalog.BuiltInPresets.Concat(_customPresets);
        foreach (DesktopCategoryVm c in Categories)
        {
            c.Count = c.Name == PresetCatalog.CatAll ? all.Count()
                : c.Name == PresetCatalog.CatFavorites ? all.Count(p => Settings.FavoriteKeys.Contains(p.UniqueKey))
                : all.Count(p => p.Category == c.Name);
        }

        IEnumerable<PresetItem> filtered = ActiveCategory == PresetCatalog.CatAll ? all
            : ActiveCategory == PresetCatalog.CatFavorites ? all.Where(p => Settings.FavoriteKeys.Contains(p.UniqueKey))
            : all.Where(p => p.Category == ActiveCategory);

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            filtered = filtered.Where(p =>
                p.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                p.Subtitle.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }

        VisiblePresets.Clear();
        int idx = 0;
        foreach (PresetItem p in filtered)
        {
            var card = new DesktopPresetCardVm(p, Settings.FavoriteKeys.Contains(p.UniqueKey))
            {
                HotkeyLabel = idx < 8 ? $"F{idx + 1}" : string.Empty
            };
            VisiblePresets.Add(card);
            idx++;
        }
    }

    private async Task DispatchAsync(
        string title, string subtitle, string iconKey, string iconUri,
        bool isInteractive = false, string interactiveIcon = "download", string interactiveIconType = "Predefined",
        string actionName = "", string actionUrl = "", CancellationToken ct = default)
    {
        ToastResult res = await ToastRouter.SendAsync(new ToastRequestOptions
        {
            Host = SelectedHost,
            ConsoleName = SelectedConsoleName,
            Mode = TransportMode,
            ElfLoaderPort = ElfLoaderPort,
            TcpNotifyPort = TcpNotifyPort,
            EngineUrl = EngineUrl,
            AllowLanEngine = AllowLanEngine,
            Title = title,
            Subtitle = subtitle,
            IconUri = iconUri,
            IsInteractive = isInteractive,
            InteractiveIcon = interactiveIcon,
            InteractiveIconType = interactiveIconType,
            ActionName = actionName,
            ActionUrl = actionUrl
        }, ct).ConfigureAwait(false);

        Dispatcher.UIThread.Post(() =>
        {
            StatusBannerText = res.Ok
                ? $"Sent via {res.TransportUsed} ({res.LatencyMs} ms){(string.IsNullOrEmpty(res.IconWarning) ? "" : " · " + res.IconWarning)}"
                : $"Failed ({res.TransportUsed}): {res.Err}";
            Log(res.Ok ? $"SEND OK [{res.TransportUsed}] {res.LatencyMs}ms — {title}" : $"SEND FAIL [{res.TransportUsed}] — {res.Err}");

            History.Insert(0, new SendHistoryEntry
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                ConsoleHost = SelectedHost,
                Transport = res.TransportUsed,
                LatencyMs = res.LatencyMs,
                Ok = res.Ok,
                Title = title,
                Subtitle = subtitle,
                IconKey = iconKey,
                IconUri = iconUri,
                IsInteractive = isInteractive,
                ActionName = actionName,
                ActionUrl = actionUrl,
                Detail = res.Ok ? res.IconWarning : res.Err
            });
            while (History.Count > SecurityGuard.MaxHistoryEntries) History.RemoveAt(History.Count - 1);
            SettingsStore.SaveHistory(History);
        });
    }

    private void Log(string msg)
    {
        _logLines.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
        while (_logLines.Count > 200) _logLines.RemoveAt(0);
        LogText = string.Join(Environment.NewLine, _logLines);
    }
}
