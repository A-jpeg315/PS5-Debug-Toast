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
    private PresetItem? _editingPreset;
    private CancellationTokenSource? _seqCts;
    private bool _isInitializing = true;

    public AppSettings Settings { get; }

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
        UseNativeTrophyForPresets = settings.UseNativeTrophyForPresets;

        _customPresets.AddRange(SettingsStore.LoadCustomPresets());
        _customSequences.AddRange(SettingsStore.LoadCustomSequences());
        foreach (SendHistoryEntry h in SettingsStore.LoadHistory()) History.Add(h);
        HasHistory = History.Count > 0;
        foreach (Ps5IconOption opt in PresetCatalog.IconOptions) IconTiles.Add(new DesktopIconTileVm(opt));
        foreach (string cat in PresetCatalog.Categories) Categories.Add(new DesktopCategoryVm(cat, 0, cat == ActiveCategory));
        ReloadSequences(0);

        RefreshPreviewIcon();
        UpdateTrophyTierFromText();
        RefreshPresetDeck();
        _isInitializing = false;
        Log($"PS5 Debug Toast Desktop V1.0.1 ready · {DaemonElfSummary}");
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
                foreach (ServiceProbeResult s in report.Services) HealthServices.Add(new DesktopServiceProbeVm(s));
                if (report.DaemonOnline)
                {
                    DaemonBadge = $"Live v{report.DaemonVersion}";
                    ConnectionDotBrush = BrushHelper.FromHex("#FF22C55E");
                    PreviewFidelityBadge = report.DaemonInteractive
                        ? $"Daemon :{notifyPort} · Native + Interactive"
                        : $"Daemon :{notifyPort} · Native Icons";
                    IsPreviewFallbackWarning = false;
                    ApplyTelemetry(
                        report.DaemonFwVersion, report.DaemonPid, report.DaemonRestMode,
                        report.DaemonResumes, report.DaemonKstuffLoaded, report.DaemonKstuffResumeGate,
                        report.DaemonShadowMountLoaded, report.DaemonCompanions, report.DaemonConflicts);
                }
                else if (report.Elf9021Open || report.Elf9020Open)
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonBadge = "Ready to Deploy";
                    ConnectionDotBrush = BrushHelper.FromHex("#FF2E8BFF");
                    PreviewFidelityBadge = "ELF · Native cxml:// Icons";
                    IsPreviewFallbackWarning = false;
                }
                else if (report.Ps5UploadOnline)
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonBadge = "Offline";
                    ConnectionDotBrush = BrushHelper.FromHex("#FFF59E0B");
                    PreviewFidelityBadge = "Text-Only (Bridge Fallback)";
                    IsPreviewFallbackWarning = true;
                }
                else
                {
                    HasDaemonTelemetry = false;
                    HasDaemonConflicts = false;
                    DaemonBadge = "Offline";
                    ConnectionDotBrush = BrushHelper.FromHex("#FFEF4444");
                    PreviewFidelityBadge = "Offline (Unverified)";
                    IsPreviewFallbackWarning = true;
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
    public async Task InstallToPayloadManagerAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            ToastResult res = await Ps5ToastDaemonClient
                .InstallToPayloadManagerAsync(SelectedHost, Ps5ToastDaemonClient.DefaultPayloadManagerPort)
                .ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                StatusBannerText = res.Ok ? res.RawBody : res.Err;
                Log(res.Ok ? $"PLDMGR OK {res.RawBody}" : $"PLDMGR FAIL {res.Err}");
            });
            await ProbeAsync().ConfigureAwait(false);
        }
        finally
        {
            Dispatcher.UIThread.Post(() => IsBusy = false);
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
        ConnectionBadge = "Daemon v1.0.1 (:6969)";
        ConnectionDotBrush = BrushHelper.FromHex("#FF22C55E");
        DaemonBadge = "Live v1.0.1";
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
        IsBusy = true;
        try
        {
            DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(SelectedHost, TcpNotifyPort).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                DaemonBadge = ping.Online ? $"Live v{ping.Version}" : "Offline";
                if (ping.Online)
                {
                    ApplyTelemetry(
                        ping.FwVersion, ping.Pid, ping.RestMode, ping.Resumes,
                        ping.KstuffLoaded, ping.KstuffResumeGate, ping.ShadowMountLoaded,
                        ping.Companions, ping.Conflicts);
                }
                StatusBannerText = ping.Online
                    ? $"ps5_toastd v{ping.Version} online ({ping.LatencyMs} ms, FW {DaemonFirmwareText}, interactive={ping.SupportsInteractive})"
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
                HotkeyLabel = idx < 8 ? $"F{idx + 1}" : string.Empty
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
        _logLines.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
        while (_logLines.Count > 200) _logLines.RemoveAt(0);
        LogText = string.Join(Environment.NewLine, _logLines);
    }
}
