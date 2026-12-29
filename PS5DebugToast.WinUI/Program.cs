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
                writer.WriteLine("PS5 Debug Toast V1.0 — WinUI 3 Command Desk");
                writer.WriteLine("Usage:");
                writer.WriteLine("  PS5DebugToast.exe                  Launch GUI");
                writer.WriteLine("  PS5DebugToast.exe --check          Verify core guards, sidecar ELFs & catalogs");
                writer.WriteLine("  PS5DebugToast.exe --help           Show this help");
                writer.WriteLine("For scripting/OBS/Stream Deck CLI commands (--send, --deploy-daemon, --discover, ...), use cli\\ps5debugtoast.exe.");
                return 0;
            }
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }
}
