using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PS5DebugToast.Desktop.ViewModels;

namespace PS5DebugToast.Desktop.Views;

public sealed partial class ConsoleHubView : UserControl
{
    public ConsoleHubView() => InitializeComponent();

    private async void CopyDiagnostics_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm) return;
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.Clipboard == null) return;
        try
        {
            await top.Clipboard.SetTextAsync(vm.BuildDiagnosticReport());
            vm.StatusBannerText = "Diagnostics copied to clipboard.";
        }
        catch (Exception ex)
        {
            vm.StatusBannerText = $"Copy failed: {ex.Message}";
        }
    }

    private async void ExportElf_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm) return;
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider == null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export ps5_toastd.elf",
            SuggestedFileName = "ps5_toastd",
            DefaultExtension = "elf",
            FileTypeChoices = [new FilePickerFileType("PS5 ELF Payload") { Patterns = ["*.elf"] }]
        });
        if (file?.TryGetLocalPath() is { } path) vm.ExportElf(path);
    }

    private async void ExportC_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm) return;
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider == null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export ps5_toastd.c",
            SuggestedFileName = "ps5_toastd",
            DefaultExtension = "c",
            FileTypeChoices = [new FilePickerFileType("C Source") { Patterns = ["*.c"] }]
        });
        if (file?.TryGetLocalPath() is { } path) vm.ExportCSource(path);
    }

    private async void ExportJs_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm) return;
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider == null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export customPSNotify_plus.js",
            SuggestedFileName = "customPSNotify_plus",
            DefaultExtension = "js",
            FileTypeChoices = [new FilePickerFileType("JavaScript") { Patterns = ["*.js"] }]
        });
        if (file?.TryGetLocalPath() is { } path) vm.ExportJsListener(path);
    }
}
