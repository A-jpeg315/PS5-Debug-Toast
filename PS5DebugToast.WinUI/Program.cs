using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI;

public static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            string cmd = args[0].ToLowerInvariant();
            if (cmd is "--check" or "--help" or "-h")
            {
                AttachConsole(-1);
                using var writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
                if (cmd == "--check")
                {
                    return CoreSelfCheck.Run(writer.WriteLine);
                }
                writer.WriteLine("PS5 Debug Toast V1.0.1 — WinUI 3 Command Desk");
                writer.WriteLine("Usage:");
                writer.WriteLine("  PS5DebugToast.exe                  Launch GUI");
                writer.WriteLine("  PS5DebugToast.exe --check          Verify core guards, sidecar ELFs & catalogs");
                writer.WriteLine("  PS5DebugToast.exe --smoke-ui       Launch window, cycle all 4 tabs & exit");
                writer.WriteLine("  PS5DebugToast.exe --help           Show this help");
                writer.WriteLine("For scripting/OBS/Stream Deck CLI commands (--send, --deploy-daemon, --discover, ...), use cli\\ps5debugtoast.exe.");
                return 0;
            }
            if (cmd == "--smoke-ui")
            {
                AttachConsole(-1);
                App.SmokeUiMode = true;
                App.SmokeUiExitCode = 1;
            }
        }

        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(p =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new App();
            });
            return App.SmokeUiMode ? App.SmokeUiExitCode : 0;
        }
        catch (Exception ex)
        {
            string logPath = Path.Combine(Path.GetTempPath(), "PS5DebugToast_WinUI_crash.log");
            try
            {
                File.WriteAllText(logPath, $"{DateTime.Now:O}\n{ex}\n");
            }
            catch { }

            if (App.SmokeUiMode)
            {
                Console.Error.WriteLine($"FAIL: WinUI smoke test crashed: {ex}");
            }
            else
            {
                try
                {
                    _ = MessageBoxW(
                        IntPtr.Zero,
                        $"PS5 Debug Toast failed to start:\n\n{ex.Message}\n\nDetails written to:\n{logPath}",
                        "PS5 Debug Toast",
                        0x10 /* MB_ICONERROR */);
                }
                catch { }
            }
            return 1;
        }
    }
}
