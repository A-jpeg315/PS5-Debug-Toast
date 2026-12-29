using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PS5DebugToast.Desktop.ViewModels;

namespace PS5DebugToast.Desktop.Views;

public sealed partial class PresetDeckView : UserControl
{
    public PresetDeckView() => InitializeComponent();

    private async void ImportBtn_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm) return;
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider == null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Custom Presets JSON",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            vm.ImportPresetsFromFile(path);
        }
    }

    private async void ExportBtn_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm) return;
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider == null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export Custom Presets JSON",
            SuggestedFileName = "ps5_custom_presets",
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            vm.ExportPresetsToFile(path);
        }
    }
}
