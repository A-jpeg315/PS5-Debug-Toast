using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using PS5DebugToast.Core;
using PS5DebugToast.Desktop.ViewModels;
using PS5DebugToast.Desktop.Views;

namespace PS5DebugToast.Desktop;

public sealed partial class App : Application
{
    internal static bool SmokeUiMode { get; set; }
    internal static string? DumpUiDirectory { get; set; }
    internal static int SmokeUiExitCode { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            bool isDump = !string.IsNullOrEmpty(DumpUiDirectory);
            AppSettings settings = isDump
                ? new AppSettings
                {
                    SelectedConsoleHost = "192.0.2.10",
                    SelectedConsoleName = "PS5-Demo",
                    TransportMode = "auto",
                    ElfLoaderPort = 9021,
                    TcpNotifyPort = 6969,
                    ClickToSend = true
                }
                : SettingsStore.LoadSettings();

            var vm = new DesktopMainViewModel(settings);
            ApplyTheme(settings.ThemeMode);
            vm.ThemeChanged += ApplyTheme;
            if (isDump)
            {
                vm.ApplyDemoStateForDumpUi();
            }

            var mainWindow = new MainWindow(vm);
            desktop.MainWindow = mainWindow;

            if (isDump)
            {
                string outDir = DumpUiDirectory!;
                mainWindow.Opened += async (_, _) =>
                {
                    try
                    {
                        Directory.CreateDirectory(outDir);
                        (int Tab, string File)[] captures =
                        [
                            (0, "linux_01_preset_deck.png"),
                            (1, "linux_02_toast_studio.png"),
                            (2, "linux_03_sequence_director.png"),
                            (3, "linux_04_console_hub.png"),
                            (4, "linux_05_settings.png")
                        ];

                        foreach ((int tab, string file) in captures)
                        {
                            int t = tab;
                            await Dispatcher.UIThread.InvokeAsync(() =>
                            {
                                vm.ActiveTabIndex = t;
                                mainWindow.UpdateLayout();
                            }, DispatcherPriority.Render);
                            await Task.Delay(250);
                            await Dispatcher.UIThread.InvokeAsync(() =>
                            {
                                mainWindow.UpdateLayout();
                                var size = new PixelSize(1920, 1230);
                                var dpi = new Vector(144, 144);
                                using var rtb = new RenderTargetBitmap(size, dpi);
                                rtb.Render(mainWindow);
                                string fullPath = Path.Combine(outDir, file);
                                rtb.Save(fullPath);
                                Console.WriteLine($"OK: saved {fullPath} ({new FileInfo(fullPath).Length} B)");
                            }, DispatcherPriority.Render);
                        }

                        SmokeUiExitCode = 0;
                        await Dispatcher.UIThread.InvokeAsync(() => desktop.Shutdown(0));
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"FAIL: --dump-ui failed: {ex}");
                        SmokeUiExitCode = 1;
                        await Dispatcher.UIThread.InvokeAsync(() => desktop.Shutdown(1));
                    }
                };
            }
            else if (SmokeUiMode)
            {
                mainWindow.Opened += async (_, _) =>
                {
                    try
                    {
                        for (int tab = 0; tab < 5; tab++)
                        {
                            int t = tab;
                            await Dispatcher.UIThread.InvokeAsync(() => vm.ActiveTabIndex = t);
                            await Task.Delay(120);
                        }

                        if (!mainWindow.IsVisible)
                        {
                            throw new InvalidOperationException("MainWindow did not become visible.");
                        }
                        if (vm.VisiblePresets.Count < 56)
                        {
                            throw new InvalidOperationException($"Expected >= 56 presets, got {vm.VisiblePresets.Count}.");
                        }
                        if (vm.IconTiles.Count < 16)
                        {
                            throw new InvalidOperationException($"Expected >= 16 icon tiles, got {vm.IconTiles.Count}.");
                        }
                        if (vm.SequencePresets.Count < 10)
                        {
                            throw new InvalidOperationException($"Expected >= 10 sequence presets, got {vm.SequencePresets.Count}.");
                        }
                        if (AppLocalization.SupportedLanguages.Length != 9)
                        {
                            throw new InvalidOperationException($"Expected 9 languages, got {AppLocalization.SupportedLanguages.Length}.");
                        }
                        PayloadFileInfo? daemon = PayloadLocator.TryLoadDaemonElf();
                        if (daemon == null)
                        {
                            throw new InvalidOperationException("Sidecar ps5_toastd.elf could not be located.");
                        }

                        vm.PersistSettings();
                        Console.WriteLine(
                            $"OK: Avalonia GUI smoke test passed (5 tabs cycled, presets={vm.VisiblePresets.Count}, icons={vm.IconTiles.Count}, sequences={vm.SequencePresets.Count}, languages={AppLocalization.SupportedLanguages.Length}, daemon={daemon.SizeBytes}B)");
                        SmokeUiExitCode = 0;
                        await Dispatcher.UIThread.InvokeAsync(() => desktop.Shutdown(0));
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"FAIL: Avalonia GUI smoke test failed: {ex.Message}");
                        SmokeUiExitCode = 1;
                        await Dispatcher.UIThread.InvokeAsync(() => desktop.Shutdown(1));
                    }
                };
            }
            else
            {
                mainWindow.Opened += async (_, _) =>
                {
                    if (settings.AutoProbeOnStartup)
                    {
                        await vm.ProbeAsync();
                    }
                    else
                    {
                        vm.ApplyIdleNoProbeState();
                    }
                };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void ApplyTheme(string? mode)
    {
        RequestedThemeVariant = (mode ?? "dark").ToLowerInvariant() switch
        {
            "light" => ThemeVariant.Light,
            "system" => ThemeVariant.Default,
            _ => ThemeVariant.Dark
        };
    }
}
