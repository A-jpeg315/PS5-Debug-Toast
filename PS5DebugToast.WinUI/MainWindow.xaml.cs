using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using PS5DebugToast.Core;
using PS5DebugToast.WinUI.ViewModels;
using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace PS5DebugToast.WinUI;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }
    private bool _isHandlingHostSelection;

    public MainWindow(AppSettings settings, bool isSmokeUi = false)
    {
        ViewModel = new MainViewModel(settings, DispatcherQueue);
        InitializeComponent();

        // Bind view models to pages
        PresetPage.Initialize(ViewModel.PresetDeck);
        StudioPage.Initialize(ViewModel.Studio);
        SequencePage.Initialize(ViewModel.Sequences);
        HubPage.Initialize(ViewModel, ViewModel.Hub, this);
        SettingsPage.Initialize(ViewModel.SettingsVm);

        // Extend title bar while preserving Snap Layouts
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ConfigureAppWindow();

        // Apply saved theme & focus accessibility preferences immediately
        ApplyThemeMode(ViewModel.Settings.ThemeMode);
        ApplyHighContrastFocus(ViewModel.Settings.HighContrastFocus);
        ViewModel.ThemeChanged += ApplyThemeMode;
        ViewModel.HighContrastFocusChanged += ApplyHighContrastFocus;

        ViewModel.NavigationRequested += SelectNavIndex;
        NavView.SelectedItem = NavView.MenuItems[0];

        if (isSmokeUi)
        {
            RootGrid.Loaded += async (_, _) =>
            {
                try
                {
                    for (int i = 0; i < 5; i++)
                    {
                        SelectNavIndex(i);
                        await Task.Delay(80);
                    }

                    PayloadFileInfo? daemon = PayloadLocator.TryLoadDaemonElf();
                    if (daemon == null)
                    {
                        throw new InvalidOperationException("Sidecar ps5_toastd.elf could not be located.");
                    }

                    Console.WriteLine($"OK: WinUI smoke test passed (5 tabs, daemon={daemon.SizeBytes}B)");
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
            // Respect AutoProbeOnStartup setting
            RootGrid.Loaded += async (_, _) =>
            {
                if (ViewModel.Settings.AutoProbeOnStartup)
                {
                    await ViewModel.ProbeAsync();
                }
                else
                {
                    ViewModel.ApplyIdleNoProbeState();
                }
            };
        }

        Closed += (_, _) =>
        {
            ViewModel.NavigationRequested -= SelectNavIndex;
            ViewModel.ThemeChanged -= ApplyThemeMode;
            ViewModel.HighContrastFocusChanged -= ApplyHighContrastFocus;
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

    private void ApplyThemeMode(string mode)
    {
        ElementTheme theme = (mode ?? "dark").ToLowerInvariant() switch
        {
            "light" => ElementTheme.Light,
            "system" => ElementTheme.Default,
            _ => ElementTheme.Dark
        };
        RootGrid.RequestedTheme = theme;

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            IntPtr hWnd = WindowNative.GetWindowHandle(this);
            Microsoft.UI.WindowId windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
            AppWindow appWindow = AppWindow.GetFromWindowId(windowId);
            AppWindowTitleBar tb = appWindow.TitleBar;
            bool isLight = theme == ElementTheme.Light ||
                           (theme == ElementTheme.Default && RootGrid.ActualTheme == ElementTheme.Light);
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            tb.ButtonForegroundColor = isLight ? Colors.Black : Colors.White;
            tb.ButtonHoverForegroundColor = isLight ? Colors.Black : Colors.White;
            tb.ButtonHoverBackgroundColor = isLight
                ? Color.FromArgb(0x18, 0x00, 0x00, 0x00)
                : Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF);
        }
    }

    private void ApplyHighContrastFocus(bool enabled)
    {
        Application.Current.FocusVisualKind = enabled
            ? FocusVisualKind.HighVisibility
            : FocusVisualKind.Reveal;
    }

    private void SelectNavIndex(int index)
    {
        int clamped = Math.Clamp(index, 0, 4);
        if (clamped < NavView.MenuItems.Count)
        {
            NavView.SelectedItem = NavView.MenuItems[clamped];
        }
        else if (NavView.FooterMenuItems.Count > 0)
        {
            NavView.SelectedItem = NavView.FooterMenuItems[0];
        }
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
        SettingsPage.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HeaderConsoleBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ViewModel.CommitHostAndProbe(HeaderConsoleBox.Text, forceProbe: true);
        }
    }

    private void HeaderConsoleBox_TextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        ViewModel.CommitHostAndProbe(args.Text, forceProbe: true);
    }

    private void HeaderConsoleBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isHandlingHostSelection) return;
        if (HeaderConsoleBox.SelectedItem is SavedConsoleEntry entry && !string.IsNullOrWhiteSpace(entry.Host))
        {
            _isHandlingHostSelection = true;
            try
            {
                ViewModel.SelectedConsoleName = entry.Name;
                ViewModel.CommitHostAndProbe(entry.Host, forceProbe: true);
            }
            finally
            {
                _isHandlingHostSelection = false;
            }
        }
    }

    private void HeaderConsoleBox_LostFocus(object sender, RoutedEventArgs e)
    {
        ViewModel.CommitHostAndProbe(HeaderConsoleBox.Text, forceProbe: false);
    }

    private void HeaderStatusBtn_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.RequestNavigate(3);
    }

    private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        CopyDiagnosticsToClipboard();
    }

    public void CopyDiagnosticsToClipboard()
    {
        try
        {
            string report = ViewModel.BuildDiagnosticReport();
            var pkg = new DataPackage();
            pkg.SetText(report);
            Clipboard.SetContent(pkg);
            Clipboard.Flush();
            ViewModel.ShowBanner("Diagnostics copied", "Copied connection state, service matrix, and recent activity log to clipboard.", InfoBarSeverity.Informational);
        }
        catch (Exception ex)
        {
            ViewModel.ShowBanner("Copy failed", ex.Message, InfoBarSeverity.Warning);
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

    private void ToggleLog_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.ToggleLog();
        args.Handled = true;
    }

    private void SwitchTab_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        int idx = sender.Key switch
        {
            VirtualKey.Number1 => 0,
            VirtualKey.Number2 => 1,
            VirtualKey.Number3 => 2,
            VirtualKey.Number4 => 3,
            VirtualKey.Number5 => 4,
            _ => -1
        };
        if (idx >= 0)
        {
            SelectNavIndex(idx);
            args.Handled = true;
        }
    }

    public Visibility GetLogVisibility(bool isOpen) =>
        isOpen ? Visibility.Visible : Visibility.Collapsed;

    public Visibility GetInvertedVisibility(bool flag) =>
        flag ? Visibility.Collapsed : Visibility.Visible;

    public bool InvertBool(bool value) => !value;

    public Brush GetStatusDotBrush(ConsoleConnectionState state) => state switch
    {
        ConsoleConnectionState.DaemonActive => (Brush)Application.Current.Resources["StatusOkBrush"],
        ConsoleConnectionState.ElfLoaderReady => (Brush)Application.Current.Resources["BrandAccentHoverBrush"],
        ConsoleConnectionState.GenericListener => (Brush)Application.Current.Resources["StatusWarnBrush"],
        ConsoleConnectionState.BridgeOnly => (Brush)Application.Current.Resources["StatusWarnBrush"],
        ConsoleConnectionState.Error => (Brush)Application.Current.Resources["StatusErrBrush"],
        ConsoleConnectionState.Probing => (Brush)Application.Current.Resources["BrandAccentHoverBrush"],
        _ => (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"]
    };

    public Brush GetStatusTextBrush(ConsoleConnectionState state) => state switch
    {
        ConsoleConnectionState.DaemonActive => (Brush)Application.Current.Resources["StatusOkBrush"],
        ConsoleConnectionState.ElfLoaderReady => (Brush)Application.Current.Resources["BrandAccentTextBrush"],
        ConsoleConnectionState.GenericListener => (Brush)Application.Current.Resources["StatusWarnBrush"],
        ConsoleConnectionState.BridgeOnly => (Brush)Application.Current.Resources["StatusWarnBrush"],
        ConsoleConnectionState.Error => (Brush)Application.Current.Resources["StatusErrBrush"],
        _ => (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"]
    };

    public Brush GetStatusPillBackground(ConsoleConnectionState state) => state switch
    {
        ConsoleConnectionState.DaemonActive => (Brush)Application.Current.Resources["StatusOkBgBrush"],
        ConsoleConnectionState.ElfLoaderReady => (Brush)Application.Current.Resources["BrandAccentSubtleBrush"],
        ConsoleConnectionState.GenericListener => (Brush)Application.Current.Resources["StatusWarnBgBrush"],
        ConsoleConnectionState.BridgeOnly => (Brush)Application.Current.Resources["StatusWarnBgBrush"],
        ConsoleConnectionState.Error => (Brush)Application.Current.Resources["StatusErrBgBrush"],
        _ => (Brush)Application.Current.Resources["DeskSurfaceBrush"]
    };

    public Brush GetStatusPillBorder(ConsoleConnectionState state) => state switch
    {
        ConsoleConnectionState.DaemonActive => Converters.ColorHexHelper.BrushFromHex("#8022C55E"),
        ConsoleConnectionState.ElfLoaderReady => (Brush)Application.Current.Resources["BrandAccentStrokeBrush"],
        ConsoleConnectionState.GenericListener => Converters.ColorHexHelper.BrushFromHex("#80F59E0B"),
        ConsoleConnectionState.BridgeOnly => Converters.ColorHexHelper.BrushFromHex("#80F59E0B"),
        ConsoleConnectionState.Error => Converters.ColorHexHelper.BrushFromHex("#80EF4444"),
        _ => (Brush)Application.Current.Resources["DeskStrokeBrush"]
    };
}
