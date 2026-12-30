using CommunityToolkit.Mvvm.ComponentModel;
using PS5DebugToast.Core;

namespace PS5DebugToast.Desktop.Services;

/// <summary>
/// Observable localization bridge for Avalonia compiled bindings.
/// Calling SetLanguage raises PropertyChanged(string.Empty) so all strings update live without restart.
/// </summary>
public sealed partial class DesktopLocService : ObservableObject
{
    public string CurrentLanguage { get; private set; } = "en";

    public event Action<string>? LanguageChanged;

    public string this[string key] => AppLocalization.Get(CurrentLanguage, key);

    public string Format(string key, params object[] args) =>
        AppLocalization.Format(CurrentLanguage, key, args);

    public void SetLanguage(string? code, bool notifyEvenIfSame = false)
    {
        string norm = AppLocalization.NormalizeLanguage(code);
        if (!notifyEvenIfSame && string.Equals(CurrentLanguage, norm, StringComparison.Ordinal))
        {
            return;
        }
        CurrentLanguage = norm;
        OnPropertyChanged(string.Empty);
        LanguageChanged?.Invoke(norm);
    }

    // Navigation
    public string NavPresetDeck => this["NavPresetDeck"];
    public string NavToastStudio => this["NavToastStudio"];
    public string NavSequences => this["NavSequences"];
    public string NavConsoleHub => this["NavConsoleHub"];
    public string NavSettings => this["NavSettings"];

    // Title bar & Footer
    public string ConsoleIpPlaceholder => this["ConsoleIpPlaceholder"];
    public string ProbeTooltip => this["ProbeTooltip"];
    public string ActivityLog => this["ActivityLog"];
    public string CopyDiagnostics => this["CopyDiagnostics"];
    public string Clear => this["Clear"];
    public string Ready => this["Ready"];

    // Preset Deck
    public string PresetDeckHeading => this["PresetDeckHeading"];
    public string FilterPresetsPlaceholder => this["FilterPresetsPlaceholder"];
    public string ClickSends => this["ClickSends"];
    public string ClickEdits => this["ClickEdits"];
    public string NativePs5Ui => this["NativePs5Ui"];
    public string DebugOrbis => this["DebugOrbis"];
    public string Random => this["Random"];
    public string ShowAllPresets => this["ShowAllPresets"];

    // Toast Studio
    public string ToastStudioHeading => this["ToastStudioHeading"];
    public string TitleLabel => this["TitleLabel"];
    public string SubtitleLabel => this["SubtitleLabel"];
    public string InsertLiveToken => this["InsertLiveToken"];
    public string NotificationIcon => this["NotificationIcon"];
    public string DeliveryMode => this["DeliveryMode"];
    public string ModeDebug => this["ModeDebug"];
    public string ModeNativeTrophy => this["ModeNativeTrophy"];
    public string ModeNativeUi => this["ModeNativeUi"];
    public string ModeInteractive => this["ModeInteractive"];
    public string SendToPs5 => this["SendToPs5"];
    public string SavePreset => this["SavePreset"];
    public string UpdatePreset => this["UpdatePreset"];
    public string TrophyQuickFill => this["TrophyQuickFill"];
    public string RecentDeliveries => this["RecentDeliveries"];
    public string RecentDeliveriesEmpty => this["RecentDeliveriesEmpty"];

    // Sequence Director
    public string SequenceHeading => this["SequenceHeading"];
    public string Play => this["Play"];
    public string Stop => this["Stop"];
    public string Loop => this["Loop"];
    public string Once => this["Once"];
    public string StepTimeline => this["StepTimeline"];
    public string AddFromStudio => this["AddFromStudio"];
    public string SequenceScript => this["SequenceScript"];
    public string SaveCopy => this["SaveCopy"];
    public string Delete => this["Delete"];
    public string Test => this["Test"];
    public string SequenceNamePlaceholder => this["SequenceNamePlaceholder"];

    // Console & Daemon
    public string ConsoleHubHeading => this["ConsoleHubHeading"];
    public string SidecarDaemonSection => this["SidecarDaemonSection"];
    public string DeployToPs5 => this["DeployToPs5"];
    public string SaveToPayloadMgr => this["SaveToPayloadMgr"];
    public string Ping => this["Ping"];
    public string BinaryIntegrity => this["BinaryIntegrity"];
    public string ExportElf => this["ExportElf"];
    public string ExportC => this["ExportC"];
    public string ExportJs => this["ExportJs"];
    public string TransportRouting => this["TransportRouting"];
    public string DispatchMode => this["DispatchMode"];
    public string ElfLoaderPort => this["ElfLoaderPort"];
    public string DaemonNotifyPort => this["DaemonNotifyPort"];
    public string OptionalBridge => this["OptionalBridge"];
    public string DiscoveryDiagnostics => this["DiscoveryDiagnostics"];
    public string LanDiscovery => this["LanDiscovery"];
    public string ScanLan => this["ScanLan"];
    public string ServiceHealthMatrix => this["ServiceHealthMatrix"];
    public string ReProbe => this["ReProbe"];
    public string TestOrbis => this["TestOrbis"];
    public string TestTrophy => this["TestTrophy"];
    public string TestInteractive => this["TestInteractive"];

    // Settings & Accessibility
    public string SettingsHeading => this["SettingsHeading"];
    public string LanguageSection => this["LanguageSection"];
    public string DisplayLanguageHeader => this["DisplayLanguageHeader"];
    public string DisplayLanguageDesc => this["DisplayLanguageDesc"];
    public string LanguageCoverageNote => this["LanguageCoverageNote"];
    public string AccessibilitySection => this["AccessibilitySection"];
    public string ThemeHeader => this["ThemeHeader"];
    public string ThemeDesc => this["ThemeDesc"];
    public string ReduceMotionHeader => this["ReduceMotionHeader"];
    public string ReduceMotionDesc => this["ReduceMotionDesc"];
    public string TextScaleHeader => this["TextScaleHeader"];
    public string TextScaleDesc => this["TextScaleDesc"];
    public string HighContrastFocusHeader => this["HighContrastFocusHeader"];
    public string HighContrastFocusDesc => this["HighContrastFocusDesc"];
    public string KeyboardHintsHeader => this["KeyboardHintsHeader"];
    public string KeyboardHintsDesc => this["KeyboardHintsDesc"];
    public string GeneralSection => this["GeneralSection"];
    public string AutoProbeHeader => this["AutoProbeHeader"];
    public string AutoProbeDesc => this["AutoProbeDesc"];
    public string ClickToSendHeader => this["ClickToSendHeader"];
    public string ClickToSendDesc => this["ClickToSendDesc"];
    public string NativePresetsHeader => this["NativePresetsHeader"];
    public string NativePresetsDesc => this["NativePresetsDesc"];
    public string KeyboardShortcutsSection => this["KeyboardShortcutsSection"];
    public string ShortcutFirePresets => this["ShortcutFirePresets"];
    public string ShortcutStopSequence => this["ShortcutStopSequence"];
    public string ShortcutToggleLog => this["ShortcutToggleLog"];
    public string ShortcutSwitchTabs => this["ShortcutSwitchTabs"];
    public string ResetSettingsHeader => this["ResetSettingsHeader"];
    public string ResetSettingsDesc => this["ResetSettingsDesc"];
    public string ResetSettingsBtn => this["ResetSettingsBtn"];
}
