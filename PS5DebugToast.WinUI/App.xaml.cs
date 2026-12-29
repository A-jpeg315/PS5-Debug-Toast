using Microsoft.UI.Xaml;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI;

public partial class App : Application
{
    public static MainWindow? CurrentMainWindow { get; private set; }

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
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppSettings settings = SettingsStore.LoadSettings();
        CurrentMainWindow = new MainWindow(settings);
        CurrentMainWindow.Activate();
    }
}
