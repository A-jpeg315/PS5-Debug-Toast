using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.WinUI.ViewModels;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace PS5DebugToast.WinUI.Views;

public sealed partial class ConsoleHubPage : UserControl
{
    public MainViewModel MainVm { get; private set; } = null!;
    public ConsoleHubViewModel ViewModel { get; private set; } = null!;
    private Window? _hostWindow;

    public ConsoleHubPage()
    {
        InitializeComponent();
    }

    public void Initialize(MainViewModel mainVm, ConsoleHubViewModel hubVm, Window hostWindow)
    {
        MainVm = mainVm;
        ViewModel = hubVm;
        _hostWindow = hostWindow;
        Bindings.Update();
    }

    public bool InvertBool(bool value) => !value;

    private void UseConsole_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is DiscoveredConsoleVm item)
        {
            ViewModel.UseDiscoveredConsole(item);
        }
    }

    private async void ExportElf_Click(object sender, RoutedEventArgs e)
    {
        if (_hostWindow == null) return;
        var picker = new FileSavePicker { SuggestedFileName = "ps5_toastd" };
        picker.FileTypeChoices.Add("PS5 ELF Payload", [".elf"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_hostWindow));
        StorageFile? file = await picker.PickSaveFileAsync();
        if (file != null)
        {
            ViewModel.ExportElf(file.Path);
        }
    }

    private async void ExportC_Click(object sender, RoutedEventArgs e)
    {
        if (_hostWindow == null) return;
        var picker = new FileSavePicker { SuggestedFileName = "ps5_toastd" };
        picker.FileTypeChoices.Add("C Source", [".c"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_hostWindow));
        StorageFile? file = await picker.PickSaveFileAsync();
        if (file != null)
        {
            ViewModel.ExportCSource(file.Path);
        }
    }

    private async void ExportJs_Click(object sender, RoutedEventArgs e)
    {
        if (_hostWindow == null) return;
        var picker = new FileSavePicker { SuggestedFileName = "customPSNotify_plus" };
        picker.FileTypeChoices.Add("JavaScript", [".js"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_hostWindow));
        StorageFile? file = await picker.PickSaveFileAsync();
        if (file != null)
        {
            ViewModel.ExportJsListener(file.Path);
        }
    }
}
