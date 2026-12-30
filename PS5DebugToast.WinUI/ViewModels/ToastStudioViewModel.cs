using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PS5DebugToast.WinUI.Converters;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class ToastStudioViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private PresetItem? _editingPreset;

    public Services.LocService Loc => _main.Loc;
    public ObservableCollection<IconTileVm> IconTiles { get; } = [];
    public ObservableCollection<HistoryItemVm> History { get; } = [];
    public ObservableCollection<InteractivePreset> InteractiveTemplates { get; } = new(PresetCatalog.InteractivePresets);
    public ObservableCollection<NativeSystemPreset> NativePresets { get; } = new(PresetCatalog.NativeSystemPresets);
    public string[] NativeTemplateKeys { get; } = SecurityGuard.AllowedNativeTemplates;
    public string[] NativeIconKeys { get; } = PresetCatalog.ConfirmedPredefinedIcons;
    public string[] SoundEffectKeys { get; } = ["default", "none", "trophy", "platinum"];
    public string[] DeviceKeys { get; } = ["game", "psmove"];
    public string[] BatteryKeys { get; } = ["", "low", "empty"];
    public string[] DynamicTokens { get; } = ["{time}", "{date}", "{console}", "{ip}", "{rand100}", "{fps}"];

    [ObservableProperty]
    public partial string TitleText { get; set; } = "You have earned a trophy!";

    [ObservableProperty]
    public partial string SubtitleText { get; set; } = "Platinum - Touch Grass (Ultra Rare 0.01%)";

    [ObservableProperty]
    public partial string SelectedIconKey { get; set; } = "trophy";

    [ObservableProperty]
    public partial string CustomIconUri { get; set; } = PresetCatalog.UriTrophy;

    [ObservableProperty]
    public partial bool IsCustomUriSelected { get; set; }

    [ObservableProperty]
    public partial bool IsInteractiveMode { get; set; }

    [ObservableProperty]
    public partial bool IsNativeTrophyMode { get; set; }

    [ObservableProperty]
    public partial bool IsDebugMode { get; set; } = true;

    [ObservableProperty]
    public partial bool IsNativeTemplateMode { get; set; }

    [ObservableProperty]
    public partial string SelectedNativeTemplate { get; set; } = "message";

    [ObservableProperty]
    public partial string SelectedNativeIcon { get; set; } = "messages";

    [ObservableProperty]
    public partial string SelectedSoundEffect { get; set; } = "default";

    [ObservableProperty]
    public partial double IndicatorValue { get; set; } = 75;

    [ObservableProperty]
    public partial string SelectedDeviceType { get; set; } = "game";

    [ObservableProperty]
    public partial string SelectedBatteryState { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ExtraMessageText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TrophyGrade { get; set; } = "platinum";

    [ObservableProperty]
    public partial double TrophyProgress { get; set; } = 100;

    [ObservableProperty]
    public partial string ActionName { get; set; } = "Open Debug Settings";

    [ObservableProperty]
    public partial string ActionUrl { get; set; } = "pssettings:play?function=debug_settings";

    [ObservableProperty]
    public partial string ChannelType { get; set; } = "Downloads";

    [ObservableProperty]
    public partial string PreviewIconGlyph { get; set; } = "\uE734";

    [ObservableProperty]
    public partial Brush PreviewIconBrush { get; set; } = ColorHexHelper.BrushFromHex("#FBBF24");

    [ObservableProperty]
    public partial Brush PreviewIconBgBrush { get; set; } = ColorHexHelper.SubtleTintFromHex("#FBBF24", 0x2E);

    [ObservableProperty]
    public partial bool ShowPreviewIcon { get; set; } = true;

    [ObservableProperty]
    public partial string PreviewFidelityText { get; set; } = "Native cxml:// artwork";

    [ObservableProperty]
    public partial bool IsPreviewFallbackWarning { get; set; }

    [ObservableProperty]
    public partial string TrophyTierLabel { get; set; } = "PLATINUM";

    [ObservableProperty]
    public partial bool HasTrophyTier { get; set; } = true;

    [ObservableProperty]
    public partial Brush TrophyTierBrush { get; set; } = ColorHexHelper.BrushFromHex("#7DD3FC");

    [ObservableProperty]
    public partial Brush TrophyTierBgBrush { get; set; } = ColorHexHelper.SubtleTintFromHex("#7DD3FC", 0x33);

    public string PreviewMetaChip => IsNativeTrophyMode
        ? "♪ trophy · Trophies"
        : IsNativeTemplateMode
            ? $"♪ {SelectedSoundEffect} · {SelectedNativeTemplate}"
            : IsInteractiveMode
                ? $"♪ {ChannelType} · Interactive"
                : $"Orbis · {SelectedIconKey}";

    public string PreviewModeBadge => IsNativeTrophyMode
        ? "TROPHY"
        : IsNativeTemplateMode
            ? "NATIVE UI"
            : IsInteractiveMode
                ? "INTERACTIVE"
                : "DEBUG";

    [ObservableProperty]
    public partial bool IsEditingCustom { get; set; }

    [ObservableProperty]
    public partial bool IsSending { get; set; }

    [ObservableProperty]
    public partial bool HasHistory { get; set; }

    public string TitleCounter => $"{TitleText.Length} / {SecurityGuard.MaxTitleLength}";
    public string SubtitleCounter => $"{SubtitleText.Length} / {SecurityGuard.MaxSubtitleLength}";
    public string PreviewTitle => string.IsNullOrWhiteSpace(TitleText) ? "Notification Title" : TitleText;
    public string PreviewSubtitle => SubtitleText;
    public string PreviewActionLabel => string.IsNullOrWhiteSpace(ActionName) ? "Open" : ActionName;

    public ToastStudioViewModel(MainViewModel main)
    {
        _main = main;
        foreach (Ps5IconOption opt in PresetCatalog.IconOptions)
        {
            IconTiles.Add(new IconTileVm(opt));
        }

        foreach (SendHistoryEntry entry in SettingsStore.LoadHistory())
        {
            History.Add(new HistoryItemVm(entry));
        }
        HasHistory = History.Count > 0;
        RefreshPreviewIcon();
        RefreshPreviewFidelity();
        UpdateTrophyTierFromText();
    }

    partial void OnTitleTextChanged(string value)
    {
        OnPropertyChanged(nameof(TitleCounter));
        OnPropertyChanged(nameof(PreviewTitle));
        UpdateTrophyTierFromText();
    }

    partial void OnSubtitleTextChanged(string value)
    {
        OnPropertyChanged(nameof(SubtitleCounter));
        OnPropertyChanged(nameof(PreviewSubtitle));
        UpdateTrophyTierFromText();
    }

    partial void OnSelectedIconKeyChanged(string value)
    {
        Ps5IconOption opt = PresetCatalog.FindIconByKey(value);
        IsCustomUriSelected = opt.IsCustomUri;
        if (!opt.IsCustomUri)
        {
            CustomIconUri = opt.Uri;
        }
        RefreshPreviewIcon();
        OnPropertyChanged(nameof(PreviewMetaChip));
    }

    partial void OnSelectedNativeTemplateChanged(string value)
    {
        RefreshPreviewFidelity();
        OnPropertyChanged(nameof(PreviewMetaChip));
    }

    partial void OnSelectedSoundEffectChanged(string value) => OnPropertyChanged(nameof(PreviewMetaChip));
    partial void OnChannelTypeChanged(string value) => OnPropertyChanged(nameof(PreviewMetaChip));

    partial void OnIsInteractiveModeChanged(bool value)
    {
        if (value)
        {
            IsNativeTrophyMode = false;
            IsNativeTemplateMode = false;
            IsDebugMode = false;
        }
        else if (!IsNativeTrophyMode && !IsNativeTemplateMode)
        {
            IsDebugMode = true;
        }
        OnPropertyChanged(nameof(PreviewActionLabel));
        RefreshPreviewFidelity();
    }

    partial void OnIsNativeTrophyModeChanged(bool value)
    {
        if (value)
        {
            IsInteractiveMode = false;
            IsNativeTemplateMode = false;
            IsDebugMode = false;
            SelectedIconKey = "trophy";
            HasTrophyTier = true;
            UpdateTrophyTierFromGrade();
        }
        else if (!IsInteractiveMode && !IsNativeTemplateMode)
        {
            IsDebugMode = true;
        }
        RefreshPreviewFidelity();
    }

    partial void OnIsNativeTemplateModeChanged(bool value)
    {
        if (value)
        {
            IsInteractiveMode = false;
            IsNativeTrophyMode = false;
            IsDebugMode = false;
            HasTrophyTier = false;
        }
        else if (!IsInteractiveMode && !IsNativeTrophyMode)
        {
            IsDebugMode = true;
        }
        RefreshPreviewFidelity();
    }

    partial void OnTrophyGradeChanged(string value)
    {
        if (IsNativeTrophyMode) UpdateTrophyTierFromGrade();
    }

    private void UpdateTrophyTierFromGrade()
    {
        string g = SecurityGuard.NormalizeTrophyGrade(TrophyGrade);
        HasTrophyTier = true;
        TrophyTierLabel = g.ToUpperInvariant();
        string hex = g switch
        {
            "platinum" => "#7DD3FC",
            "gold" => "#FBBF24",
            "silver" => "#CBD5E1",
            _ => "#DE8242"
        };
        TrophyTierBrush = ColorHexHelper.BrushFromHex(hex);
        TrophyTierBgBrush = ColorHexHelper.SubtleTintFromHex(hex, 0x33);
    }

    partial void OnActionNameChanged(string value) => OnPropertyChanged(nameof(PreviewActionLabel));

    public void RefreshPreviewFidelity()
    {
        if (IsNativeTemplateMode)
        {
            PreviewFidelityText = _main.IsDaemonOnline
                ? $"ps5_toastd :{_main.TcpNotifyPort} · Native ({SelectedNativeTemplate})"
                : "Native PS5 System requires ps5_toastd.elf on :6969";
            IsPreviewFallbackWarning = !_main.IsDaemonOnline;
            ShowPreviewIcon = true;
        }
        else if (IsNativeTrophyMode)
        {
            PreviewFidelityText = _main.IsDaemonOnline
                ? $"ps5_toastd :{_main.TcpNotifyPort} · Native Trophy (FW 14.40 verified)"
                : "Native Trophy requires ps5_toastd.elf on :6969";
            IsPreviewFallbackWarning = !_main.IsDaemonOnline;
            ShowPreviewIcon = true;
        }
        else if (IsInteractiveMode)
        {
            PreviewFidelityText = _main.IsDaemonOnline
                ? $"ps5_toastd :{_main.TcpNotifyPort} · Interactive Button"
                : "Requires ps5_toastd.elf daemon on :6969";
            IsPreviewFallbackWarning = !_main.IsDaemonOnline;
            ShowPreviewIcon = true;
        }
        else if (_main.IsBridgeOnlyFallback)
        {
            PreviewFidelityText = "Text-Only (PS5Upload Fallback)";
            IsPreviewFallbackWarning = true;
            ShowPreviewIcon = false;
        }
        else if (_main.IsDaemonOnline)
        {
            PreviewFidelityText = $"ps5_toastd :{_main.TcpNotifyPort} · Debug / Orbis";
            IsPreviewFallbackWarning = false;
            ShowPreviewIcon = true;
        }
        else if (_main.IsNativeIconReady)
        {
            PreviewFidelityText = $"Direct ELF :{_main.ElfLoaderPort} · Native cxml://";
            IsPreviewFallbackWarning = false;
            ShowPreviewIcon = true;
        }
        else
        {
            PreviewFidelityText = "Offline · Connect PS5 or Deploy ELF";
            IsPreviewFallbackWarning = true;
            ShowPreviewIcon = true;
        }
        OnPropertyChanged(nameof(PreviewMetaChip));
        OnPropertyChanged(nameof(PreviewModeBadge));
    }

    private void RefreshPreviewIcon()
    {
        Ps5IconOption opt = PresetCatalog.FindIconByKey(SelectedIconKey);
        PreviewIconGlyph = opt.Glyph;
        PreviewIconBrush = ColorHexHelper.BrushFromHex(opt.AccentHex);
        PreviewIconBgBrush = ColorHexHelper.SubtleTintFromHex(opt.AccentHex, 0x2E);
    }

    private void UpdateTrophyTierFromText()
    {
        if (SelectedIconKey != "trophy")
        {
            HasTrophyTier = false;
            return;
        }
        string combined = $"{TitleText} {SubtitleText}";
        if (combined.Contains("Platinum", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "PLATINUM";
            TrophyTierBrush = ColorHexHelper.BrushFromHex("#7DD3FC");
            TrophyTierBgBrush = ColorHexHelper.SubtleTintFromHex("#7DD3FC", 0x33);
        }
        else if (combined.Contains("Gold", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "GOLD";
            TrophyTierBrush = ColorHexHelper.BrushFromHex("#FBBF24");
            TrophyTierBgBrush = ColorHexHelper.SubtleTintFromHex("#FBBF24", 0x33);
        }
        else if (combined.Contains("Silver", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "SILVER";
            TrophyTierBrush = ColorHexHelper.BrushFromHex("#CBD5E1");
            TrophyTierBgBrush = ColorHexHelper.SubtleTintFromHex("#CBD5E1", 0x33);
        }
        else if (combined.Contains("Bronze", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "BRONZE";
            TrophyTierBrush = ColorHexHelper.BrushFromHex("#DE8242");
            TrophyTierBgBrush = ColorHexHelper.SubtleTintFromHex("#DE8242", 0x33);
        }
        else
        {
            HasTrophyTier = false;
        }
    }

    public void LoadFromPreset(PresetItem item)
    {
        _editingPreset = item.IsCustom ? item : null;
        IsEditingCustom = _editingPreset != null;
        TitleText = item.Title;
        SubtitleText = item.Subtitle;
        IsInteractiveMode = false;
        IsNativeTrophyMode = false;
        IsNativeTemplateMode = false;
        IsDebugMode = true;
        SelectedIconKey = PresetCatalog.FindIconByKey(item.IconKey).Key;
        if (!string.IsNullOrEmpty(item.IconUri))
        {
            CustomIconUri = item.IconUri;
        }
        UpdateTrophyTierFromText();
    }

    public void RecordHistory(SendHistoryEntry entry)
    {
        History.Insert(0, new HistoryItemVm(entry));
        while (History.Count > SecurityGuard.MaxHistoryEntries)
        {
            History.RemoveAt(History.Count - 1);
        }
        HasHistory = History.Count > 0;
        SettingsStore.SaveHistory(History.Select(h => h.Entry));
    }

    [RelayCommand]
    public void SelectToastMode(string mode)
    {
        switch (mode)
        {
            case "trophy":
                IsInteractiveMode = false;
                IsNativeTemplateMode = false;
                IsNativeTrophyMode = true;
                IsDebugMode = false;
                break;
            case "native":
                IsInteractiveMode = false;
                IsNativeTrophyMode = false;
                IsNativeTemplateMode = true;
                IsDebugMode = false;
                break;
            case "interactive":
                IsNativeTrophyMode = false;
                IsNativeTemplateMode = false;
                IsInteractiveMode = true;
                IsDebugMode = false;
                break;
            default:
                IsNativeTrophyMode = false;
                IsNativeTemplateMode = false;
                IsInteractiveMode = false;
                IsDebugMode = true;
                break;
        }
    }

    [RelayCommand]
    public void ApplyNativePreset(NativeSystemPreset? preset)
    {
        if (preset == null) return;
        SelectToastMode("native");
        SelectedNativeTemplate = preset.Template;
        SelectedNativeIcon = preset.Icon;
        ChannelType = preset.Channel;
        TitleText = preset.Title;
        SubtitleText = preset.Subtitle;
        IndicatorValue = preset.Value;
        SelectedDeviceType = preset.Device;
        SelectedBatteryState = preset.Battery;
        RefreshPreviewFidelity();
    }

    [RelayCommand]
    public void SelectTrophyGrade(string grade)
    {
        TrophyGrade = SecurityGuard.NormalizeTrophyGrade(grade);
    }

    [RelayCommand]
    public void FillTrophyTier(string tier)
    {
        SelectedIconKey = "trophy";
        TrophyGrade = SecurityGuard.NormalizeTrophyGrade(tier);
        if (IsInteractiveMode)
        {
            IsInteractiveMode = false;
            IsDebugMode = !IsNativeTrophyMode;
        }
        if (IsNativeTemplateMode)
        {
            PreviewFidelityText = _main.IsDaemonOnline
                ? $"ps5_toastd :{_main.TcpNotifyPort} · Native ({SelectedNativeTemplate})"
                : "Native PS5 System requires ps5_toastd.elf on :6969";
            IsPreviewFallbackWarning = !_main.IsDaemonOnline;
            ShowPreviewIcon = true;
        }
        else if (IsNativeTrophyMode)
        {
            TitleText = tier switch
            {
                "Bronze" => "First Blood",
                "Silver" => "Unstoppable Streak",
                "Gold" => "Clutch Play of the Night",
                _ => "Touch Grass"
            };
            SubtitleText = "PS5 Debug Toast";
            TrophyProgress = tier switch
            {
                "Bronze" => 25,
                "Silver" => 50,
                "Gold" => 85,
                _ => 100
            };
        }
        else
        {
            TitleText = "You have earned a trophy!";
            SubtitleText = tier switch
            {
                "Bronze" => "Bronze - First Blood (Common 88.4%)",
                "Silver" => "Silver - Unstoppable Streak (14.2%)",
                "Gold" => "Gold - Clutch Play of the Night (3.1%)",
                _ => "Platinum - Touch Grass (Ultra Rare 0.01%)"
            };
        }
    }

    [RelayCommand]
    public void SelectIcon(string key) => SelectedIconKey = key;

    [RelayCommand]
    public void AppendToken(string token)
    {
        if (string.IsNullOrEmpty(SubtitleText))
        {
            SubtitleText = token;
        }
        else if (SubtitleText.Length + token.Length + 1 <= SecurityGuard.MaxSubtitleLength)
        {
            SubtitleText = $"{SubtitleText} {token}";
        }
    }

    [RelayCommand]
    public void ApplyInteractiveTemplate(InteractivePreset? template)
    {
        if (template == null) return;
        IsInteractiveMode = true;
        ActionName = template.ActionName;
        ActionUrl = template.ActionUrl;
        TitleText = template.Label;
        SubtitleText = "Tap button on PS5 notification to jump directly";
    }

    [RelayCommand]
    public async Task SendAsync()
    {
        if (IsSending) return;
        string cleanTitle = SecurityGuard.SanitizeText(TitleText, SecurityGuard.MaxTitleLength);
        bool titleOptional = IsNativeTemplateMode &&
            SelectedNativeTemplate is "volume" or "mix" or "device" or "icon_only";
        if (string.IsNullOrEmpty(cleanTitle) && !titleOptional)
        {
            _main.ShowBanner("Title required", "Enter a notification title before sending.", InfoBarSeverity.Warning);
            return;
        }

        IsSending = true;
        try
        {
            Ps5IconOption opt = PresetCatalog.FindIconByKey(SelectedIconKey);
            string uri = opt.IsCustomUri ? CustomIconUri.Trim() : opt.Uri;
            string interactiveIcon = opt.IsCustomUri && CustomIconUri.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
                ? CustomIconUri.Trim()
                : opt.PredefinedName;
            string interactiveIconType = opt.IsCustomUri && CustomIconUri.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
                ? "Url"
                : "Predefined";

            await _main.DispatchToastAsync(
                cleanTitle,
                SubtitleText,
                opt.Key,
                uri,
                IsInteractiveMode,
                interactiveIcon,
                interactiveIconType,
                ActionName,
                ActionUrl,
                ChannelType,
                IsNativeTrophyMode,
                TrophyGrade,
                (int)Math.Clamp(Math.Round(TrophyProgress), 0, 100),
                IsNativeTemplateMode,
                SelectedNativeTemplate,
                ExtraMessageText,
                SelectedNativeIcon,
                SelectedSoundEffect,
                (int)Math.Clamp(Math.Round(IndicatorValue), 0, 100),
                SelectedDeviceType,
                SelectedBatteryState);
        }
        finally
        {
            _main.Enqueue(() => IsSending = false);
        }
    }

    [RelayCommand]
    public void SavePreset()
    {
        string cleanTitle = SecurityGuard.SanitizeText(TitleText, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(cleanTitle))
        {
            _main.ShowBanner("Title required", "Enter a title before saving as a preset.", InfoBarSeverity.Warning);
            return;
        }
        Ps5IconOption opt = PresetCatalog.FindIconByKey(SelectedIconKey);
        string uri = opt.IsCustomUri ? CustomIconUri.Trim() : opt.Uri;
        var item = new PresetItem(PresetCatalog.CatCustom, cleanTitle, SubtitleText, opt.Key, uri, true);
        _main.PresetDeck.AddOrUpdateCustom(item);
        _main.ShowBanner("Saved preset", $"Added \"{cleanTitle}\" to Custom presets.", InfoBarSeverity.Success);
    }

    [RelayCommand]
    public void UpdatePreset()
    {
        if (_editingPreset == null)
        {
            SavePreset();
            return;
        }
        string cleanTitle = SecurityGuard.SanitizeText(TitleText, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(cleanTitle))
        {
            _main.ShowBanner("Title required", "Enter a title before updating this preset.", InfoBarSeverity.Warning);
            return;
        }
        string cleanSub = SecurityGuard.SanitizeText(SubtitleText, SecurityGuard.MaxSubtitleLength);
        Ps5IconOption opt = PresetCatalog.FindIconByKey(SelectedIconKey);
        string uri = opt.IsCustomUri ? CustomIconUri.Trim() : opt.Uri;
        var updated = new PresetItem(PresetCatalog.CatCustom, cleanTitle, cleanSub, opt.Key, uri, true);
        _main.PresetDeck.AddOrUpdateCustom(updated, _editingPreset);
        _editingPreset = updated;
        _main.ShowBanner("Updated preset", $"Saved changes to \"{updated.Title}\".", InfoBarSeverity.Success);
    }

    [RelayCommand]
    public void Clear()
    {
        _editingPreset = null;
        IsEditingCustom = false;
        TitleText = string.Empty;
        SubtitleText = string.Empty;
        IsInteractiveMode = false;
        IsNativeTrophyMode = false;
        IsNativeTemplateMode = false;
        IsDebugMode = true;
        SelectedIconKey = "default";
    }

    [RelayCommand]
    public async Task RefireHistoryAsync(HistoryItemVm? item)
    {
        if (item == null) return;
        SendHistoryEntry e = item.Entry;
        string iconType = string.Equals(e.InteractiveIconType, "Url", StringComparison.OrdinalIgnoreCase) &&
                          e.IconUri.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
            ? "Url"
            : "Predefined";
        string interactiveIcon = iconType == "Url"
            ? e.IconUri
            : PresetCatalog.FindIconByKey(e.IconKey).PredefinedName;
        await _main.DispatchToastAsync(
            e.Title, e.Subtitle, e.IconKey, e.IconUri,
            isInteractive: e.IsInteractive,
            interactiveIcon: interactiveIcon,
            interactiveIconType: iconType,
            actionName: e.ActionName,
            actionUrl: e.ActionUrl,
            channelType: string.IsNullOrEmpty(e.ChannelType) ? "Downloads" : e.ChannelType,
            isNativeTrophy: e.IsNativeTrophy,
            trophyGrade: string.IsNullOrEmpty(e.TrophyGrade) ? "gold" : e.TrophyGrade,
            isNativeTemplate: e.IsNativeTemplate,
            nativeTemplate: string.IsNullOrEmpty(e.NativeTemplate) ? "custom_a" : e.NativeTemplate,
            extraMessage: e.ExtraMessage,
            nativeIcon: e.NativeIcon,
            soundEffect: string.IsNullOrEmpty(e.SoundEffect) ? "default" : e.SoundEffect,
            indicatorValue: Math.Clamp(e.IndicatorValue, 0, 100),
            deviceType: string.IsNullOrEmpty(e.DeviceType) ? "game" : e.DeviceType,
            batteryState: e.BatteryState);
    }

    [RelayCommand]
    public void ClearHistory()
    {
        History.Clear();
        HasHistory = false;
        SettingsStore.SaveHistory([]);
    }
}
