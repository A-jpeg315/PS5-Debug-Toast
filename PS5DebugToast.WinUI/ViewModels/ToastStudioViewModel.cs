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

    public ObservableCollection<IconTileVm> IconTiles { get; } = [];
    public ObservableCollection<HistoryItemVm> History { get; } = [];
    public ObservableCollection<InteractivePreset> InteractiveTemplates { get; } = new(PresetCatalog.InteractivePresets);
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
    }

    partial void OnIsInteractiveModeChanged(bool value)
    {
        OnPropertyChanged(nameof(PreviewActionLabel));
        RefreshPreviewFidelity();
    }

    partial void OnActionNameChanged(string value) => OnPropertyChanged(nameof(PreviewActionLabel));

    public void RefreshPreviewFidelity()
    {
        if (IsInteractiveMode)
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
            PreviewFidelityText = $"ps5_toastd :{_main.TcpNotifyPort} · Native Icons";
            IsPreviewFallbackWarning = false;
            ShowPreviewIcon = true;
        }
        else
        {
            PreviewFidelityText = $"Direct ELF :{_main.ElfLoaderPort} · Native cxml://";
            IsPreviewFallbackWarning = false;
            ShowPreviewIcon = true;
        }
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
            HasTrophyTier = true; TrophyTierLabel = "PLATINUM"; TrophyTierBrush = ColorHexHelper.BrushFromHex("#7DD3FC");
        }
        else if (combined.Contains("Gold", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "GOLD"; TrophyTierBrush = ColorHexHelper.BrushFromHex("#FBBF24");
        }
        else if (combined.Contains("Silver", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "SILVER"; TrophyTierBrush = ColorHexHelper.BrushFromHex("#CBD5E1");
        }
        else if (combined.Contains("Bronze", StringComparison.OrdinalIgnoreCase))
        {
            HasTrophyTier = true; TrophyTierLabel = "BRONZE"; TrophyTierBrush = ColorHexHelper.BrushFromHex("#D97736");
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
    public void FillTrophyTier(string tier)
    {
        SelectedIconKey = "trophy";
        IsInteractiveMode = false;
        TitleText = "You have earned a trophy!";
        SubtitleText = tier switch
        {
            "Bronze" => "Bronze - First Blood (Common 88.4%)",
            "Silver" => "Silver - Unstoppable Streak (14.2%)",
            "Gold" => "Gold - Clutch Play of the Night (3.1%)",
            _ => "Platinum - Touch Grass (Ultra Rare 0.01%)"
        };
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
        if (string.IsNullOrEmpty(cleanTitle))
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
                ChannelType);
        }
        finally
        {
            IsSending = false;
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
        Ps5IconOption opt = PresetCatalog.FindIconByKey(SelectedIconKey);
        string uri = opt.IsCustomUri ? CustomIconUri.Trim() : opt.Uri;
        var updated = new PresetItem(PresetCatalog.CatCustom, TitleText.Trim(), SubtitleText.Trim(), opt.Key, uri, true);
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
        SelectedIconKey = "default";
    }

    [RelayCommand]
    public async Task RefireHistoryAsync(HistoryItemVm? item)
    {
        if (item == null) return;
        SendHistoryEntry e = item.Entry;
        await _main.DispatchToastAsync(
            e.Title, e.Subtitle, e.IconKey, e.IconUri,
            e.IsInteractive, PresetCatalog.FindIconByKey(e.IconKey).PredefinedName,
            "Predefined", e.ActionName, e.ActionUrl);
    }

    [RelayCommand]
    public void ClearHistory()
    {
        History.Clear();
        HasHistory = false;
        SettingsStore.SaveHistory([]);
    }
}
