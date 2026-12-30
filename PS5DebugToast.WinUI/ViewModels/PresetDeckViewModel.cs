using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class PresetDeckViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly List<PresetItem> _customPresets;
    private readonly Random _rng = new();

    public Services.LocService Loc => _main.Loc;
    public ObservableCollection<CategoryFilterVm> Categories { get; } = [];
    public ObservableCollection<PresetCardVm> VisiblePresets { get; } = [];

    [ObservableProperty]
    public partial string ActiveCategory { get; set; } = PresetCatalog.CatAll;

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ClickToSend { get; set; }

    [ObservableProperty]
    public partial bool UseNativeTrophyForPresets { get; set; }

    [ObservableProperty]
    public partial int TotalPresetCount { get; set; }

    [ObservableProperty]
    public partial int VisibleCount { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string EmptyTitle { get; set; } = "No matching presets";

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "Try another search term or switch categories.";

    public PresetDeckViewModel(MainViewModel main)
    {
        _main = main;
        _customPresets = SettingsStore.LoadCustomPresets();
        ClickToSend = main.Settings.ClickToSend;
        UseNativeTrophyForPresets = main.Settings.UseNativeTrophyForPresets;

        foreach (string cat in PresetCatalog.Categories)
        {
            Categories.Add(new CategoryFilterVm(cat, 0, cat == ActiveCategory));
        }

        RefreshCounts();
        RebuildVisible();
    }

    partial void OnSearchQueryChanged(string value) => RebuildVisible();
    partial void OnActiveCategoryChanged(string value)
    {
        foreach (CategoryFilterVm c in Categories)
        {
            c.IsSelected = c.Name == value;
        }
        RebuildVisible();
    }

    partial void OnClickToSendChanged(bool value)
    {
        _main.Settings.ClickToSend = value;
        SettingsStore.SaveSettings(_main.Settings);
    }

    partial void OnUseNativeTrophyForPresetsChanged(bool value)
    {
        _main.Settings.UseNativeTrophyForPresets = value;
        SettingsStore.SaveSettings(_main.Settings);
    }

    public IEnumerable<PresetItem> AllPresets => PresetCatalog.BuiltInPresets.Concat(_customPresets);

    public void RefreshCounts()
    {
        var all = AllPresets.ToList();
        TotalPresetCount = all.Count;
        var favs = new HashSet<string>(_main.Settings.FavoriteKeys, StringComparer.OrdinalIgnoreCase);

        foreach (CategoryFilterVm c in Categories)
        {
            c.Count = c.Name switch
            {
                PresetCatalog.CatAll => all.Count,
                PresetCatalog.CatFavorites => all.Count(p => favs.Contains(p.UniqueKey)),
                PresetCatalog.CatCustom => _customPresets.Count,
                _ => all.Count(p => p.Category == c.Name)
            };
        }
    }

    public void RebuildVisible()
    {
        var favs = new HashSet<string>(_main.Settings.FavoriteKeys, StringComparer.OrdinalIgnoreCase);
        string q = (SearchQuery ?? string.Empty).Trim();

        IEnumerable<PresetItem> query = AllPresets;
        if (ActiveCategory == PresetCatalog.CatFavorites)
        {
            query = query.Where(p => favs.Contains(p.UniqueKey));
        }
        else if (ActiveCategory != PresetCatalog.CatAll)
        {
            query = query.Where(p => p.Category == ActiveCategory);
        }

        if (!string.IsNullOrEmpty(q))
        {
            query = query.Where(p =>
                p.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Category.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        List<PresetItem> list = query.ToList();
        VisiblePresets.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            var card = new PresetCardVm(list[i], favs.Contains(list[i].UniqueKey));
            if (_main.ShowKeyboardHints && i < 8)
            {
                card.HotkeyLabel = $"F{i + 1}";
            }
            VisiblePresets.Add(card);
        }

        VisibleCount = VisiblePresets.Count;
        IsEmpty = VisibleCount == 0;
        if (ActiveCategory == PresetCatalog.CatFavorites && string.IsNullOrEmpty(q))
        {
            EmptyTitle = "No favorites yet";
            EmptyMessage = "Star any preset to keep it here for instant access.";
        }
        else if (ActiveCategory == PresetCatalog.CatCustom && string.IsNullOrEmpty(q))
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

    public void AddOrUpdateCustom(PresetItem item, PresetItem? replacing = null)
    {
        if (replacing != null)
        {
            _customPresets.Remove(replacing);
        }
        _customPresets.Insert(0, item);
        SettingsStore.SaveCustomPresets(_customPresets);
        RefreshCounts();
        RebuildVisible();
    }

    public void DeleteCustom(PresetItem item)
    {
        if (_customPresets.Remove(item))
        {
            SettingsStore.SaveCustomPresets(_customPresets);
            RefreshCounts();
            RebuildVisible();
        }
    }

    public void ExportPresetsToFile(string path)
    {
        try
        {
            SettingsStore.SaveCustomPresets(_customPresets, path);
            _main.ShowBanner("Exported custom presets", $"Saved {_customPresets.Count} preset(s) to {Path.GetFileName(path)}.", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            _main.ShowBanner("Export failed", ex.Message, InfoBarSeverity.Error);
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
            RefreshCounts();
            RebuildVisible();
            _main.ShowBanner("Imported presets", $"Added {added} new custom preset(s).", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            _main.ShowBanner("Import failed", ex.Message, InfoBarSeverity.Error);
        }
    }

    [RelayCommand]
    public void SelectCategory(string category)
    {
        ActiveCategory = category;
    }

    [RelayCommand]
    public void ClearFilters()
    {
        SearchQuery = string.Empty;
        ActiveCategory = PresetCatalog.CatAll;
    }

    [RelayCommand]
    public async Task ActivateCardAsync(PresetCardVm? card)
    {
        if (card == null) return;
        _main.Studio.LoadFromPreset(card.Item);
        if (ClickToSend)
        {
            bool asNativeTrophy = UseNativeTrophyForPresets &&
                (string.Equals(card.Item.Category, PresetCatalog.CatFakeTrophies, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(card.IconKey, "trophy", StringComparison.OrdinalIgnoreCase));
            NativePresetMapping? nativeMap = UseNativeTrophyForPresets && !asNativeTrophy
                ? PresetCatalog.TryMapPresetToNative(card.Item)
                : null;

            if (asNativeTrophy)
            {
                string grade = SecurityGuard.InferTrophyGradeFromText(card.Title, card.Subtitle);
                await _main.DispatchToastAsync(card.Title, card.Subtitle, card.IconKey, card.IconUri,
                    isNativeTrophy: true, trophyGrade: grade, trophyProgress: 100);
            }
            else if (nativeMap != null)
            {
                await _main.DispatchToastAsync(card.Title, card.Subtitle, card.IconKey, card.IconUri,
                    channelType: nativeMap.Channel,
                    isNativeTemplate: true,
                    nativeTemplate: nativeMap.Template,
                    nativeIcon: nativeMap.Icon,
                    indicatorValue: nativeMap.Value,
                    deviceType: nativeMap.Device,
                    batteryState: nativeMap.Battery);
            }
            else
            {
                await _main.DispatchToastAsync(card.Title, card.Subtitle, card.IconKey, card.IconUri);
            }
        }
        else
        {
            _main.RequestNavigate(1);
        }
    }

    [RelayCommand]
    public void EditInStudio(PresetCardVm? card)
    {
        if (card == null) return;
        _main.Studio.LoadFromPreset(card.Item);
        _main.RequestNavigate(1);
    }

    [RelayCommand]
    public void DeletePreset(PresetCardVm? card)
    {
        if (card == null || !card.IsCustom) return;
        string title = card.Title;
        DeleteCustom(card.Item);
        _main.ShowBanner("Deleted preset", $"Removed \"{title}\" from Custom presets.", InfoBarSeverity.Informational);
    }

    [RelayCommand]
    public void ToggleFavorite(PresetCardVm? card)
    {
        if (card == null) return;
        string key = card.Item.UniqueKey;
        if (_main.Settings.FavoriteKeys.Remove(key))
        {
            card.IsFavorite = false;
        }
        else
        {
            _main.Settings.FavoriteKeys.Add(key);
            card.IsFavorite = true;
        }
        SettingsStore.SaveSettings(_main.Settings);
        RefreshCounts();
        if (ActiveCategory == PresetCatalog.CatFavorites)
        {
            RebuildVisible();
        }
    }

    [RelayCommand]
    public async Task FireRandomAsync()
    {
        List<PresetCardVm> pool = VisiblePresets.Count > 0 ? [.. VisiblePresets] : [];
        if (pool.Count == 0) return;
        PresetCardVm pick = pool[_rng.Next(pool.Count)];
        await ActivateCardAsync(pick);
    }

    public async Task FireHotkeyIndexAsync(int index)
    {
        if (index >= 0 && index < VisiblePresets.Count)
        {
            await ActivateCardAsync(VisiblePresets[index]);
        }
    }
}
