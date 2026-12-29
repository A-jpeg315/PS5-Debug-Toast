using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PS5DebugToast.Core;
using PS5DebugToast.Desktop.ViewModels;
using PS5DebugToast.Desktop.Views;

namespace PS5DebugToast.Desktop;

public sealed partial class App : Application
{
    internal static bool SmokeUiMode { get; set; }
    internal static int SmokeUiExitCode { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            AppSettings settings = SettingsStore.LoadSettings();
            var vm = new DesktopMainViewModel(settings);
            var mainWindow = new MainWindow(vm);
            desktop.MainWindow = mainWindow;

            if (SmokeUiMode)
            {
                mainWindow.Opened += async (_, _) =>
                {
                    try
                    {
                        for (int tab = 0; tab < 4; tab++)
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
                        PayloadFileInfo? daemon = PayloadLocator.TryLoadDaemonElf();
                        if (daemon == null)
                        {
                            throw new InvalidOperationException("Sidecar ps5_toastd.elf could not be located.");
                        }

                        vm.PersistSettings();
                        Console.WriteLine(
                            $"OK: Avalonia GUI smoke test passed (4 tabs cycled, presets={vm.VisiblePresets.Count}, icons={vm.IconTiles.Count}, sequences={vm.SequencePresets.Count}, daemon={daemon.SizeBytes}B)");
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
        }
        base.OnFrameworkInitializationCompleted();
    }
}
