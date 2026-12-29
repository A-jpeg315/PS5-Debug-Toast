using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using PS5DebugToast.Core;
using PS5DebugToast.WinUI.ViewModels;
using System.Runtime.InteropServices;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace PS5DebugToast.WinUI;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }

    public MainWindow(AppSettings settings, bool isSmokeUi = false)
    {
        ViewModel = new MainViewModel(settings, DispatcherQueue);
        InitializeComponent();

        // Bind view models to pages
        PresetPage.Initialize(ViewModel.PresetDeck);
        StudioPage.Initialize(ViewModel.Studio);
        SequencePage.Initialize(ViewModel.Sequences);
        HubPage.Initialize(ViewModel, ViewModel.Hub, this);

        // Extend title bar while preserving Snap Layouts
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ConfigureAppWindow();

        ViewModel.NavigationRequested += SelectNavIndex;
        NavView.SelectedItem = NavView.MenuItems[0];

        if (isSmokeUi)
        {
            RootGrid.Loaded += async (_, _) =>
            {
                try
                {
                    for (int i = 0; i < 4; i++)
                    {
                        SelectNavIndex(i);
                        await Task.Delay(80);
                    }

                    PayloadFileInfo? daemon = PayloadLocator.TryLoadDaemonElf();
                    if (daemon == null)
                    {
                        throw new InvalidOperationException("Sidecar ps5_toastd.elf could not be located.");
                    }

                    Console.WriteLine($"OK: WinUI smoke test passed (4 tabs, daemon={daemon.SizeBytes}B)");
                    App.SmokeUiExitCode = 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"FAIL: WinUI smoke test failed: {ex}");
                    App.SmokeUiExitCode = 1;
                }
                finally
                {
                    await Task.Delay(120);
                    DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                    {
                        try { SystemBackdrop = null; } catch { }
                        Close();
                    });
                }
            };
        }
        else
        {
            // Initial non-blocking probe
            RootGrid.Loaded += async (_, _) => await ViewModel.ProbeAsync();
        }

        Closed += (_, _) =>
        {
            ViewModel.NavigationRequested -= SelectNavIndex;
            try { SystemBackdrop = null; } catch { }
            ViewModel.Sequences.Dispose();
            if (!isSmokeUi)
            {
                SettingsStore.SaveSettings(ViewModel.Settings);
            }
            App.CurrentMainWindow = null;
            try { Console.Out.Flush(); Console.Error.Flush(); } catch { }
            Environment.Exit(isSmokeUi ? App.SmokeUiExitCode : 0);
        };
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    private void ConfigureAppWindow()
    {
        IntPtr hWnd = WindowNative.GetWindowHandle(this);
        Microsoft.UI.WindowId windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(windowId);
        appWindow.Closing += (_, _) => { try { SystemBackdrop = null; } catch { } };

        uint dpi = GetDpiForWindow(hWnd);
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;

        string icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        if (File.Exists(icoPath))
        {
            try { appWindow.SetIcon(icoPath); } catch { }
        }

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)Math.Round(1020 * scale);
            presenter.PreferredMinimumHeight = (int)Math.Round(660 * scale);
        }

        // AppWindow.MoveAndResize uses physical pixels — scale from logical epx!
        DisplayArea displayArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
        int desiredW = (int)Math.Round(1320 * scale);
        int desiredH = (int)Math.Round(840 * scale);
        int maxW = Math.Max(400, displayArea.WorkArea.Width - (int)Math.Round(48 * scale));
        int maxH = Math.Max(300, displayArea.WorkArea.Height - (int)Math.Round(48 * scale));
        int w = Math.Min(desiredW, maxW);
        int h = Math.Min(desiredH, maxH);
        int x = displayArea.WorkArea.X + (displayArea.WorkArea.Width - w) / 2;
        int y = displayArea.WorkArea.Y + (displayArea.WorkArea.Height - h) / 2;
        appWindow.MoveAndResize(new RectInt32(x, y, w, h));

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            AppWindowTitleBar tb = appWindow.TitleBar;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            tb.ButtonForegroundColor = Colors.White;
            tb.ButtonHoverForegroundColor = Colors.White;
            tb.ButtonHoverBackgroundColor = Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF);
        }
    }

    private void SelectNavIndex(int index)
    {
        int clamped = Math.Clamp(index, 0, NavView.MenuItems.Count - 1);
        NavView.SelectedItem = NavView.MenuItems[clamped];
        ShowPage(clamped);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag && int.TryParse(tag, out int idx))
        {
            ShowPage(idx);
        }
    }

    private void ShowPage(int index)
    {
        ViewModel.SelectedNavIndex = index;
        PresetPage.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        StudioPage.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        SequencePage.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        HubPage.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void HeaderConsoleBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            await ViewModel.ProbeAsync();
        }
    }

    private async void Hotkey_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        int idx = sender.Key switch
        {
            VirtualKey.F1 => 0,
            VirtualKey.F2 => 1,
            VirtualKey.F3 => 2,
            VirtualKey.F4 => 3,
            VirtualKey.F5 => 4,
            VirtualKey.F6 => 5,
            VirtualKey.F7 => 6,
            VirtualKey.F8 => 7,
            _ => -1
        };
        if (idx >= 0 && ViewModel.SelectedNavIndex == 0)
        {
            args.Handled = true;
            await ViewModel.PresetDeck.FireHotkeyIndexAsync(idx);
        }
    }

    private void Escape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.Sequences.IsRunning)
        {
            ViewModel.Sequences.Stop();
            args.Handled = true;
        }
    }

    public Visibility GetLogVisibility(bool isOpen) =>
        isOpen ? Visibility.Visible : Visibility.Collapsed;

    public Brush GetStatusDotBrush(bool isDaemonOnline, bool isNativeReady, bool isBridgeFallback)
    {
        if (isDaemonOnline) return (Brush)Application.Current.Resources["StatusOkBrush"];
        if (isNativeReady) return (Brush)Application.Current.Resources["BrandAccentHoverBrush"];
        if (isBridgeFallback) return (Brush)Application.Current.Resources["StatusWarnBrush"];
        return (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"];
    }
}
