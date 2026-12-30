using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PS5DebugToast.Core;
using PS5DebugToast.Desktop.Controls;
using PS5DebugToast.Desktop.Services;

namespace PS5DebugToast.Desktop.ViewModels;

public sealed partial class DesktopThemeOption : ObservableObject
{
    public string Key { get; }
    [ObservableProperty] public partial string Label { get; set; }
    public DesktopThemeOption(string key, string label) { Key = key; Label = label; }
    public override string ToString() => Label;
}

public sealed record DesktopTextScaleOption(int Percent, string Label)
{
    public override string ToString() => Label;
}

public enum DesktopDaemonState
{
    Unknown,
    Busy,
    Active,
    ReadyToDeploy,
    PushedUnverified,
    GenericListener,
    Failed,
    Offline
}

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
        "trash" => "IconTrash",
        "upload" => "IconUpload",
        "copy" => "IconCopy",
        "shield" => "IconShield",
        "shield-check" => "IconShieldCheck",
        "edit" => "IconEdit",
        "save" => "IconSave",
        "shuffle" => "IconShuffle",
        "plus" => "IconPlus",
        "external-link" => "IconExternalLink",
        "alert-triangle" => "IconAlertTriangle",
        "search" => "IconSearch",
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

    public bool IsCustom => Item.IsCustom;
    public bool HasHotkey => !string.IsNullOrEmpty(HotkeyLabel);
    public IBrush FavoriteBrush => IsFavorite ? AccentBrush : BrushHelper.FromHex("#708096");

    [ObservableProperty] public partial bool IsFavorite { get; set; }
    [ObservableProperty] public partial string HotkeyLabel { get; set; } = string.Empty;

    partial void OnIsFavoriteChanged(bool value) => OnPropertyChanged(nameof(FavoriteBrush));
    partial void OnHotkeyLabelChanged(string value) => OnPropertyChanged(nameof(HasHotkey));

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
    public Geometry? IconGeometry { get; }
    public IBrush AccentBrush { get; }
    public string DelayBadge => Step.DelaySecondsOverride > 0 ? $"{Step.DelaySecondsOverride:0.00}s" : "default";
    [ObservableProperty] public partial bool IsActive { get; set; }

    public IBrush RowBackground => IsActive ? BrushHelper.TintFromHex("#0070D1", 0x29) : BrushHelper.FromHex("#FF101622");
    public IBrush RowBorder => IsActive ? BrushHelper.TintFromHex("#2E8BFF", 0x80) : BrushHelper.TintFromHex("#FFFFFF", 0x1F);

    partial void OnIsActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(RowBackground));
        OnPropertyChanged(nameof(RowBorder));
    }

    public DesktopSequenceStepVm(int index, SequenceStep step)
    {
        Index = index;
        Step = step;
        Ps5IconOption opt = PresetCatalog.FindIconByKey(step.IconKey);
        IconGeometry = BrushHelper.Geo(BrushHelper.IconResourceKey(opt.LucideKey));
        AccentBrush = BrushHelper.FromHex(opt.AccentHex);
    }
}

public sealed class DesktopServiceProbeVm
{
    public string Label { get; }
    public string PortText { get; }
    public bool Online { get; }
    public string StatusText { get; }
    public string Detail { get; }
    public IBrush DotBrush { get; }

