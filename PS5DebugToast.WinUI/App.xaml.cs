using Microsoft.UI.Xaml;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI;

public partial class App : Application
{
    public static MainWindow? CurrentMainWindow { get; internal set; }
    internal static bool SmokeUiMode { get; set; }
    internal static int SmokeUiExitCode { get; set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            try
            {
                string log = Path.Combine(Path.GetTempPath(), "PS5DebugToast_WinUI_crash.log");
                File.WriteAllText(log, $"{DateTime.Now:O}\n{e.Message}\n{e.Exception}\n");
            }
            catch { }

            if (SmokeUiMode)
            {
                Console.Error.WriteLine($"FAIL: WinUI unhandled exception during smoke test: {e.Message}\n{e.Exception}");
                SmokeUiExitCode = 1;
                Exit();
            }
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppSettings settings = SmokeUiMode
            ? new AppSettings
            {
                SelectedConsoleHost = "192.0.2.10",
                SelectedConsoleName = "PS5-Smoke",
                TransportMode = "auto",
                ElfLoaderPort = 9021,
                TcpNotifyPort = 6969,
                ClickToSend = true
            }
            : SettingsStore.LoadSettings();

        CurrentMainWindow = new MainWindow(settings, SmokeUiMode);
        CurrentMainWindow.Activate();
    }
}
