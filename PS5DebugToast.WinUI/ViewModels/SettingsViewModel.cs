using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.Core;
using PS5DebugToast.WinUI.Services;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class ThemeOptionVm : ObservableObject
{
    public string Key { get; }
    [ObservableProperty]
    public partial string Label { get; set; }

    public ThemeOptionVm(string key, string label)
    {
        Key = key;
        Label = label;
    }

    public override string ToString() => Label;
}

public sealed record TextScaleOptionVm(int Percent, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private bool _suppressNotifications;

    public LocService Loc => _main.Loc;
    public LanguageOption[] Languages => AppLocalization.SupportedLanguages;
    public ObservableCollection<ThemeOptionVm> ThemeOptions { get; } = [];
    public TextScaleOptionVm[] TextScaleOptions { get; } =
    [
        new(100, "100%"),
        new(115, "115%"),
        new(130, "130%")
    ];

    [ObservableProperty]
    public partial string SelectedLanguage { get; set; } = "en";

    [ObservableProperty]
    public partial string SelectedThemeMode { get; set; } = "dark";

    [ObservableProperty]
    public partial bool ReduceMotion { get; set; }

    [ObservableProperty]
    public partial int TextScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool HighContrastFocus { get; set; }

    [ObservableProperty]
    public partial bool ShowKeyboardHints { get; set; } = true;

    [ObservableProperty]
    public partial bool AutoProbeOnStartup { get; set; } = true;

    public bool ClickToSend
    {
        get => _main.PresetDeck.ClickToSend;
        set
        {
            if (_main.PresetDeck.ClickToSend != value)
            {
                _main.PresetDeck.ClickToSend = value;
                OnPropertyChanged();
            }
        }
    }

    public bool UseNativeTrophyForPresets
    {
        get => _main.PresetDeck.UseNativeTrophyForPresets;
        set
        {
            if (_main.PresetDeck.UseNativeTrophyForPresets != value)
            {
                _main.PresetDeck.UseNativeTrophyForPresets = value;
                OnPropertyChanged();
            }
        }
    }

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        _suppressNotifications = true;

        SelectedLanguage = AppLocalization.NormalizeLanguage(main.Settings.Language);
        SelectedThemeMode = main.Settings.ThemeMode is "dark" or "light" or "system" ? main.Settings.ThemeMode : "dark";
        ReduceMotion = main.Settings.ReduceMotion;
        TextScalePercent = main.Settings.TextScalePercent is 100 or 115 or 130 ? main.Settings.TextScalePercent : 100;
        HighContrastFocus = main.Settings.HighContrastFocus;
        ShowKeyboardHints = main.Settings.ShowKeyboardHints;
        AutoProbeOnStartup = main.Settings.AutoProbeOnStartup;

        RebuildThemeLabels();
        Loc.LanguageChanged += _ => RebuildThemeLabels();

        main.PresetDeck.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PresetDeckViewModel.ClickToSend))
                OnPropertyChanged(nameof(ClickToSend));
            else if (e.PropertyName == nameof(PresetDeckViewModel.UseNativeTrophyForPresets))
                OnPropertyChanged(nameof(UseNativeTrophyForPresets));
        };

        _suppressNotifications = false;
    }

    private void RebuildThemeLabels()
    {
        if (ThemeOptions.Count == 0)
        {
            ThemeOptions.Add(new ThemeOptionVm("dark", Loc["ThemeDark"]));
            ThemeOptions.Add(new ThemeOptionVm("light", Loc["ThemeLight"]));
            ThemeOptions.Add(new ThemeOptionVm("system", Loc["ThemeSystem"]));
            return;
        }
        ThemeOptions[0].Label = Loc["ThemeDark"];
        ThemeOptions[1].Label = Loc["ThemeLight"];
        ThemeOptions[2].Label = Loc["ThemeSystem"];
    }

    partial void OnSelectedLanguageChanged(string value)
    {
        string norm = AppLocalization.NormalizeLanguage(value);
        if (norm != value)
        {
            SelectedLanguage = norm;
            return;
        }
        _main.Settings.Language = norm;
        Loc.SetLanguage(norm, notifyEvenIfSame: true);
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
            LanguageOption opt = AppLocalization.GetLanguageOption(norm);
            _main.ShowBanner(
                Loc["LanguageChangedBannerTitle"],
                Loc.Format("LanguageChangedBannerMsg", opt.NativeName),
                InfoBarSeverity.Success);
            _main.Log($"Language switched to {opt.EnglishName} ({opt.Code})");
        }
    }

    partial void OnSelectedThemeModeChanged(string value)
    {
        string norm = value is "dark" or "light" or "system" ? value : "dark";
        if (norm != value)
        {
            SelectedThemeMode = norm;
            return;
        }
        _main.Settings.ThemeMode = norm;
        _main.ApplyThemeMode(norm);
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
        }
    }

    partial void OnReduceMotionChanged(bool value)
    {
        _main.Settings.ReduceMotion = value;
        _main.ReduceMotion = value;
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
        }
    }

    partial void OnTextScalePercentChanged(int value)
    {
        int snapped = value >= 123 ? 130 : (value >= 108 ? 115 : 100);
        if (snapped != value)
        {
            TextScalePercent = snapped;
            return;
        }
        _main.Settings.TextScalePercent = snapped;
        _main.ContentFontSize = 14.0 * snapped / 100.0;
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
        }
    }

    partial void OnHighContrastFocusChanged(bool value)
    {
        _main.Settings.HighContrastFocus = value;
        _main.ApplyHighContrastFocus(value);
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
        }
    }

    partial void OnShowKeyboardHintsChanged(bool value)
    {
        _main.Settings.ShowKeyboardHints = value;
        _main.ShowKeyboardHints = value;
        _main.PresetDeck.RebuildVisible();
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
        }
    }

    partial void OnAutoProbeOnStartupChanged(bool value)
    {
        _main.Settings.AutoProbeOnStartup = value;
        if (!_suppressNotifications)
        {
            SettingsStore.SaveSettings(_main.Settings);
        }
    }

    [RelayCommand]
    public void ResetDefaults()
    {
        _suppressNotifications = true;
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
            _suppressNotifications = false;
        }
        SettingsStore.SaveSettings(_main.Settings);
        _main.ShowBanner(
            Loc["SettingsResetBannerTitle"],
            Loc["SettingsResetBannerMsg"],
            InfoBarSeverity.Informational);
        _main.Log("Settings & Accessibility restored to defaults.");
    }
}
