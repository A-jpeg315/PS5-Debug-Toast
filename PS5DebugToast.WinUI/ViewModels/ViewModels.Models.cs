using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using PS5DebugToast.WinUI.Converters;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI.ViewModels;

public enum ConsoleConnectionState
{
    NoHost,
    Probing,
    DaemonActive,
    ElfLoaderReady,
    GenericListener,
    BridgeOnly,
    Offline,
    Error
}

public enum DaemonBadgeState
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

public enum ToasterState
{
    Sleeping,
    Cooking,
    Popped,
    Burnt
}

public sealed partial class CategoryFilterVm : ObservableObject
{
    public string Name { get; }
    public string Glyph { get; }
    public string AccentHex { get; }
    public Brush AccentBrush { get; }

    [ObservableProperty]
    public partial int Count { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public string DisplayLabel => $"{Name} ({Count})";

    public CategoryFilterVm(string name, int count, bool isSelected)
    {
        Name = name;
        Glyph = PresetCatalog.CategoryGlyph(name);
        AccentHex = PresetCatalog.CategoryColorHex(name);
        AccentBrush = ColorHexHelper.BrushFromHex(AccentHex);
        Count = count;
        IsSelected = isSelected;
    }

    partial void OnCountChanged(int value) => OnPropertyChanged(nameof(DisplayLabel));
}

public sealed partial class PresetCardVm : ObservableObject
{
    public PresetItem Item { get; }
    public string Title => Item.Title;
    public string Subtitle => Item.Subtitle;
    public string Category => Item.Category;
    public string IconKey => Item.IconKey;
    public string IconUri => Item.IconUri;
    public bool IsCustom => Item.IsCustom;
    public string Glyph { get; }
    public Brush AccentBrush { get; }
    public Brush AccentBgBrush { get; }

    [ObservableProperty]
    public partial bool IsFavorite { get; set; }

    [ObservableProperty]
    public partial string HotkeyLabel { get; set; } = string.Empty;

    public bool HasHotkey => !string.IsNullOrEmpty(HotkeyLabel);
    public string FavoriteGlyph => IsFavorite ? "\uE735" : "\uE734";

    public PresetCardVm(PresetItem item, bool isFavorite)
    {
        Item = item;
        Ps5IconOption opt = PresetCatalog.FindIconByKey(item.IconKey);
        string hex = item.IconKey != "default" ? opt.AccentHex : PresetCatalog.CategoryColorHex(item.Category);
        Glyph = item.IconKey != "default" ? opt.Glyph : PresetCatalog.CategoryGlyph(item.Category);
        AccentBrush = ColorHexHelper.BrushFromHex(hex);
        AccentBgBrush = ColorHexHelper.SubtleTintFromHex(hex, 0x2A);
        IsFavorite = isFavorite;
    }

    partial void OnIsFavoriteChanged(bool value) => OnPropertyChanged(nameof(FavoriteGlyph));
    partial void OnHotkeyLabelChanged(string value) => OnPropertyChanged(nameof(HasHotkey));
}

public sealed class IconTileVm
{
    public Ps5IconOption Option { get; }
    public string Key => Option.Key;
    public string ShortLabel => Option.ShortLabel;
    public string Label => Option.Label;
    public string Uri => Option.Uri;
    public string Glyph => Option.Glyph;
    public Brush AccentBrush { get; }
    public Brush AccentBgBrush { get; }

    public IconTileVm(Ps5IconOption option)
    {
        Option = option;
        AccentBrush = ColorHexHelper.BrushFromHex(option.AccentHex);
        AccentBgBrush = ColorHexHelper.SubtleTintFromHex(option.AccentHex, 0x28);
    }
}

public sealed partial class SequenceStepVm : ObservableObject
{
    public int Index { get; set; }
    public int DisplayIndex => Index + 1;
    public SequenceStep Step { get; }
    public string Title => Step.Title;
    public string Subtitle => Step.Subtitle;
    public string Glyph { get; }
    public Brush AccentBrush { get; }
    public string DelayBadge => Step.DelaySecondsOverride > 0
        ? $"{Step.DelaySecondsOverride:0.0}s"
        : "default";

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    public Brush RowBackground => IsActive
        ? (Brush)Microsoft.UI.Xaml.Application.Current.Resources["BrandAccentSubtleBrush"]
        : (Brush)Microsoft.UI.Xaml.Application.Current.Resources["DeskSurfaceAltBrush"];

    public Brush RowBorder => IsActive
        ? (Brush)Microsoft.UI.Xaml.Application.Current.Resources["BrandAccentStrokeBrush"]
        : (Brush)Microsoft.UI.Xaml.Application.Current.Resources["DeskStrokeBrush"];

    partial void OnIsActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(RowBackground));
        OnPropertyChanged(nameof(RowBorder));
    }

    public SequenceStepVm(int index, SequenceStep step)
    {
        Index = index;
        Step = step;
        Ps5IconOption opt = PresetCatalog.FindIconByKey(step.IconKey);
        Glyph = opt.Glyph;
        AccentBrush = ColorHexHelper.BrushFromHex(opt.AccentHex);
    }
}

public sealed class ServiceProbeVm
{
    public string Label { get; }
    public string PortText { get; }
    public bool Online { get; }
    public string StatusText { get; }
    public string Detail { get; }
    public string StateGlyph => Online ? "\uE73E" : "\uE711";
    public Brush StateBrush => Online
        ? ColorHexHelper.BrushFromHex("#22C55E")
        : ColorHexHelper.BrushFromHex("#708096");

    public ServiceProbeVm(ServiceProbeResult r)
    {
        Label = r.Label;
        PortText = r.PortText;
        Online = r.Online;
        StatusText = r.StatusText;
        Detail = r.Detail;
    }
}

public sealed class DiscoveredConsoleVm
{
    public DiscoveredConsole Console { get; }
    public string Title => Console.DisplayText;
    public string Host => Console.Host;
    public string Firmware => string.IsNullOrEmpty(Console.SystemVersion) ? "FW ?" : $"FW {Console.SystemVersion}";
    public string ServicesSummary => Console.ServicesSummary;
    public bool HasDirectService => Console.DaemonOnline || Console.Elf9021Open || Console.Elf9020Open || Console.Notify6969Open;

    public DiscoveredConsoleVm(DiscoveredConsole console)
    {
        Console = console;
    }
}

public sealed class HistoryItemVm
{
    public SendHistoryEntry Entry { get; }
    public string Title => Entry.Title;
    public string Subtitle => Entry.Subtitle;
    public string Meta => $"{Entry.Timestamp} · {Entry.Transport} · {Entry.LatencyMs} ms{(Entry.IsInteractive ? " · Button" : "")}";
    public bool Ok => Entry.Ok;
    public string StatusGlyph => Entry.Ok ? "\uE73E" : "\uEA39";

    public HistoryItemVm(SendHistoryEntry entry)
    {
        Entry = entry;
    }
}

public sealed class TransportOptionVm
{
    public string Key { get; }
    public string Title { get; }
    public string Summary { get; }
    public string Glyph { get; }

    public TransportOptionVm(string key, string title, string summary, string glyph)
    {
        Key = key;
        Title = title;
        Summary = summary;
        Glyph = glyph;
    }

    public override string ToString() => Title;
}