    public DesktopServiceProbeVm(ServiceProbeResult r)
    {
        Label = r.Label;
        PortText = r.PortText;
        Online = r.Online;
        StatusText = r.StatusText;
        Detail = r.Detail;
        DotBrush = BrushHelper.FromHex(r.Online ? "#FF22C55E" : "#FF708096");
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
    private readonly List<SequencePreset> _customSequences = [];
    private readonly List<string> _logLines = [];
    private readonly Lock _logLock = new();
    private CancellationTokenSource? _probeCts;
    private long _probeGeneration;
    private ConsoleHealthReport? _lastHealth;
    private string _activeDaemonVersion = string.Empty;
    private PresetItem? _editingPreset;
    private CancellationTokenSource? _seqCts;
    private bool _isInitializing = true;

    public DesktopLocService Loc { get; } = new();
    public AppSettings Settings { get; }
    public ObservableCollection<LanguageOption> Languages { get; } = new(AppLocalization.SupportedLanguages);
    public ObservableCollection<DesktopThemeOption> ThemeOptions { get; } = [];
    public ObservableCollection<DesktopTextScaleOption> TextScaleOptions { get; } =
    [
        new(100, "100%"),
        new(115, "115%"),
        new(130, "130%")
    ];

    public event Action<string>? ThemeChanged;
    public event Action<bool>? HighContrastFocusChanged;

    public ObservableCollection<DesktopCategoryVm> Categories { get; } = [];
    public ObservableCollection<DesktopPresetCardVm> VisiblePresets { get; } = [];
    public ObservableCollection<DesktopIconTileVm> IconTiles { get; } = [];
    public ObservableCollection<SendHistoryEntry> History { get; } = [];
    public ObservableCollection<SequencePreset> SequencePresets { get; } = [];
    public ObservableCollection<DesktopSequenceStepVm> SequenceSteps { get; } = [];
    public ObservableCollection<DesktopServiceProbeVm> HealthServices { get; } = [];
    public ObservableCollection<DiscoveredConsole> DiscoveredConsoles { get; } = [];
    public ObservableCollection<InteractivePreset> InteractiveTemplates { get; } = new(PresetCatalog.InteractivePresets);
    public ObservableCollection<DesktopTransportOption> TransportOptions { get; } =
    [
        new("auto", "Auto (Smart)"),
        new("daemon", "Daemon :6969"),
        new("elfldr", "Direct ELF :9021"),
        new("ps5upload", "PS5Upload Bridge")
    ];
    public ObservableCollection<NativeSystemPreset> NativePresets { get; } = new(PresetCatalog.NativeSystemPresets);
    public string[] NativeTemplateKeys { get; } = SecurityGuard.AllowedNativeTemplates;
    public string[] NativeIconKeys { get; } = PresetCatalog.ConfirmedPredefinedIcons;
    public string[] SoundEffectKeys { get; } = ["default", "none", "trophy", "platinum"];
    public string[] DeviceKeys { get; } = ["game", "psmove"];
    public string[] BatteryKeys { get; } = ["", "low", "empty"];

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
    [ObservableProperty] public partial bool UseNativeTrophyForPresets { get; set; }
    [ObservableProperty] public partial string ConnectionBadge { get; set; } = "Not probed";
    [ObservableProperty] public partial IBrush ConnectionDotBrush { get; set; } = BrushHelper.FromHex("#FF708096");
    [ObservableProperty] public partial string HealthSummary { get; set; } = "Run Re-Probe to inspect console services.";
    [ObservableProperty] public partial string DaemonBadge { get; set; } = "Unknown";
    [ObservableProperty] public partial string StatusBannerText { get; set; } = "Ready";
    [ObservableProperty] public partial string ScanStatusText { get; set; } = "Ready to scan LAN (UDP :9302 DDP + /24 sweep)";
    [ObservableProperty] public partial bool IsProbing { get; set; }
    [ObservableProperty] public partial bool IsScanning { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool IsLogOpen { get; set; }
    [ObservableProperty] public partial string LogText { get; set; } = string.Empty;
    [ObservableProperty] public partial int LogCount { get; set; }
    public string LogButtonLabel => LogCount > 0 ? Loc.Format("LogWithCount", LogCount) : Loc["Log"];

    // Clear Active ELF Banner & Toaster Mascot State
    [ObservableProperty] public partial DesktopDaemonState DaemonState { get; set; } = DesktopDaemonState.Unknown;
    [ObservableProperty] public partial DesktopToasterState ToasterState { get; set; } = DesktopToasterState.Sleeping;
    [ObservableProperty] public partial int ToasterPopNonce { get; set; }
    [ObservableProperty] public partial string ToasterStatusChip { get; set; } = "Sleeping · Idle";
    [ObservableProperty] public partial string ActiveElfHeadline { get; set; } = "Checking PS5 connection...";
    [ObservableProperty] public partial string ActiveElfSubline { get; set; } = "Run Re-Probe or Deploy to PS5 to verify whether ps5_toastd.elf is active.";
    [ObservableProperty] public partial string LastProbedText { get; set; } = "Not checked yet";
    [ObservableProperty] public partial string BusyStatusText { get; set; } = string.Empty;

    [ObservableProperty] public partial IBrush ConnectionPillBgBrush { get; set; } = BrushHelper.FromHex("#FF141C2B");
    [ObservableProperty] public partial IBrush ConnectionPillBorderBrush { get; set; } = BrushHelper.TintFromHex("#FFFFFF", 0x1F);
    [ObservableProperty] public partial IBrush ConnectionTextBrush { get; set; } = BrushHelper.FromHex("#FFF1F5F9");
    [ObservableProperty] public partial IBrush BannerBgBrush { get; set; } = BrushHelper.FromHex("#FF141C2B");
    [ObservableProperty] public partial IBrush BannerBorderBrush { get; set; } = BrushHelper.TintFromHex("#FFFFFF", 0x1F);
    [ObservableProperty] public partial IBrush BannerAccentBrush { get; set; } = BrushHelper.FromHex("#FFA8B6C9");

    // Language & Accessibility Settings
    [ObservableProperty] public partial string SelectedLanguage { get; set; } = "en";
    [ObservableProperty] public partial string SelectedThemeMode { get; set; } = "dark";
    [ObservableProperty] public partial bool ReduceMotion { get; set; }
    [ObservableProperty] public partial int TextScalePercent { get; set; } = 100;
    [ObservableProperty] public partial double ContentFontSize { get; set; } = 14.0;
    [ObservableProperty] public partial bool HighContrastFocus { get; set; }
    [ObservableProperty] public partial bool ShowKeyboardHints { get; set; } = true;
    [ObservableProperty] public partial bool AutoProbeOnStartup { get; set; } = true;

    // Daemon live telemetry
    [ObservableProperty] public partial bool HasDaemonTelemetry { get; set; }
    [ObservableProperty] public partial string DaemonFirmwareText { get; set; } = "—";
    [ObservableProperty] public partial string DaemonPidText { get; set; } = "—";
    [ObservableProperty] public partial string DaemonRestModeText { get; set; } = "—";
    [ObservableProperty] public partial string DaemonResumesText { get; set; } = "0";
    [ObservableProperty] public partial string DaemonKstuffText { get; set; } = "Off";
    [ObservableProperty] public partial IBrush DaemonKstuffBrush { get; set; } = BrushHelper.FromHex("#FF708096");
    [ObservableProperty] public partial string DaemonKstuffGateText { get; set; } = "N/A";
    [ObservableProperty] public partial IBrush DaemonKstuffGateBrush { get; set; } = BrushHelper.FromHex("#FF708096");
    [ObservableProperty] public partial string DaemonShadowMountText { get; set; } = "Off";
    [ObservableProperty] public partial IBrush DaemonShadowMountBrush { get; set; } = BrushHelper.FromHex("#FF708096");
    [ObservableProperty] public partial string DaemonCompanionsText { get; set; } = "None detected";
    [ObservableProperty] public partial bool HasDaemonConflicts { get; set; }
    [ObservableProperty] public partial string DaemonConflictsText { get; set; } = string.Empty;

    // NumericUpDown decimal wrappers
    public decimal ElfLoaderPortDecimal { get => ElfLoaderPort; set => ElfLoaderPort = (int)Math.Clamp(value, 1, 65535); }
    public decimal TcpNotifyPortDecimal { get => TcpNotifyPort; set => TcpNotifyPort = (int)Math.Clamp(value, 1, 65535); }

    // Preset Deck
    [ObservableProperty] public partial string ActiveCategory { get; set; } = PresetCatalog.CatAll;
    [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;
    [ObservableProperty] public partial int VisibleCount { get; set; }
    [ObservableProperty] public partial int TotalPresetCount { get; set; }
    [ObservableProperty] public partial bool IsPresetsEmpty { get; set; }
    [ObservableProperty] public partial string EmptyTitle { get; set; } = "No matching presets";
    [ObservableProperty] public partial string EmptyMessage { get; set; } = "Clear the search box or pick another category.";
    public string PresetCountLabel => VisibleCount == TotalPresetCount ? $"{TotalPresetCount} presets" : $"{VisibleCount} of {TotalPresetCount}";

    // Toast Studio
    [ObservableProperty] public partial string StudioTitle { get; set; } = "You have earned a trophy!";
    [ObservableProperty] public partial string StudioSubtitle { get; set; } = "Platinum - Touch Grass (Ultra Rare 0.01%)";
    [ObservableProperty] public partial string StudioIconKey { get; set; } = "trophy";
    [ObservableProperty] public partial string StudioCustomUri { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsInteractiveMode { get; set; }
    [ObservableProperty] public partial bool IsNativeTrophyMode { get; set; }
    [ObservableProperty] public partial bool IsNativeTemplateMode { get; set; }
    [ObservableProperty] public partial bool IsDebugMode { get; set; } = true;
    [ObservableProperty] public partial bool IsEditingCustom { get; set; }
    [ObservableProperty] public partial string SelectedNativeTemplate { get; set; } = "message";
    [ObservableProperty] public partial string SelectedNativeIcon { get; set; } = "messages";
    [ObservableProperty] public partial string SelectedNativeChannel { get; set; } = "Messages";
    [ObservableProperty] public partial string SelectedSoundEffect { get; set; } = "default";
    [ObservableProperty] public partial decimal IndicatorValue { get; set; } = 75m;
    [ObservableProperty] public partial string SelectedDeviceType { get; set; } = "game";
    [ObservableProperty] public partial string SelectedBatteryState { get; set; } = string.Empty;
    [ObservableProperty] public partial string ExtraMessageText { get; set; } = string.Empty;
    [ObservableProperty] public partial string TrophyGrade { get; set; } = "platinum";
    [ObservableProperty] public partial decimal TrophyProgress { get; set; } = 100m;
    [ObservableProperty] public partial string ActionName { get; set; } = "Open Debug Settings";
    [ObservableProperty] public partial string ActionUrl { get; set; } = "pssettings:play?function=debug_settings";
    [ObservableProperty] public partial string PreviewFidelityBadge { get; set; } = "Auto · Native cxml:// Icons";
    [ObservableProperty] public partial bool IsPreviewFallbackWarning { get; set; }
    [ObservableProperty] public partial bool HasHistory { get; set; }
    [ObservableProperty] public partial Geometry? PreviewIconGeometry { get; set; }
    [ObservableProperty] public partial IBrush PreviewIconBrush { get; set; } = BrushHelper.FromHex("#FFFBBF24");
    [ObservableProperty] public partial IBrush PreviewIconBgBrush { get; set; } = BrushHelper.TintFromHex("#FFFBBF24", 0x2E);
    [ObservableProperty] public partial bool ShowPreviewIcon { get; set; } = true;
    [ObservableProperty] public partial bool HasTrophyTier { get; set; } = true;
    [ObservableProperty] public partial string TrophyTierLabel { get; set; } = "PLATINUM";
    [ObservableProperty] public partial IBrush TrophyTierBrush { get; set; } = BrushHelper.FromHex("#FF7DD3FC");
    [ObservableProperty] public partial IBrush TrophyTierBgBrush { get; set; } = BrushHelper.TintFromHex("#FF7DD3FC", 0x33);

    public string TitleCounter => $"{StudioTitle.Length} / {SecurityGuard.MaxTitleLength}";
    public string SubtitleCounter => $"{StudioSubtitle.Length} / {SecurityGuard.MaxSubtitleLength}";
    public string PreviewMetaChip => IsNativeTrophyMode
        ? "♪ trophy · Trophies"
        : IsNativeTemplateMode
            ? $"♪ {SelectedSoundEffect} · {SelectedNativeTemplate}"
            : IsInteractiveMode
                ? $"♪ {SelectedNativeChannel} · Interactive"
                : $"Orbis · {StudioIconKey}";
    public string PreviewModeBadge => IsNativeTrophyMode
        ? "TROPHY"
        : IsNativeTemplateMode
            ? "NATIVE UI"
            : IsInteractiveMode
                ? "INTERACTIVE"
                : "DEBUG";
    public IBrush PreviewFidelityBrush => BrushHelper.FromHex(IsPreviewFallbackWarning ? "#FFF59E0B" : "#FF22C55E");

    // Sequence Director
    [ObservableProperty] public partial SequencePreset? SelectedSequence { get; set; }
    [ObservableProperty] public partial string SequenceScript { get; set; } = string.Empty;
    [ObservableProperty] public partial decimal SequenceDelay { get; set; } = 2.5m;
    [ObservableProperty] public partial bool SequenceLoop { get; set; }
    [ObservableProperty] public partial bool IsSequenceRunning { get; set; }
    [ObservableProperty] public partial string SequenceStatusText { get; set; } = "Idle";
    [ObservableProperty] public partial double ProgressPercent { get; set; }
    [ObservableProperty] public partial bool CanDeleteSelected { get; set; }
    [ObservableProperty] public partial string NewSequenceName { get; set; } = string.Empty;

    public bool IsPresetsTab => ActiveTabIndex == 0;
    public bool IsStudioTab => ActiveTabIndex == 1;
    public bool IsSequencesTab => ActiveTabIndex == 2;
    public bool IsHubTab => ActiveTabIndex == 3;
    public bool IsSettingsTab => ActiveTabIndex == 4;
    public string PreviewDisplayTitle => string.IsNullOrWhiteSpace(StudioTitle) ? "Notification Title" : StudioTitle;
    public string PreviewDisplaySubtitle => string.IsNullOrWhiteSpace(StudioSubtitle) ? "Subtitle preview appears here" : StudioSubtitle;

    public DesktopMainViewModel(AppSettings settings)
    {
        Settings = settings;
        SelectedLanguage = AppLocalization.NormalizeLanguage(settings.Language);
        Loc.SetLanguage(SelectedLanguage, notifyEvenIfSame: true);

        SelectedThemeMode = settings.ThemeMode is "dark" or "light" or "system" ? settings.ThemeMode : "dark";
        ReduceMotion = settings.ReduceMotion;
        TextScalePercent = settings.TextScalePercent is 100 or 115 or 130 ? settings.TextScalePercent : 100;
        ContentFontSize = 14.0 * TextScalePercent / 100.0;
        HighContrastFocus = settings.HighContrastFocus;
        ShowKeyboardHints = settings.ShowKeyboardHints;
        AutoProbeOnStartup = settings.AutoProbeOnStartup;

        RebuildThemeLabels();
        Loc.LanguageChanged += _ =>
        {
            RebuildThemeLabels();
            RefreshLocalizedLabels();
        };

        SelectedHost = settings.SelectedConsoleHost;
        SelectedConsoleName = settings.SelectedConsoleName;
        TransportMode = settings.TransportMode;
        ElfLoaderPort = settings.ElfLoaderPort;
        TcpNotifyPort = settings.TcpNotifyPort;
        EngineUrl = settings.EngineUrl;
        AllowLanEngine = settings.AllowLanEngine;
        ClickToSend = settings.ClickToSend;
        UseNativeTrophyForPresets = settings.UseNativeTrophyForPresets;

        _customPresets.AddRange(SettingsStore.LoadCustomPresets());
        _customSequences.AddRange(SettingsStore.LoadCustomSequences());
        foreach (SendHistoryEntry h in SettingsStore.LoadHistory()) History.Add(h);
        HasHistory = History.Count > 0;
        foreach (Ps5IconOption opt in PresetCatalog.IconOptions) IconTiles.Add(new DesktopIconTileVm(opt));
        foreach (string cat in PresetCatalog.Categories) Categories.Add(new DesktopCategoryVm(cat, 0, cat == ActiveCategory));
        ReloadSequences(0);

        StatusBannerText = Loc["Ready"];
        ConnectionBadge = string.IsNullOrWhiteSpace(SelectedHost) ? Loc["StatusEnterIp"] : Loc["StatusOffline"];
        DaemonBadge = Loc["BadgeOffline"];
        ToasterStatusChip = Loc["ToasterSleeping"];

        RefreshPreviewIcon();
        UpdateTrophyTierFromText();
        RefreshPresetDeck();
        _isInitializing = false;
        Log($"PS5 Debug Toast Desktop V1.0.1 ready · {DaemonElfSummary}");
    }

    private void RebuildThemeLabels()
    {
        if (ThemeOptions.Count == 0)
        {
            ThemeOptions.Add(new DesktopThemeOption("dark", Loc["ThemeDark"]));
            ThemeOptions.Add(new DesktopThemeOption("light", Loc["ThemeLight"]));
            ThemeOptions.Add(new DesktopThemeOption("system", Loc["ThemeSystem"]));
            return;
        }
        ThemeOptions[0].Label = Loc["ThemeDark"];
        ThemeOptions[1].Label = Loc["ThemeLight"];
        ThemeOptions[2].Label = Loc["ThemeSystem"];
    }

    private void RefreshLocalizedLabels()
    {
        OnPropertyChanged(nameof(LogButtonLabel));
        ConnectionBadge = DaemonState switch
        {
            DesktopDaemonState.Active => Loc.Format("StatusConnectedElf", !string.IsNullOrEmpty(_activeDaemonVersion) ? _activeDaemonVersion : "?"),
            DesktopDaemonState.GenericListener => Loc.Format("StatusConnectedNotify", TcpNotifyPort),
            DesktopDaemonState.ReadyToDeploy => Loc["StatusPs5OnlineNoElf"],
            DesktopDaemonState.Busy => Loc["BadgeDeploying"],
            DesktopDaemonState.Failed => string.IsNullOrWhiteSpace(SelectedHost) ? Loc["StatusEnterIp"] : Loc["StatusInvalidIp"],
            _ => string.IsNullOrWhiteSpace(SelectedHost) ? Loc["StatusEnterIp"] : Loc["StatusOffline"]
        };
        DaemonBadge = DaemonState switch
        {
            DesktopDaemonState.Active => Loc.Format("BadgeElfActive", !string.IsNullOrEmpty(_activeDaemonVersion) ? _activeDaemonVersion : "?"),
            DesktopDaemonState.ReadyToDeploy => Loc["BadgeElfNotActive"],
            DesktopDaemonState.Busy => Loc["BadgeDeploying"],
            DesktopDaemonState.Failed => Loc["BadgeDeployFailed"],
            _ => Loc["BadgeOffline"]
        };
        ToasterStatusChip = ToasterState switch
        {
            DesktopToasterState.Cooking => Loc["ToasterCooking"],
            DesktopToasterState.Popped => Loc["ToasterPopped"],
            DesktopToasterState.Burnt => Loc["ToasterBurnt"],
            _ => Loc["ToasterSleeping"]
        };
    }

    partial void OnLogCountChanged(int value) => OnPropertyChanged(nameof(LogButtonLabel));

    partial void OnSelectedLanguageChanged(string value)
    {
        string norm = AppLocalization.NormalizeLanguage(value);
        if (norm != value) { SelectedLanguage = norm; return; }
        bool actuallyChanged = !string.Equals(Loc.CurrentLanguage, norm, StringComparison.Ordinal);
        Settings.Language = norm;
        Loc.SetLanguage(norm, notifyEvenIfSame: true);
        if (!_isInitializing && actuallyChanged)
        {
            PersistSettings();
            LanguageOption opt = AppLocalization.GetLanguageOption(norm);
            StatusBannerText = Loc.Format("LanguageChangedBannerMsg", opt.NativeName);
            Log($"Language switched to {opt.EnglishName} ({opt.Code})");
        }
    }

    partial void OnSelectedThemeModeChanged(string value)
    {
        string norm = value is "dark" or "light" or "system" ? value : "dark";
        if (norm != value) { SelectedThemeMode = norm; return; }
        Settings.ThemeMode = norm;
        ThemeChanged?.Invoke(norm);
        ApplyStateBrushes(DaemonState);
        if (!_isInitializing) PersistSettings();
    }

    partial void OnReduceMotionChanged(bool value)
    {
        Settings.ReduceMotion = value;
        if (!_isInitializing) PersistSettings();
    }

    partial void OnTextScalePercentChanged(int value)
    {
        int snapped = value >= 123 ? 130 : (value >= 108 ? 115 : 100);
        if (snapped != value) { TextScalePercent = snapped; return; }
        Settings.TextScalePercent = snapped;
        ContentFontSize = 14.0 * snapped / 100.0;
        if (!_isInitializing) PersistSettings();
    }

    partial void OnHighContrastFocusChanged(bool value)
    {
        Settings.HighContrastFocus = value;
        HighContrastFocusChanged?.Invoke(value);
        if (!_isInitializing) PersistSettings();
    }

    partial void OnShowKeyboardHintsChanged(bool value)
    {
        Settings.ShowKeyboardHints = value;
        if (!_isInitializing)
        {
            RefreshPresetDeck();
            PersistSettings();
        }
    }

    partial void OnAutoProbeOnStartupChanged(bool value)
    {
        Settings.AutoProbeOnStartup = value;
        if (!_isInitializing) PersistSettings();
    }

    [RelayCommand]
    public void ResetSettingsDefaults()
    {
        bool prevSuppress = SuppressPersistence;
        SuppressPersistence = true;
        try
        {
            SelectedLanguage = "en";
            SelectedThemeMode = "dark";
            ReduceMotion = false;
            TextScalePercent = 100;
            HighContrastFocus = false;
            ShowKeyboardHints = true;
            AutoProbeOnStartup = true;
        }
        finally
        {
            SuppressPersistence = prevSuppress;
        }
        RefreshPresetDeck();
        PersistSettings();
        StatusBannerText = Loc["SettingsResetBannerMsg"];
        Log("Settings & Accessibility restored to defaults.");
    }

    private void ApplyStateBrushes(DesktopDaemonState state)
    {
        bool isLight = SelectedThemeMode == "light";
        switch (state)
        {
            case DesktopDaemonState.Active:
                BannerAccentBrush = BrushHelper.FromHex(isLight ? "#FF15803D" : "#FF22C55E");
                BannerBgBrush = BrushHelper.FromHex(isLight ? "#1A15803D" : "#2622C55E");
                BannerBorderBrush = BrushHelper.FromHex(isLight ? "#6615803D" : "#8022C55E");
                ConnectionDotBrush = BannerAccentBrush;
                ConnectionTextBrush = BannerAccentBrush;
                ConnectionPillBgBrush = BannerBgBrush;
                ConnectionPillBorderBrush = BannerBorderBrush;
                break;
            case DesktopDaemonState.ReadyToDeploy:
            case DesktopDaemonState.Busy:
                BannerAccentBrush = BrushHelper.FromHex(isLight ? "#FF005EB0" : "#FF60AEFF");
                BannerBgBrush = BrushHelper.FromHex(isLight ? "#180070D1" : "#290070D1");
                BannerBorderBrush = BrushHelper.FromHex(isLight ? "#660070D1" : "#802E8BFF");
                ConnectionDotBrush = BrushHelper.FromHex(isLight ? "#FF0070D1" : "#FF2E8BFF");
                ConnectionTextBrush = BannerAccentBrush;
                ConnectionPillBgBrush = BannerBgBrush;
                ConnectionPillBorderBrush = BannerBorderBrush;
                break;
            case DesktopDaemonState.GenericListener:
            case DesktopDaemonState.PushedUnverified:
                BannerAccentBrush = BrushHelper.FromHex(isLight ? "#FFB45309" : "#FFF59E0B");
                BannerBgBrush = BrushHelper.FromHex(isLight ? "#1AB45309" : "#26F59E0B");
                BannerBorderBrush = BrushHelper.FromHex(isLight ? "#66B45309" : "#80F59E0B");
                ConnectionDotBrush = BannerAccentBrush;
                ConnectionTextBrush = BannerAccentBrush;
                ConnectionPillBgBrush = BannerBgBrush;
                ConnectionPillBorderBrush = BannerBorderBrush;
                break;
            case DesktopDaemonState.Failed:
                BannerAccentBrush = BrushHelper.FromHex(isLight ? "#FFB91C1C" : "#FFEF4444");
                BannerBgBrush = BrushHelper.FromHex(isLight ? "#1AB91C1C" : "#29EF4444");
                BannerBorderBrush = BrushHelper.FromHex(isLight ? "#66B91C1C" : "#80EF4444");
                ConnectionDotBrush = BannerAccentBrush;
                ConnectionTextBrush = BannerAccentBrush;
                ConnectionPillBgBrush = BannerBgBrush;
                ConnectionPillBorderBrush = BannerBorderBrush;
                break;
            default:
                BannerAccentBrush = BrushHelper.FromHex(isLight ? "#FF475569" : "#FFA8B6C9");
                BannerBgBrush = BrushHelper.FromHex(isLight ? "#FFFFFFFF" : "#FF141C2B");
                BannerBorderBrush = BrushHelper.FromHex(isLight ? "#1F0F172A" : "#1FFFFFFF");
                ConnectionDotBrush = BrushHelper.FromHex(isLight ? "#FF64748B" : "#FF708096");
                ConnectionTextBrush = BrushHelper.FromHex(isLight ? "#FF0F172A" : "#FFF1F5F9");
                ConnectionPillBgBrush = BannerBgBrush;
                ConnectionPillBorderBrush = BannerBorderBrush;
                break;
        }
    }

    public void ApplyIdleNoProbeState()
    {
        DaemonState = DesktopDaemonState.Unknown;
        ApplyStateBrushes(DaemonState);
        ConnectionBadge = string.IsNullOrWhiteSpace(SelectedHost) ? Loc["StatusEnterIp"] : Loc["StatusOffline"];
        DaemonBadge = Loc["BadgeOffline"];
        ActiveElfHeadline = "Auto-probe paused on startup";
        ActiveElfSubline = "Click Re-Probe or Deploy to PS5 to check connection status.";
        ToasterState = DesktopToasterState.Sleeping;
        ToasterStatusChip = Loc["ToasterSleeping"];
        StatusBannerText = Loc["Ready"];
    }

    public void CommitHostAndProbe(string? rawHost, bool forceProbe = false)
    {
        string trimmed = (rawHost ?? string.Empty).Trim();
        string previous = (SelectedHost ?? string.Empty).Trim();
        bool changed = !string.Equals(trimmed, previous, StringComparison.OrdinalIgnoreCase);
        if (changed) SelectedHost = trimmed;
        if (changed || forceProbe || DaemonState is DesktopDaemonState.Unknown or DesktopDaemonState.Offline or DesktopDaemonState.Failed)
        {
            _ = ProbeAsync();
        }
    }

    public string BuildDiagnosticReport()
    {
        PayloadFileInfo? elf = PayloadLocator.TryLoadDaemonElf();
        CultureInfo inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("=== PS5 Debug Toast Diagnostics (Linux/Desktop) ===");
        sb.AppendLine(inv, $"Captured: {DateTimeOffset.Now:O}");
        sb.AppendLine("App Version: V1.0.1 (Avalonia Desktop)");
        sb.AppendLine(inv, $"Language: {SelectedLanguage} | Theme: {SelectedThemeMode} | TextScale: {TextScalePercent}% | ReduceMotion: {ReduceMotion}");
        sb.AppendLine(inv, $"Target Host: {(string.IsNullOrWhiteSpace(SelectedHost) ? "(empty)" : SelectedHost)}");
        sb.AppendLine(inv, $"Console Name: {(string.IsNullOrWhiteSpace(SelectedConsoleName) ? "(unknown)" : SelectedConsoleName)}");
        sb.AppendLine(inv, $"Transport Mode: {TransportMode} | ELF Port: {ElfLoaderPort} | Notify/Daemon Port: {TcpNotifyPort}");
        sb.AppendLine(inv, $"Engine URL: {EngineUrl} | Allow LAN Engine: {AllowLanEngine}");
        sb.AppendLine(inv, $"Sidecar ELF: {(elf != null ? $"{elf.FileName} ({elf.SizeFormatted}, SHA-256={elf.ShortSha256}..., Path={elf.FullPath})" : "MISSING")}");
        sb.AppendLine(inv, $"UI State: {DaemonState} | Pill='{ConnectionBadge}' | IsProbing={IsProbing} | Busy={IsBusy} | DaemonBadge='{DaemonBadge}'");
        sb.AppendLine(inv, $"Active ELF: {ActiveElfHeadline} — {ActiveElfSubline}");
        sb.AppendLine(inv, $"Last Probed: {LastProbedText}");
        sb.AppendLine(inv, $"Daemon Telemetry: FW={DaemonFirmwareText} | PID={DaemonPidText} | RestMode={DaemonRestModeText} | Resumes={DaemonResumesText} | kstuff={DaemonKstuffText} | Gate={DaemonKstuffGateText} | ShadowMount={DaemonShadowMountText}");
        sb.AppendLine();
        sb.AppendLine("--- Service Health Matrix ---");
        if (_lastHealth != null)
        {
            foreach (ServiceProbeResult s in _lastHealth.Services)
            {
                sb.AppendLine(inv, $"  [{(s.Online ? "OPEN" : "DOWN")}] {s.Label} ({s.PortText}): {s.StatusText} — {s.Detail}");
            }
            if (_lastHealth.Diagnostics.Count > 0)
            {
                sb.AppendLine("Probe Diagnostics:");
                foreach (string d in _lastHealth.Diagnostics)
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

    private void ReloadSequences(int selectIndex)
    {
        SequencePresets.Clear();
        foreach (SequencePreset sp in PresetCatalog.SequencePresets.Concat(_customSequences))
        {
            SequencePresets.Add(sp);
        }
        if (SequencePresets.Count > 0)
        {
            SelectedSequence = SequencePresets[Math.Clamp(selectIndex, 0, SequencePresets.Count - 1)];
        }
    }

    partial void OnActiveTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsPresetsTab));
        OnPropertyChanged(nameof(IsStudioTab));
        OnPropertyChanged(nameof(IsSequencesTab));
        OnPropertyChanged(nameof(IsHubTab));
        OnPropertyChanged(nameof(IsSettingsTab));
    }

    partial void OnSearchTextChanged(string value) => RefreshPresetDeck();
    partial void OnStudioTitleChanged(string value)
    {
        OnPropertyChanged(nameof(TitleCounter));
        OnPropertyChanged(nameof(PreviewDisplayTitle));
        UpdateTrophyTierFromText();
    }
    partial void OnStudioSubtitleChanged(string value)
    {
        OnPropertyChanged(nameof(SubtitleCounter));
        OnPropertyChanged(nameof(PreviewDisplaySubtitle));
        UpdateTrophyTierFromText();
    }
    partial void OnStudioIconKeyChanged(string value)
    {
        RefreshPreviewIcon();
        OnPropertyChanged(nameof(PreviewMetaChip));
    }
    partial void OnSelectedNativeTemplateChanged(string value) => OnPropertyChanged(nameof(PreviewMetaChip));
    partial void OnSelectedSoundEffectChanged(string value) => OnPropertyChanged(nameof(PreviewMetaChip));
    partial void OnSelectedNativeChannelChanged(string value) => OnPropertyChanged(nameof(PreviewMetaChip));
    partial void OnTrophyGradeChanged(string value)
    {
        if (IsNativeTrophyMode) UpdateTrophyTierFromGrade();
    }
    partial void OnIsPreviewFallbackWarningChanged(bool value) => OnPropertyChanged(nameof(PreviewFidelityBrush));
    partial void OnSelectedSequenceChanged(SequencePreset? value)
    {
        if (value == null)
        {
            CanDeleteSelected = false;
            return;
        }
        CanDeleteSelected = value.IsCustom;
        SequenceScript = value.Script;
        SequenceDelay = Math.Clamp(value.DelaySeconds, PresetCatalog.MinSequenceDelaySeconds, 60m);
        SequenceLoop = value.Loop;
    }
    partial void OnSequenceScriptChanged(string value) => RebuildTimeline(-1);

    partial void OnSelectedHostChanged(string value) { PersistSettings(); }
    partial void OnTransportModeChanged(string value) { PersistSettings(); }
    partial void OnElfLoaderPortChanged(int value) { OnPropertyChanged(nameof(ElfLoaderPortDecimal)); PersistSettings(); }
    partial void OnTcpNotifyPortChanged(int value) { OnPropertyChanged(nameof(TcpNotifyPortDecimal)); PersistSettings(); }
    partial void OnEngineUrlChanged(string value) { PersistSettings(); }
    partial void OnAllowLanEngineChanged(bool value) { PersistSettings(); }
    partial void OnClickToSendChanged(bool value) { PersistSettings(); }
    partial void OnUseNativeTrophyForPresetsChanged(bool value) { PersistSettings(); }
    partial void OnIsDebugModeChanged(bool value)
    {
        if (value) { IsNativeTrophyMode = false; IsNativeTemplateMode = false; IsInteractiveMode = false; }
        OnPropertyChanged(nameof(PreviewMetaChip));
        OnPropertyChanged(nameof(PreviewModeBadge));
    }
    partial void OnIsNativeTrophyModeChanged(bool value)
    {
        if (value) { IsDebugMode = false; IsNativeTemplateMode = false; IsInteractiveMode = false; StudioIconKey = "trophy"; HasTrophyTier = true; UpdateTrophyTierFromGrade(); }
        else if (!IsInteractiveMode && !IsNativeTemplateMode) { IsDebugMode = true; }
        OnPropertyChanged(nameof(PreviewMetaChip));
        OnPropertyChanged(nameof(PreviewModeBadge));
    }
    partial void OnIsNativeTemplateModeChanged(bool value)
    {
        if (value) { IsDebugMode = false; IsNativeTrophyMode = false; IsInteractiveMode = false; HasTrophyTier = false; }
        else if (!IsInteractiveMode && !IsNativeTrophyMode) { IsDebugMode = true; }
        OnPropertyChanged(nameof(PreviewMetaChip));
        OnPropertyChanged(nameof(PreviewModeBadge));
    }
    partial void OnIsInteractiveModeChanged(bool value)
    {
        if (value) { IsDebugMode = false; IsNativeTrophyMode = false; IsNativeTemplateMode = false; }
        else if (!IsNativeTrophyMode && !IsNativeTemplateMode) { IsDebugMode = true; }
        OnPropertyChanged(nameof(PreviewMetaChip));
        OnPropertyChanged(nameof(PreviewModeBadge));
    }

    private void RefreshPreviewIcon()
    {
        Ps5IconOption opt = PresetCatalog.FindIconByKey(StudioIconKey);
        PreviewIconGeometry = BrushHelper.Geo(BrushHelper.IconResourceKey(opt.LucideKey));
        PreviewIconBrush = BrushHelper.FromHex(opt.AccentHex);
        PreviewIconBgBrush = BrushHelper.TintFromHex(opt.AccentHex, 0x2E);
    }

    private void UpdateTrophyTierFromGrade()
    {
        string g = SecurityGuard.NormalizeTrophyGrade(TrophyGrade);
        HasTrophyTier = true;
        TrophyTierLabel = g.ToUpperInvariant();
        string hex = g switch
        {
            "platinum" => "#FF7DD3FC",
            "gold" => "#FFFBBF24",
            "silver" => "#FFD4DEE8",
            _ => "#FFDE8242"
        };
        TrophyTierBrush = BrushHelper.FromHex(hex);
        TrophyTierBgBrush = BrushHelper.TintFromHex(hex, 0x33);
    }

    private void UpdateTrophyTierFromText()
    {
        if (StudioIconKey != "trophy" && !IsNativeTrophyMode)
        {
            HasTrophyTier = false;
            return;
        }
        if (IsNativeTrophyMode)
        {
            UpdateTrophyTierFromGrade();
            return;
        }
        string combined = $"{StudioTitle} {StudioSubtitle}";
        if (combined.Contains("Platinum", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "PLATINUM";
            TrophyTierBrush = BrushHelper.FromHex("#FF7DD3FC");
            TrophyTierBgBrush = BrushHelper.TintFromHex("#FF7DD3FC", 0x33);
        }
        else if (combined.Contains("Gold", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "GOLD";
            TrophyTierBrush = BrushHelper.FromHex("#FFFBBF24");
            TrophyTierBgBrush = BrushHelper.TintFromHex("#FFFBBF24", 0x33);
        }
        else if (combined.Contains("Silver", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "SILVER";
            TrophyTierBrush = BrushHelper.FromHex("#FFD4DEE8");
            TrophyTierBgBrush = BrushHelper.TintFromHex("#FFD4DEE8", 0x33);
        }
        else if (combined.Contains("Bronze", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "BRONZE";
            TrophyTierBrush = BrushHelper.FromHex("#FFDE8242");
            TrophyTierBgBrush = BrushHelper.TintFromHex("#FFDE8242", 0x33);
        }
        else
        {
            HasTrophyTier = false;
        }
    }

    public bool SuppressPersistence { get; set; }

    public void PersistSettings()
    {
        if (_isInitializing || SuppressPersistence) return;
        if (SecurityGuard.ValidateConsoleHost(SelectedHost, out string clean, out _)) Settings.SelectedConsoleHost = clean;
        Settings.SelectedConsoleName = SelectedConsoleName;
        Settings.TransportMode = TransportMode;
        Settings.ElfLoaderPort = Math.Clamp(ElfLoaderPort, 1, 65535);
        Settings.TcpNotifyPort = Math.Clamp(TcpNotifyPort, 1, 65535);
        Settings.EngineUrl = EngineUrl;
        Settings.AllowLanEngine = AllowLanEngine;
        Settings.ClickToSend = ClickToSend;
        Settings.UseNativeTrophyForPresets = UseNativeTrophyForPresets;
        SettingsStore.SaveSettings(Settings);
    }

    [RelayCommand] public void SelectTab(string indexStr) { if (int.TryParse(indexStr, out int i)) ActiveTabIndex = Math.Clamp(i, 0, 4); }
    [RelayCommand] public void ToggleLog() => IsLogOpen = !IsLogOpen;
    [RelayCommand] public void ClearLog() { lock (_logLock) { _logLines.Clear(); LogCount = 0; LogText = string.Empty; } }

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
            bool asNativeTrophy = UseNativeTrophyForPresets &&
                (string.Equals(card.Item.Category, PresetCatalog.CatFakeTrophies, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(card.Item.IconKey, "trophy", StringComparison.OrdinalIgnoreCase));
            NativePresetMapping? nativeMap = UseNativeTrophyForPresets && !asNativeTrophy
                ? PresetCatalog.TryMapPresetToNative(card.Item)
                : null;
            if (asNativeTrophy)
            {
                await DispatchAsync(card.Title, card.Subtitle, card.Item.IconKey, card.Item.IconUri,
                    isNativeTrophy: true,
                    trophyGrade: SecurityGuard.InferTrophyGradeFromText(card.Title, card.Subtitle),
                    trophyProgress: 100).ConfigureAwait(false);
            }
            else if (nativeMap != null)
            {
                await DispatchAsync(card.Title, card.Subtitle, card.Item.IconKey, card.Item.IconUri,
                    isNativeTemplate: true,
                    nativeTemplate: nativeMap.Template,
                    nativeIcon: nativeMap.Icon,
                    channelType: nativeMap.Channel,
                    indicatorValue: nativeMap.Value,
                    deviceType: nativeMap.Device,
                    batteryState: nativeMap.Battery).ConfigureAwait(false);
            }
            else
            {
                await DispatchAsync(card.Title, card.Subtitle, card.Item.IconKey, card.Item.IconUri).ConfigureAwait(false);
            }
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
    public void DeletePreset(DesktopPresetCardVm? card)
    {
        if (card == null || !card.IsCustom) return;
        if (_customPresets.Remove(card.Item))
        {
            SettingsStore.SaveCustomPresets(_customPresets);
            if (_editingPreset == card.Item)
            {
                _editingPreset = null;
                IsEditingCustom = false;
            }
            RefreshPresetDeck();
            StatusBannerText = $"Deleted custom preset: {card.Title}";
        }
    }

    [RelayCommand]
    public void ClearFilters()
    {
        SearchText = string.Empty;
        ActiveCategory = PresetCatalog.CatAll;
        foreach (DesktopCategoryVm c in Categories) c.IsSelected = c.Name == ActiveCategory;
        RefreshPresetDeck();
    }

    public void ExportPresetsToFile(string path)
    {
        try
        {
            SettingsStore.SaveCustomPresets(_customPresets, path);
            StatusBannerText = $"Exported {_customPresets.Count} custom preset(s) to {Path.GetFileName(path)}.";
        }
        catch (Exception ex)
        {
            StatusBannerText = $"Export failed: {ex.Message}";
        }
    }

    public void ImportPresetsFromFile(string path)
    {
        try
        {
            List<PresetItem> imported = SettingsStore.LoadCustomPresets(path);
            int added = 0;
            foreach (PresetItem p in imported)
            {
                if (!_customPresets.Any(x => x.UniqueKey == p.UniqueKey))
                {
                    _customPresets.Add(p);
                    added++;
                }
            }
            SettingsStore.SaveCustomPresets(_customPresets);
            RefreshPresetDeck();
            StatusBannerText = $"Imported {added} new custom preset(s).";
        }
        catch (Exception ex)
        {
            StatusBannerText = $"Import failed: {ex.Message}";
        }
    }

    public async Task FireHotkeyIndexAsync(int index)
    {
        if (index >= 0 && index < VisiblePresets.Count)
        {
            await ClickPresetAsync(VisiblePresets[index]).ConfigureAwait(false);
        }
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
    public void SelectToastMode(string mode)
    {
        switch (mode)
        {
            case "trophy": IsInteractiveMode = false; IsNativeTemplateMode = false; IsNativeTrophyMode = true; IsDebugMode = false; break;
            case "native": IsInteractiveMode = false; IsNativeTrophyMode = false; IsNativeTemplateMode = true; IsDebugMode = false; break;
            case "interactive": IsNativeTrophyMode = false; IsNativeTemplateMode = false; IsInteractiveMode = true; IsDebugMode = false; break;
            default: IsNativeTrophyMode = false; IsNativeTemplateMode = false; IsInteractiveMode = false; IsDebugMode = true; break;
        }
    }

    [RelayCommand]
    public void ApplyNativePreset(NativeSystemPreset? preset)
    {
        if (preset == null) return;
        SelectToastMode("native");
        SelectedNativeTemplate = preset.Template;
        SelectedNativeIcon = preset.Icon;
        SelectedNativeChannel = preset.Channel;
        StudioTitle = preset.Title;
        StudioSubtitle = preset.Subtitle;
        IndicatorValue = preset.Value;
        SelectedDeviceType = preset.Device;
        SelectedBatteryState = preset.Battery;
    }

    [RelayCommand]
    public void SelectTrophyGrade(string grade) => TrophyGrade = SecurityGuard.NormalizeTrophyGrade(grade);

    [RelayCommand]
    public void ApplyTrophyTier(string tier)
    {
        StudioIconKey = "trophy";
        StudioCustomUri = PresetCatalog.UriTrophy;
        TrophyGrade = SecurityGuard.NormalizeTrophyGrade(tier);
        if (IsNativeTrophyMode)
        {
            StudioTitle = tier switch
            {
                "Platinum" => "Legend Status",
                "Gold" => "Clean Execution",
                "Silver" => "Getting There",
                _ => "First Step"
            };
            StudioSubtitle = "PS5 Debug Toast";
            TrophyProgress = tier switch
            {
                "Platinum" => 100,
                "Gold" => 85,
                "Silver" => 50,
                _ => 25
            };
        }
        else
        {
            StudioTitle = "You have earned a trophy!";
            StudioSubtitle = tier switch
            {
                "Platinum" => "Platinum - Legend Status (Ultra Rare 0.1%)",
                "Gold" => "Gold - Clean Execution (4.2%)",
                "Silver" => "Silver - Getting There (18.4%)",
                _ => "Bronze - First Step (84.2%)"
            };
        }
    }

    [RelayCommand]
    public void ApplyInteractiveTemplate(InteractivePreset? preset)
    {
        if (preset == null) return;
        SelectToastMode("interactive");
        ActionName = preset.ActionName;
        ActionUrl = preset.ActionUrl;
        StudioTitle = preset.Label;
        StudioSubtitle = "Tap button on PS5 notification to jump directly";
    }

    [RelayCommand]
    public async Task SendStudioAsync()
    {
        string cleanTitle = SecurityGuard.SanitizeText(StudioTitle, SecurityGuard.MaxTitleLength);
        bool titleOptional = IsNativeTemplateMode &&
            SelectedNativeTemplate is "volume" or "mix" or "device" or "icon_only";
        if (string.IsNullOrEmpty(cleanTitle) && !titleOptional)
        {
            StatusBannerText = "Title required: enter a notification title before sending.";
            return;
        }
        Ps5IconOption opt = PresetCatalog.FindIconByKey(StudioIconKey);
        string uri = opt.IsCustomUri ? StudioCustomUri.Trim() : opt.Uri;
        bool isFileUrl = opt.IsCustomUri && uri.StartsWith("file://", StringComparison.OrdinalIgnoreCase);
        string interactiveIcon = isFileUrl ? uri : opt.PredefinedName;
        string interactiveIconType = isFileUrl ? "Url" : "Predefined";
        await DispatchAsync(
            cleanTitle, StudioSubtitle, opt.Key, uri,
            IsInteractiveMode, interactiveIcon, interactiveIconType, ActionName, ActionUrl,
            IsNativeTrophyMode, TrophyGrade, (int)Math.Clamp(Math.Round(TrophyProgress), 0, 100),
            IsNativeTemplateMode, SelectedNativeTemplate, ExtraMessageText, SelectedNativeIcon,
            SelectedNativeChannel, SelectedSoundEffect,
            (int)Math.Clamp(Math.Round(IndicatorValue), 0, 100),
            SelectedDeviceType, SelectedBatteryState).ConfigureAwait(false);
    }

    [RelayCommand]
    public void SaveStudioAsPreset()
    {
        string t = SecurityGuard.SanitizeText(StudioTitle, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(t))
        {
            StatusBannerText = "Title required before saving as a preset.";
            return;
        }
        string s = SecurityGuard.SanitizeText(StudioSubtitle, SecurityGuard.MaxSubtitleLength);
        Ps5IconOption opt = PresetCatalog.FindIconByKey(StudioIconKey);
        string uri = opt.IsCustomUri ? StudioCustomUri.Trim() : opt.Uri;
        _customPresets.Insert(0, new PresetItem(PresetCatalog.CatCustom, t, s, opt.Key, uri, true));
        SettingsStore.SaveCustomPresets(_customPresets);
        RefreshPresetDeck();
        StatusBannerText = $"Saved custom preset: {t}";
    }

    [RelayCommand]
    public void UpdatePreset()
    {
        if (_editingPreset == null)
        {
            SaveStudioAsPreset();
            return;
        }
        string t = SecurityGuard.SanitizeText(StudioTitle, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(t))
        {
            StatusBannerText = "Title required before updating this preset.";
            return;
        }
        string s = SecurityGuard.SanitizeText(StudioSubtitle, SecurityGuard.MaxSubtitleLength);
        Ps5IconOption opt = PresetCatalog.FindIconByKey(StudioIconKey);
        string uri = opt.IsCustomUri ? StudioCustomUri.Trim() : opt.Uri;
        var updated = new PresetItem(PresetCatalog.CatCustom, t, s, opt.Key, uri, true);
        _customPresets.Remove(_editingPreset);
        _customPresets.Insert(0, updated);
        _editingPreset = updated;
        SettingsStore.SaveCustomPresets(_customPresets);
        RefreshPresetDeck();
        StatusBannerText = $"Updated preset: {t}";
    }

    [RelayCommand]
    public void ClearStudio()
    {
        _editingPreset = null;
        IsEditingCustom = false;
        StudioTitle = string.Empty;
        StudioSubtitle = string.Empty;
        StudioIconKey = "default";
        StudioCustomUri = string.Empty;
        SelectToastMode("debug");
    }

    [RelayCommand]
    public void ClearHistory()
    {
        History.Clear();
        HasHistory = false;
        SettingsStore.SaveHistory([]);
    }

    [RelayCommand]
    public async Task RefireHistoryAsync(SendHistoryEntry? entry)
    {
        if (entry == null) return;
        string iconType = string.Equals(entry.InteractiveIconType, "Url", StringComparison.OrdinalIgnoreCase) &&
                          entry.IconUri.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
            ? "Url"
            : "Predefined";
        string interactiveIcon = iconType == "Url"
            ? entry.IconUri
            : PresetCatalog.FindIconByKey(entry.IconKey).PredefinedName;
        await DispatchAsync(
            entry.Title, entry.Subtitle, entry.IconKey, entry.IconUri,
            entry.IsInteractive, interactiveIcon, iconType, entry.ActionName, entry.ActionUrl,
            entry.IsNativeTrophy, string.IsNullOrEmpty(entry.TrophyGrade) ? "gold" : entry.TrophyGrade,
            isNativeTemplate: entry.IsNativeTemplate,
            nativeTemplate: string.IsNullOrEmpty(entry.NativeTemplate) ? "custom_a" : entry.NativeTemplate,
            extraMessage: entry.ExtraMessage,
            nativeIcon: entry.NativeIcon,
            channelType: string.IsNullOrEmpty(entry.ChannelType) ? "SystemFeedback" : entry.ChannelType,
            soundEffect: string.IsNullOrEmpty(entry.SoundEffect) ? "default" : entry.SoundEffect,
            indicatorValue: Math.Clamp(entry.IndicatorValue, 0, 100),
            deviceType: string.IsNullOrEmpty(entry.DeviceType) ? "game" : entry.DeviceType,
            batteryState: entry.BatteryState).ConfigureAwait(false);
    }

    [RelayCommand]
    public async Task TestSequenceStepAsync(DesktopSequenceStepVm? stepVm)
    {
        if (stepVm == null) return;
        await DispatchAsync(stepVm.Step.Title, stepVm.Step.Subtitle, stepVm.Step.IconKey, stepVm.Step.IconUri).ConfigureAwait(false);
    }

    [RelayCommand]
    public void AppendStudioToast()
    {
        string title = SecurityGuard.SanitizeText(StudioTitle, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(title)) return;
        string sub = SecurityGuard.SanitizeText(StudioSubtitle, SecurityGuard.MaxSubtitleLength);
        string icon = StudioIconKey == "custom" ? StudioCustomUri : StudioIconKey;
        string line = $"{title} | {sub} | {icon} | {Math.Clamp(SequenceDelay, PresetCatalog.MinSequenceDelaySeconds, 60m).ToString("0.00", CultureInfo.InvariantCulture)}";
        SequenceScript = string.IsNullOrWhiteSpace(SequenceScript) ? line : $"{SequenceScript.TrimEnd()}{Environment.NewLine}{line}";
    }

    [RelayCommand]
    public void SaveCustomSequence()
    {
        string name = SecurityGuard.SanitizeText(NewSequenceName, 80);
        if (string.IsNullOrEmpty(name)) name = $"Custom {DateTime.Now:HH:mm}";
        var seq = new SequencePreset(name, Math.Clamp(SequenceDelay, PresetCatalog.MinSequenceDelaySeconds, 60m), SequenceScript, SequenceLoop, true);
        _customSequences.Add(seq);
        SettingsStore.SaveCustomSequences(_customSequences);
        NewSequenceName = string.Empty;
        ReloadSequences(PresetCatalog.SequencePresets.Length + _customSequences.Count - 1);
        StatusBannerText = $"Saved custom sequence: {name}";
    }

    [RelayCommand]
    public void DeleteSelectedSequence()
    {
        if (SelectedSequence == null || !SelectedSequence.IsCustom) return;
        string name = SelectedSequence.Name;
        _customSequences.Remove(SelectedSequence);
        SettingsStore.SaveCustomSequences(_customSequences);
        ReloadSequences(0);
        StatusBannerText = $"Deleted sequence: {name}";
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
                        ProgressPercent = Math.Round((idx + 1) * 100.0 / steps.Count, 1);
                        SequenceStatusText = $"Playing {idx + 1}/{steps.Count}: {steps[idx].Title}";
                    });
                    await DispatchAsync(steps[i].Title, steps[i].Subtitle, steps[i].IconKey, steps[i].IconUri, ct: ct).ConfigureAwait(false);
                    if (i < steps.Count - 1 || SequenceLoop)
                    {
                        decimal waitSec = steps[i].DelaySecondsOverride > 0
                            ? Math.Clamp(steps[i].DelaySecondsOverride, PresetCatalog.MinSequenceDelaySeconds, 60m)
                            : Math.Clamp(SequenceDelay, PresetCatalog.MinSequenceDelaySeconds, 60m);
                        int waitMs = Math.Max(ToastRouter.MinimumSequenceIntervalMs, (int)(waitSec * 1000m));
                        await Task.Delay(waitMs, ct).ConfigureAwait(false);
                    }
                }
            } while (SequenceLoop && !ct.IsCancellationRequested);
            Dispatcher.UIThread.Post(() => { ProgressPercent = 0; SequenceStatusText = "Sequence finished"; RebuildTimeline(-1); });
        }
        catch (OperationCanceledException)
        {
            Dispatcher.UIThread.Post(() => { ProgressPercent = 0; SequenceStatusText = "Stopped"; RebuildTimeline(-1); });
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

        string host = (SelectedHost ?? string.Empty).Trim();
        int elfPort = ElfLoaderPort;
        int notifyPort = TcpNotifyPort;
        string engineUrl = EngineUrl;
        bool allowLan = AllowLanEngine;

        PostUi(() =>
        {
            IsProbing = true;
            ConnectionBadge = Loc["StatusProbing"];
        });
        try
        {
            ConsoleHealthReport report = await Ps5LanDiscovery
                .ProbeConsoleHealthAsync(host, elfPort, notifyPort, engineUrl, allowLan, ct)
                .ConfigureAwait(false);
            if (ct.IsCancellationRequested || myGen != Volatile.Read(ref _probeGeneration)) return;

            PostUi(() =>
            {
                if (myGen != Volatile.Read(ref _probeGeneration)) return;
                _lastHealth = report;
                LastProbedText = $"Checked {DateTime.Now:HH:mm:ss}";
                HealthSummary = report.Summary;
                HealthServices.Clear();
                foreach (ServiceProbeResult s in report.Services) HealthServices.Add(new DesktopServiceProbeVm(s));
                if (string.IsNullOrWhiteSpace(host))
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = DesktopDaemonState.Offline;
                    ConnectionBadge = Loc["StatusEnterIp"];
                    DaemonBadge = Loc["BadgeOffline"];
                    ActiveElfHeadline = "No PS5 IP configured";
                    ActiveElfSubline = "Enter your PS5 IP in the top bar or click Scan LAN below.";
                    ToasterState = DesktopToasterState.Sleeping;
                    ToasterStatusChip = Loc["ToasterSleeping"];
                    PreviewFidelityBadge = "Enter PS5 IP";
                    IsPreviewFallbackWarning = true;
                }
                else if (!string.IsNullOrEmpty(report.HostValidationError))
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = DesktopDaemonState.Failed;
                    ConnectionBadge = Loc["StatusInvalidIp"];
                    DaemonBadge = Loc["BadgeDeployFailed"];
                    ActiveElfHeadline = "Invalid PS5 address";
                    ActiveElfSubline = report.HostValidationError;
                    ToasterState = DesktopToasterState.Burnt;
                    ToasterStatusChip = Loc["ToasterBurnt"];
                    PreviewFidelityBadge = "Invalid Host";
                    IsPreviewFallbackWarning = true;
                }
                else if (report.DaemonOnline)
                {
                    string ver = string.IsNullOrWhiteSpace(report.DaemonVersion) ? "?" : report.DaemonVersion;
                    _activeDaemonVersion = ver;
                    DaemonState = DesktopDaemonState.Active;
                    ConnectionBadge = Loc.Format("StatusConnectedElf", ver);
                    DaemonBadge = Loc.Format("BadgeElfActive", ver);
                    ActiveElfHeadline = $"ps5_toastd.elf is ACTIVE (v{ver})";
                    ActiveElfSubline = report.DaemonInteractive
                        ? $"Connected to {host}:{notifyPort} · Native icons + Interactive buttons · FW {(string.IsNullOrEmpty(report.DaemonFwVersion) ? "unknown" : report.DaemonFwVersion)}"
                        : $"Connected to {host}:{notifyPort} · Native Orbis icons · FW {(string.IsNullOrEmpty(report.DaemonFwVersion) ? "unknown" : report.DaemonFwVersion)}";
                    ToasterState = DesktopToasterState.Popped;
                    ToasterPopNonce++;
                    ToasterStatusChip = Loc["ToasterPopped"];
                    PreviewFidelityBadge = report.DaemonInteractive
                        ? $"Daemon :{notifyPort} · Native + Interactive"
                        : $"Daemon :{notifyPort} · Native Icons";
                    IsPreviewFallbackWarning = false;
                    ApplyTelemetry(
                        report.DaemonFwVersion, report.DaemonPid, report.DaemonRestMode,
                        report.DaemonResumes, report.DaemonKstuffLoaded, report.DaemonKstuffResumeGate,
                        report.DaemonShadowMountLoaded, report.DaemonCompanions, report.DaemonConflicts);
                }
                else if (report.Notify6969Open)
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = DesktopDaemonState.GenericListener;
                    ConnectionBadge = Loc.Format("StatusConnectedNotify", notifyPort);
                    DaemonBadge = "No ELF · Generic";
                    ActiveElfHeadline = $"TCP :{notifyPort} open — no ps5_toastd.elf active";
                    ActiveElfSubline = "A generic listener answered TCP connect, not ps5_toastd.elf. Deploy ps5_toastd.elf for native icons & interactive buttons.";
                    if (ToasterState != DesktopToasterState.Burnt)
                    {
                        ToasterState = DesktopToasterState.Sleeping;
                        ToasterStatusChip = Loc["ToasterSleeping"];
                    }
                    PreviewFidelityBadge = "Generic Listener (No ELF)";
                    IsPreviewFallbackWarning = true;
                }
                else if (report.ElfPrimaryOpen || report.Elf9021Open || report.Elf9020Open)
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    int openPort = report.Elf9021Open ? 9021 : (report.ElfPrimaryOpen ? elfPort : 9020);
                    DaemonState = DesktopDaemonState.ReadyToDeploy;
                    ConnectionBadge = Loc["StatusPs5OnlineNoElf"];
                    DaemonBadge = Loc["BadgeElfNotActive"];
                    ActiveElfHeadline = "PS5 Online — No .elf Active";
                    ActiveElfSubline = $"elfldr is listening on {host}:{openPort}, but ps5_toastd.elf is not running on :{notifyPort}. Click Deploy to PS5 to activate it.";
                    if (ToasterState != DesktopToasterState.Burnt)
                    {
                        ToasterState = DesktopToasterState.Sleeping;
                        ToasterStatusChip = Loc["ToasterSleeping"];
                    }
                    PreviewFidelityBadge = "ELF · Native cxml:// Icons";
                    IsPreviewFallbackWarning = false;
                }
                else if (report.Ps5UploadOnline)
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = DesktopDaemonState.Offline;
                    ConnectionBadge = Loc["StatusBridgeOnly"];
                    DaemonBadge = "Bridge Only";
                    ActiveElfHeadline = "PS5Upload bridge only — No .elf Active";
                    ActiveElfSubline = $"Direct PS5 ports on {host} are closed. PS5Upload v{report.Ps5UploadVersion} is available as text-only fallback.";
                    if (ToasterState != DesktopToasterState.Burnt)
                    {
                        ToasterState = DesktopToasterState.Sleeping;
                        ToasterStatusChip = Loc["ToasterSleeping"];
                    }
                    PreviewFidelityBadge = "Text-Only (Bridge Fallback)";
                    IsPreviewFallbackWarning = true;
                }
                else
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = DesktopDaemonState.Offline;
                    ConnectionBadge = Loc["StatusOffline"];
                    DaemonBadge = Loc["BadgeOffline"];
                    ActiveElfHeadline = "Console Offline — No .elf Active";
                    ActiveElfSubline = $"No PS5 services reachable on {host}. Power on PS5 with elfldr (:{elfPort}) active, or check your IP / firewall.";
                    if (ToasterState != DesktopToasterState.Burnt)
                    {
                        ToasterState = DesktopToasterState.Sleeping;
                        ToasterStatusChip = Loc["ToasterSleeping"];
                    }
                    PreviewFidelityBadge = "Offline (Unverified)";
                    IsPreviewFallbackWarning = true;
                }
                ApplyStateBrushes(DaemonState);
                Log($"PROBE {(string.IsNullOrEmpty(host) ? "(empty)" : host)} -> {report.Summary}");
                foreach (string d in report.Diagnostics)
                {
                    Log($"  • {d}");
                }
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            PostUi(() =>
            {
                if (myGen != Volatile.Read(ref _probeGeneration)) return;
                DaemonState = DesktopDaemonState.Failed;
                ApplyStateBrushes(DaemonState);
                ConnectionBadge = Loc["StatusProbeError"];
                ActiveElfHeadline = "Probe failed";
                ActiveElfSubline = ex.Message;
                ToasterState = DesktopToasterState.Burnt;
                ToasterStatusChip = Loc["ToasterBurnt"];
                StatusBannerText = ex.Message;
            });
        }
        finally
        {
            if (myGen == Volatile.Read(ref _probeGeneration))
            {
                PostUi(() => IsProbing = false);
            }
            if (ReferenceEquals(Volatile.Read(ref _probeCts), cts))
            {
                Interlocked.CompareExchange(ref _probeCts, null, cts);
                cts.Dispose();
            }
        }
    }

    [RelayCommand]
    public async Task DeployDaemonAsync()
    {
        if (IsBusy) return;
        PostUi(() =>
        {
            IsBusy = true;
            DaemonState = DesktopDaemonState.Busy;
            ApplyStateBrushes(DaemonState);
            DaemonBadge = Loc["BadgeDeploying"];
            ActiveElfHeadline = $"Deploying ps5_toastd.elf to {SelectedHost}...";
            ActiveElfSubline = $"Sending payload to :{ElfLoaderPort} and verifying daemon on :{TcpNotifyPort}...";
            BusyStatusText = "Starting deploy...";
            ToasterState = DesktopToasterState.Cooking;
            ToasterStatusChip = Loc["ToasterCooking"];
        });
        var cookSw = Stopwatch.StartNew();
        try
        {
            ToastResult res = await Ps5ToastDaemonClient.DeployDaemonElfAsync(
                SelectedHost, ElfLoaderPort, TcpNotifyPort, true,
                msg => PostUi(() =>
                {
                    BusyStatusText = msg;
                    Log($"DEPLOY · {msg}");
                })).ConfigureAwait(false);
            if (cookSw.ElapsedMilliseconds < 450)
            {
                await Task.Delay((int)(450 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }
            if (res.Ok && res.VerifiedDaemon is { Online: true } live)
            {
                PostUi(() =>
                {
                    _activeDaemonVersion = string.IsNullOrWhiteSpace(live.Version) ? "?" : live.Version;
                    DaemonState = DesktopDaemonState.Active;
                    ApplyStateBrushes(DaemonState);
                    DaemonBadge = Loc.Format("BadgeElfActive", live.Version);
                    ConnectionBadge = Loc.Format("StatusConnectedElf", live.Version);
                    ActiveElfHeadline = $"ps5_toastd.elf is ACTIVE (v{live.Version})";
                    ActiveElfSubline = $"Connected to {SelectedHost}:{TcpNotifyPort} · Native icons + Interactive buttons · {live.LatencyMs} ms";
                    ToasterState = DesktopToasterState.Popped;
                    ToasterPopNonce++;
                    ToasterStatusChip = Loc["ToasterPopped"];
                    PreviewFidelityBadge = live.SupportsInteractive
                        ? $"Daemon :{TcpNotifyPort} · Native + Interactive"
                        : $"Daemon :{TcpNotifyPort} · Native Icons";
                    IsPreviewFallbackWarning = false;
                    ApplyTelemetry(
                        live.FwVersion, live.Pid, live.RestMode, live.Resumes,
                        live.KstuffLoaded, live.KstuffResumeGate, live.ShadowMountLoaded,
                        live.Companions, live.Conflicts);
                    StatusBannerText = string.IsNullOrEmpty(res.IconWarning) ? res.RawBody : res.IconWarning;
                    Log($"DEPLOY OK {res.RawBody}");
                });
                await ProbeAsync().ConfigureAwait(false);
            }
            else if (res.Ok)
            {
                PostUi(() =>
                {
                    DaemonState = DesktopDaemonState.PushedUnverified;
                    ApplyStateBrushes(DaemonState);
                    DaemonBadge = "Pushed · Unverified";
                    ActiveElfHeadline = "Payload sent — waiting for daemon reply";
                    ActiveElfSubline = string.IsNullOrEmpty(res.IconWarning) ? res.RawBody : res.IconWarning;
                    ToasterState = DesktopToasterState.Burnt;
                    ToasterStatusChip = Loc["ToasterBurnt"];
                    StatusBannerText = ActiveElfSubline;
                    Log($"DEPLOY UNVERIFIED {StatusBannerText}");
                });
                await ProbeAsync().ConfigureAwait(false);
            }
            else
            {
                PostUi(() =>
                {
                    DaemonState = DesktopDaemonState.Failed;
                    ApplyStateBrushes(DaemonState);
                    DaemonBadge = Loc["BadgeDeployFailed"];
                    ActiveElfHeadline = "Deploy failed";
                    ActiveElfSubline = res.Err;
                    ToasterState = DesktopToasterState.Burnt;
                    ToasterStatusChip = Loc["ToasterBurnt"];
                    StatusBannerText = res.Err;
                    Log($"DEPLOY FAIL {res.Err}");
                });
            }
        }
        catch (Exception ex)
        {
            PostUi(() =>
            {
                DaemonState = DesktopDaemonState.Failed;
                ApplyStateBrushes(DaemonState);
                DaemonBadge = Loc["BadgeDeployFailed"];
                ActiveElfHeadline = "Deploy error";
                ActiveElfSubline = ex.Message;
                ToasterState = DesktopToasterState.Burnt;
                ToasterStatusChip = Loc["ToasterBurnt"];
                StatusBannerText = ex.Message;
                Log($"DEPLOY EXCEPTION {ex.Message}");
            });
        }
        finally
        {
            PostUi(() =>
            {
                IsBusy = false;
                BusyStatusText = string.Empty;
            });
        }
    }

    [RelayCommand]
    public async Task InstallToPayloadManagerAsync()
    {
        if (IsBusy) return;
        PostUi(() =>
        {
            IsBusy = true;
            BusyStatusText = "Uploading to Payload Manager (:8084)...";
            ToasterState = DesktopToasterState.Cooking;
            ToasterStatusChip = Loc["ToasterCooking"];
        });
        var cookSw = Stopwatch.StartNew();
        try
        {
            ToastResult res = await Ps5ToastDaemonClient
                .InstallToPayloadManagerAsync(SelectedHost, Ps5ToastDaemonClient.DefaultPayloadManagerPort)
                .ConfigureAwait(false);
            if (cookSw.ElapsedMilliseconds < 400)
            {
                await Task.Delay((int)(400 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }
            PostUi(() =>
            {
                ToasterState = res.Ok ? DesktopToasterState.Popped : DesktopToasterState.Burnt;
                if (res.Ok) ToasterPopNonce++;
                ToasterStatusChip = res.Ok ? Loc["ToasterPopped"] : Loc["ToasterBurnt"];
                StatusBannerText = res.Ok ? res.RawBody : res.Err;
                Log(res.Ok ? $"PLDMGR OK {res.RawBody}" : $"PLDMGR FAIL {res.Err}");
            });
            await ProbeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            PostUi(() =>
            {
                ToasterState = DesktopToasterState.Burnt;
                ToasterStatusChip = Loc["ToasterBurnt"];
                StatusBannerText = ex.Message;
                Log($"PLDMGR EXCEPTION {ex.Message}");
            });
        }
        finally
        {
            PostUi(() => { IsBusy = false; BusyStatusText = string.Empty; });
        }
    }

    private void ApplyTelemetry(
        string fw, int pid, string restMode, int resumes,
        bool kstuff, bool kstuffGate, bool shadowMount,
        List<string> companions, List<string> conflicts)
    {
        HasDaemonTelemetry = true;
        DaemonFirmwareText = string.IsNullOrWhiteSpace(fw) ? "unknown" : fw;
        DaemonPidText = pid > 0 ? pid.ToString(CultureInfo.InvariantCulture) : "—";
        DaemonRestModeText = string.IsNullOrWhiteSpace(restMode) ? "unknown" : restMode;
        DaemonResumesText = resumes.ToString(CultureInfo.InvariantCulture);
        DaemonKstuffText = kstuff ? "Active" : "Off";
        DaemonKstuffBrush = BrushHelper.FromHex(kstuff ? "#FF22C55E" : "#FF708096");
        DaemonKstuffGateText = kstuffGate ? "Present" : (kstuff ? "Legacy" : "N/A");
        DaemonKstuffGateBrush = BrushHelper.FromHex(kstuffGate ? "#FF22C55E" : (kstuff ? "#FFF59E0B" : "#FF708096"));
        DaemonShadowMountText = shadowMount ? "Active" : "Off";
        DaemonShadowMountBrush = BrushHelper.FromHex(shadowMount ? "#FF22C55E" : "#FF708096");
        DaemonCompanionsText = companions.Count > 0 ? string.Join(", ", companions) : "None detected";
        HasDaemonConflicts = conflicts.Count > 0;
        DaemonConflictsText = conflicts.Count > 0 ? string.Join(", ", conflicts) : string.Empty;
    }

    public void ApplyDemoStateForDumpUi()
    {
        SuppressPersistence = true;
        SelectedHost = "192.0.2.10";
        SelectedConsoleName = "PS5-Demo";
        _activeDaemonVersion = "1.0.1";
        DaemonState = DesktopDaemonState.Active;
        ApplyStateBrushes(DaemonState);
        ConnectionBadge = Loc.Format("StatusConnectedElf", "1.0.1");
        DaemonBadge = Loc.Format("BadgeElfActive", "1.0.1");
        ActiveElfHeadline = "ps5_toastd.elf is ACTIVE (v1.0.1)";
        ActiveElfSubline = "Connected to 192.0.2.10:6969 · Native icons + Interactive buttons · FW 14.40";
        LastProbedText = "Checked 12:04:18";
        ToasterState = DesktopToasterState.Popped;
        ToasterStatusChip = Loc["ToasterPopped"];
        PreviewFidelityBadge = "Daemon :6969 · Native + Interactive";
        IsPreviewFallbackWarning = false;
        HealthSummary = "Daemon v1.0.1 live · Native icons + Interactive buttons";
        StatusBannerText = "Connected to PS5-Demo (192.0.2.10) · Offline preview mode";
        ApplyTelemetry("14.40", 1842, "event_flag+sigcont", 1, true, true, true, ["kstuff", "shadowmount", "pldmgr"], []);

        HealthServices.Clear();
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("daemon", "ps5_toastd / Notify", "TCP :6969", true, 11, "ps5_toastd v1.0.1 · Native + Interactive · FW 14.40")));
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("elf_p", "ELF Loader (Primary)", "TCP :9021", true, 6, "Ready for deploy & one-shot cxml:// icons")));
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("elf_a", "ELF Loader (Alt)", "TCP :9020", false, 0, "Closed")));
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("ddp", "PS5 DDP Discovery", "UDP :9302", true, 0, "Awake · FW 14.40")));
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("pld", "Payload Manager", "TCP :8084", true, 5, "Autoload storage available")));
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("ftp", "PS5 FTP Server", "TCP :2121", false, 0, "Closed")));
        HealthServices.Add(new DesktopServiceProbeVm(new ServiceProbeResult("bridge", "PS5Upload Bridge", "HTTP :19113", false, 0, "Not running (optional)")));

        History.Clear();
        History.Add(new SendHistoryEntry
        {
            Timestamp = "12:04:18",
            ConsoleHost = "192.0.2.10",
            Transport = "Daemon:6969 (Native Trophy · platinum)",
            LatencyMs = 40,
            Ok = true,
            Title = "Touch Grass",
            Subtitle = "PS5 Debug Toast",
            IconKey = "trophy",
            IconUri = PresetCatalog.UriTrophy,
            IsNativeTrophy = true,
            TrophyGrade = "platinum"
        });
        History.Add(new SendHistoryEntry
        {
            Timestamp = "12:02:55",
            ConsoleHost = "192.0.2.10",
            Transport = "Daemon:6969 (Interactive)",
            LatencyMs = 38,
            Ok = true,
            Title = "Open Debug Settings",
            Subtitle = "Press button to jump directly",
            IconKey = "system",
            IconUri = PresetCatalog.UriSystem,
            IsInteractive = true,
            ActionName = "Open Debug Settings",
            ActionUrl = "pssettings:play?function=debug_settings"
        });
        HasHistory = History.Count > 0;

        SelectToastMode("trophy");
        TrophyGrade = "platinum";
        TrophyProgress = 100m;
        StudioTitle = "Touch Grass";
        StudioSubtitle = "PS5 Debug Toast";
        StudioIconKey = "trophy";
        StudioCustomUri = PresetCatalog.UriTrophy;
        RefreshPreviewIcon();
        UpdateTrophyTierFromGrade();
        Log("Demo preview state loaded (no network requests performed).");
    }

    [RelayCommand]
    public async Task PingDaemonAsync()
    {
        if (IsBusy) return;
        PostUi(() =>
        {
            IsBusy = true;
            BusyStatusText = $"Pinging {SelectedHost}:{TcpNotifyPort}...";
            ToasterState = DesktopToasterState.Cooking;
            ToasterStatusChip = Loc["ToasterCooking"];
        });
        var cookSw = Stopwatch.StartNew();
        try
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(SelectedHost, TcpNotifyPort, 1200).ConfigureAwait(false);
            if (cookSw.ElapsedMilliseconds < 400)
            {
                await Task.Delay((int)(400 - cookSw.ElapsedMilliseconds)).ConfigureAwait(false);
            }
            PostUi(() =>
            {
                if (ping.Online)
                {
                    _activeDaemonVersion = string.IsNullOrWhiteSpace(ping.Version) ? "?" : ping.Version;
                    DaemonState = DesktopDaemonState.Active;
                    ApplyStateBrushes(DaemonState);
                    DaemonBadge = Loc.Format("BadgeElfActive", ping.Version);
                    ConnectionBadge = Loc.Format("StatusConnectedElf", ping.Version);
                    ActiveElfHeadline = $"ps5_toastd.elf is ACTIVE (v{ping.Version})";
                    ActiveElfSubline = $"Connected to {SelectedHost}:{TcpNotifyPort} · {ping.LatencyMs} ms";
                    ToasterState = DesktopToasterState.Popped;
                    ToasterPopNonce++;
                    ToasterStatusChip = Loc["ToasterPopped"];
                    PreviewFidelityBadge = ping.SupportsInteractive
                        ? $"Daemon :{TcpNotifyPort} · Native + Interactive"
                        : $"Daemon :{TcpNotifyPort} · Native Icons";
                    IsPreviewFallbackWarning = false;
                    ApplyTelemetry(
                        ping.FwVersion, ping.Pid, ping.RestMode, ping.Resumes,
                        ping.KstuffLoaded, ping.KstuffResumeGate, ping.ShadowMountLoaded,
                        ping.Companions, ping.Conflicts);
                    StatusBannerText = $"ps5_toastd v{ping.Version} online ({ping.LatencyMs} ms, FW {DaemonFirmwareText}, interactive={ping.SupportsInteractive})";
                    Log($"PING OK {SelectedHost}:{TcpNotifyPort} -> v{ping.Version} ({ping.LatencyMs} ms)");
                }
                else
                {
                    string diag = string.IsNullOrWhiteSpace(ping.Diagnostic) ? ping.RawMessage : ping.Diagnostic;
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonState = ping.TcpConnected ? DesktopDaemonState.GenericListener : DesktopDaemonState.Offline;
                    ApplyStateBrushes(DaemonState);
                    DaemonBadge = ping.TcpConnected ? "No ELF · Generic" : Loc["BadgeOffline"];
                    ConnectionBadge = ping.TcpConnected ? Loc.Format("StatusConnectedNotify", TcpNotifyPort) : Loc["StatusOffline"];
                    ActiveElfHeadline = ping.TcpConnected
                        ? $"TCP :{TcpNotifyPort} open — not ps5_toastd.elf"
                        : "ps5_toastd.elf not responding";
                    ActiveElfSubline = $"Ping {SelectedHost}:{TcpNotifyPort} failed ({ping.LatencyMs} ms): {diag}";
                    ToasterState = DesktopToasterState.Burnt;
                    ToasterStatusChip = Loc["ToasterBurnt"];
                    PreviewFidelityBadge = ping.TcpConnected ? "Generic Listener (No ELF)" : "Offline (Unverified)";
                    IsPreviewFallbackWarning = true;
                    StatusBannerText = $"No ps5_toastd reply on {SelectedHost}:{TcpNotifyPort} ({diag})";
                    Log($"PING FAIL {SelectedHost}:{TcpNotifyPort} ({ping.LatencyMs} ms, tcp={ping.TcpConnected}): {diag}");
                }
            });
        }
        catch (Exception ex)
        {
            PostUi(() =>
            {
                ToasterState = DesktopToasterState.Burnt;
                ToasterStatusChip = Loc["ToasterBurnt"];
                StatusBannerText = ex.Message;
                Log($"PING EXCEPTION {ex.Message}");
            });
        }
        finally
        {
            PostUi(() => { IsBusy = false; BusyStatusText = string.Empty; });
        }
    }

    [RelayCommand]
    public async Task StopDaemonAsync()
    {
        if (IsBusy) return;
        PostUi(() =>
        {
            IsBusy = true;
            BusyStatusText = $"Stopping daemon on {SelectedHost}:{TcpNotifyPort}...";
            ToasterState = DesktopToasterState.Cooking;
            ToasterStatusChip = Loc["ToasterCooking"];
        });
        try
        {
            ToastResult res = await Ps5ToastDaemonClient.StopDaemonAsync(SelectedHost, TcpNotifyPort).ConfigureAwait(false);
            PostUi(() =>
            {
                ToasterState = res.Ok ? DesktopToasterState.Sleeping : DesktopToasterState.Burnt;
                ToasterStatusChip = res.Ok ? Loc["ToasterSleeping"] : Loc["ToasterBurnt"];
                StatusBannerText = res.Ok ? "ps5_toastd stopped cleanly." : res.Err;
            });
            await ProbeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            PostUi(() =>
            {
                ToasterState = DesktopToasterState.Burnt;
                ToasterStatusChip = Loc["ToasterBurnt"];
                StatusBannerText = ex.Message;
            });
        }
        finally
        {
            PostUi(() => { IsBusy = false; BusyStatusText = string.Empty; });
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
        DispatchAsync("You have earned a trophy!", "PS5 Debug Toast V1.0.1 · Native cxml:// test", "trophy", PresetCatalog.UriTrophy);

    [RelayCommand]
    public Task SendTestNativeTrophyAsync() =>
        DispatchAsync("Touch Grass", "PS5 Debug Toast V1.0.1", "trophy", PresetCatalog.UriTrophy,
            isNativeTrophy: true, trophyGrade: "platinum", trophyProgress: 100);

    [RelayCommand]
    public Task SendTestInteractiveAsync() =>
        DispatchAsync("ps5_toastd Interactive Test", "Press button to open PS5 Debug Settings", "system", PresetCatalog.UriSystem,
            true, "system", "Predefined", "Open Debug Settings", "pssettings:play?function=debug_settings");

    public void ExportElf(string path)
    {
        PayloadFileInfo? info = PayloadLocator.TryLoadDaemonElf();
        if (info == null)
        {
            StatusBannerText = "Sidecar payloads/ps5_toastd.elf not found.";
            return;
        }
        try
        {
            File.WriteAllBytes(path, info.Bytes);
            StatusBannerText = $"Exported ps5_toastd.elf ({info.SizeFormatted}) to {Path.GetFileName(path)}.";
        }
        catch (Exception ex)
        {
            StatusBannerText = $"Export failed: {ex.Message}";
        }
    }

    public void ExportCSource(string path)
    {
        string? src = PayloadLocator.LoadSourceText(PayloadLocator.DaemonSourceName);
        if (string.IsNullOrEmpty(src))
        {
            StatusBannerText = "Sidecar payloads/ps5_toastd.c not found.";
            return;
        }
        try
        {
            File.WriteAllText(path, src);
            StatusBannerText = $"Exported ps5_toastd.c to {Path.GetFileName(path)}.";
        }
        catch (Exception ex)
        {
            StatusBannerText = $"Export failed: {ex.Message}";
        }
    }

    public void ExportJsListener(string path)
    {
        try
        {
            File.WriteAllText(path, CompanionPayloads.BuildCustomPsNotifyPlusJs(TcpNotifyPort));
            StatusBannerText = $"Exported customPSNotify_plus.js for TCP :{TcpNotifyPort}.";
        }
        catch (Exception ex)
        {
            StatusBannerText = $"Export failed: {ex.Message}";
        }
    }

    private void LoadIntoStudio(PresetItem item)
    {
        _editingPreset = item.IsCustom ? item : null;
        IsEditingCustom = _editingPreset != null;
        StudioTitle = item.Title;
        StudioSubtitle = item.Subtitle;
        IsInteractiveMode = false;
        IsNativeTrophyMode = false;
        IsNativeTemplateMode = false;
        IsDebugMode = true;
        StudioIconKey = PresetCatalog.FindIconByKey(item.IconKey).Key;
        StudioCustomUri = item.IconUri;
        RefreshPreviewIcon();
        UpdateTrophyTierFromText();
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
        List<PresetItem> all = PresetCatalog.BuiltInPresets.Concat(_customPresets).ToList();
        TotalPresetCount = all.Count;
        foreach (DesktopCategoryVm c in Categories)
        {
            c.Count = c.Name == PresetCatalog.CatAll ? all.Count
                : c.Name == PresetCatalog.CatFavorites ? all.Count(p => Settings.FavoriteKeys.Contains(p.UniqueKey))
                : c.Name == PresetCatalog.CatCustom ? _customPresets.Count
                : all.Count(p => p.Category == c.Name);
        }

        IEnumerable<PresetItem> filtered = ActiveCategory == PresetCatalog.CatAll ? all
            : ActiveCategory == PresetCatalog.CatFavorites ? all.Where(p => Settings.FavoriteKeys.Contains(p.UniqueKey))
            : all.Where(p => p.Category == ActiveCategory);

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            filtered = filtered.Where(p =>
                p.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                p.Subtitle.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                p.Category.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }

        VisiblePresets.Clear();
        int idx = 0;
        foreach (PresetItem p in filtered)
        {
            var card = new DesktopPresetCardVm(p, Settings.FavoriteKeys.Contains(p.UniqueKey))
            {
                HotkeyLabel = ShowKeyboardHints && idx < 8 ? $"F{idx + 1}" : string.Empty
            };
            VisiblePresets.Add(card);
            idx++;
        }

        VisibleCount = VisiblePresets.Count;
        IsPresetsEmpty = VisibleCount == 0;
        OnPropertyChanged(nameof(PresetCountLabel));
        if (ActiveCategory == PresetCatalog.CatFavorites && string.IsNullOrWhiteSpace(SearchText))
        {
            EmptyTitle = "No favorites yet";
            EmptyMessage = "Star any preset to keep it here for instant access.";
        }
        else if (ActiveCategory == PresetCatalog.CatCustom && string.IsNullOrWhiteSpace(SearchText))
        {
            EmptyTitle = "No custom presets yet";
            EmptyMessage = "Save a notification from Toast Studio to add it here.";
        }
        else
        {
            EmptyTitle = "No matching presets";
            EmptyMessage = "Clear the search box or pick another category.";
        }
    }

    private async Task DispatchAsync(
        string title, string subtitle, string iconKey, string iconUri,
        bool isInteractive = false, string interactiveIcon = "download", string interactiveIconType = "Predefined",
        string actionName = "", string actionUrl = "",
        bool isNativeTrophy = false, string trophyGrade = "gold", int trophyProgress = 100,
        bool isNativeTemplate = false, string nativeTemplate = "custom_a", string extraMessage = "",
        string nativeIcon = "", string channelType = "SystemFeedback", string soundEffect = "default",
        int indicatorValue = 75, string deviceType = "game", string batteryState = "",
        CancellationToken ct = default)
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
            ActionUrl = actionUrl,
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
        }, ct).ConfigureAwait(false);

        PostUi(() =>
        {
            StatusBannerText = res.Ok
                ? $"Sent via {res.TransportUsed} ({res.LatencyMs} ms){(string.IsNullOrEmpty(res.IconWarning) ? "" : " · " + res.IconWarning)}"
                : $"Failed ({res.TransportUsed}): {res.Err}";
            Log(res.Ok ? $"SEND OK [{res.TransportUsed}] {res.LatencyMs}ms — {title}" : $"SEND FAIL [{res.TransportUsed}] — {res.Err}");

            if (res.Ok &&
                (res.TransportUsed.StartsWith("Daemon:", StringComparison.OrdinalIgnoreCase) && !HasDaemonTelemetry ||
                 res.TransportUsed.StartsWith("ELF:", StringComparison.OrdinalIgnoreCase) && ConnectionBadge == "Offline"))
            {
                _ = ProbeAsync();
            }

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
                ActionName = actionName,
                ActionUrl = actionUrl,
                Detail = res.Ok ? res.IconWarning : res.Err
            });
            while (History.Count > SecurityGuard.MaxHistoryEntries) History.RemoveAt(History.Count - 1);
            HasHistory = History.Count > 0;
            SettingsStore.SaveHistory(History);
        });
    }

    private void Log(string msg)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        PostUi(() =>
        {
            lock (_logLock)
            {
                _logLines.Add(line);
                while (_logLines.Count > 200) _logLines.RemoveAt(0);
                LogCount = _logLines.Count;
                LogText = string.Join(Environment.NewLine, _logLines);
            }
        });
    }
}
