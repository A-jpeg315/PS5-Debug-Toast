using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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

    public bool IsWorking(bool isBusy, bool isProbing) => isBusy || isProbing;

    public Visibility GetWorkingVisibility(bool isBusy, bool isProbing) =>
        (isBusy || isProbing) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility GetIdleVisibility(bool isBusy, bool isProbing) =>
        (isBusy || isProbing) ? Visibility.Collapsed : Visibility.Visible;

    public Brush GetDaemonAccentBrush(DaemonBadgeState state) => state switch
    {
        DaemonBadgeState.Active => (Brush)Application.Current.Resources["StatusOkBrush"],
        DaemonBadgeState.ReadyToDeploy => (Brush)Application.Current.Resources["BrandAccentTextBrush"],
        DaemonBadgeState.Busy => (Brush)Application.Current.Resources["BrandAccentHoverBrush"],
        DaemonBadgeState.GenericListener => (Brush)Application.Current.Resources["StatusWarnBrush"],
        DaemonBadgeState.PushedUnverified => (Brush)Application.Current.Resources["StatusWarnBrush"],
        DaemonBadgeState.Failed => (Brush)Application.Current.Resources["StatusErrBrush"],
        _ => (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
    };

    public Brush GetSummaryBannerBackground(DaemonBadgeState state) => state switch
    {
        DaemonBadgeState.Active => (Brush)Application.Current.Resources["StatusOkBgBrush"],
        DaemonBadgeState.ReadyToDeploy => (Brush)Application.Current.Resources["BrandAccentSubtleBrush"],
        DaemonBadgeState.Busy => (Brush)Application.Current.Resources["BrandAccentSubtleBrush"],
        DaemonBadgeState.GenericListener => (Brush)Application.Current.Resources["StatusWarnBgBrush"],
        DaemonBadgeState.PushedUnverified => (Brush)Application.Current.Resources["StatusWarnBgBrush"],
        DaemonBadgeState.Failed => (Brush)Application.Current.Resources["StatusErrBgBrush"],
        _ => (Brush)Application.Current.Resources["DeskSurfaceBrush"]
    };

    public Brush GetSummaryBannerBorder(DaemonBadgeState state) => state switch
    {
        DaemonBadgeState.Active => Converters.ColorHexHelper.BrushFromHex("#8022C55E"),
        DaemonBadgeState.ReadyToDeploy => (Brush)Application.Current.Resources["BrandAccentStrokeBrush"],
        DaemonBadgeState.Busy => (Brush)Application.Current.Resources["BrandAccentStrokeBrush"],
        DaemonBadgeState.GenericListener => Converters.ColorHexHelper.BrushFromHex("#80F59E0B"),
        DaemonBadgeState.PushedUnverified => Converters.ColorHexHelper.BrushFromHex("#80F59E0B"),
        DaemonBadgeState.Failed => Converters.ColorHexHelper.BrushFromHex("#80EF4444"),
        _ => (Brush)Application.Current.Resources["DeskStrokeBrush"]
    };

    private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is MainWindow mw)
        {
            mw.CopyDiagnosticsToClipboard();
        }
    }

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
