using Avalonia;
using PS5DebugToast.Core;

namespace PS5DebugToast.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            string cmd = args[0].ToLowerInvariant();
            if (cmd is "--help" or "-h")
            {
                Console.WriteLine("""
                    PS5 Debug Toast Desktop V1.0.1 — Cross-Platform Avalonia GUI

                    Usage:
                      ps5debugtoast-desktop              Launch GUI
                      ps5debugtoast-desktop --check      Verify core guards, sidecar ELFs & catalogs
                      ps5debugtoast-desktop --smoke-ui        Open window, cycle all 5 tabs & exit (CI/sandbox check)
                      ps5debugtoast-desktop --dump-ui <dir>   Render offline demo screenshots of all 5 tabs & exit
                      ps5debugtoast-desktop --version         Print version
                      ps5debugtoast-desktop --help            Show this help
                    """);
                return 0;
            }
            if (cmd is "--version" or "-v")
            {
                Console.WriteLine("ps5debugtoast-desktop 1.0.1 (ps5_toastd 1.0.1)");
                return 0;
            }
            if (cmd == "--check")
            {
                return CoreSelfCheck.Run(Console.WriteLine);
            }
        }

        var filteredList = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--smoke-ui", StringComparison.OrdinalIgnoreCase))
            {
                App.SmokeUiMode = true;
                App.SmokeUiExitCode = 1;
            }
            else if (string.Equals(args[i], "--dump-ui", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                App.DumpUiDirectory = args[++i];
                App.SmokeUiExitCode = 1;
            }
            else
            {
                filteredList.Add(args[i]);
            }
        }

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(filteredList.ToArray());
            return (App.SmokeUiMode || !string.IsNullOrEmpty(App.DumpUiDirectory)) ? App.SmokeUiExitCode : 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL: PS5 Debug Toast Desktop failed to start: {ex}");
            try
            {
                string logPath = Path.Combine(Path.GetTempPath(), "PS5DebugToast_Desktop_crash.log");
                File.WriteAllText(logPath, $"{DateTime.Now:O}\n{ex}\n");
            }
            catch { }
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .With(new X11PlatformOptions
            {
                RenderingMode = [X11RenderingMode.Glx, X11RenderingMode.Egl, X11RenderingMode.Software],
                EnableMultiTouch = false,
                WmClass = "ps5debugtoast"
            })
            .LogToTrace();
}
