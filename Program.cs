using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace PS5DebugToast
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        private static StreamWriter _cliWriter;

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Theme.InitializeDpi();

            if (args != null && args.Length > 0)
            {
                string cmd = args[0].ToLowerInvariant();
                if (cmd == "--check")
                {
                    InitCliOutput();
                    return RunSelfCheck();
                }
                if (cmd == "--discover")
                {
                    InitCliOutput();
                    return RunDiscoverCli();
                }
                if (cmd == "--send")
                {
                    InitCliOutput();
                    return RunSendCli(args);
                }
                if (cmd == "--dump-ui" && args.Length >= 2)
                {
                    InitCliOutput();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    return RunDumpUi(args[1]);
                }
                if (cmd == "--help" || cmd == "-h")
                {
                    InitCliOutput();
                    WriteLine("PS5 Debug Toast V1.0 (Legacy WinForms Edition) — Standalone PS5 Notification Studio");
                    WriteLine("Usage:");
                    WriteLine("  PS5DebugToast.exe                         Launch GUI");
                    WriteLine("  PS5DebugToast.exe --check                 Run self-checks & ELF verification");
                    WriteLine("  PS5DebugToast.exe --discover              Scan LAN for PS5 consoles (DDP + /24)");
                    WriteLine("  PS5DebugToast.exe --dump-ui <dir>         Dump UI verification screenshots");
                    WriteLine("  PS5DebugToast.exe --send --ip <host> --title \"<text>\" [--subtitle \"<s>\"] [--icon <key|uri>] [--mode auto|elfldr|tcp_notify|ps5upload] [--port <n>]");
                    return 0;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppSettings settings = SettingsStore.LoadSettings();
            Application.Run(new MainForm(settings));
            return 0;
        }

        private static void InitCliOutput()
        {
            try
            {
                Stream stdout = Console.OpenStandardOutput();
                if (stdout != null && stdout != Stream.Null)
                {
                    _cliWriter = new StreamWriter(stdout, new UTF8Encoding(false));
                    _cliWriter.AutoFlush = true;
                }
            }
            catch { }

            if (_cliWriter == null)
            {
                try { AttachConsole(-1); } catch { }
            }
        }

        private static void WriteLine(string line)
        {
            try
            {
                if (_cliWriter != null)
                {
                    _cliWriter.WriteLine(line);
                    _cliWriter.Flush();
                    return;
                }
            }
            catch { }
            try { Console.WriteLine(line); } catch { }
        }

        private static int RunSelfCheck()
        {
            try
            {
                // 1. SecurityGuard assertions
                string norm, err;
                if (SecurityGuard.ValidateEngineUrl("file:///C:/Windows", false, out norm, out err))
                    throw new InvalidOperationException("SecurityGuard failed to block file:// URL");
                if (SecurityGuard.ValidateEngineUrl("http://198.51.100.50:19113", false, out norm, out err))
                    throw new InvalidOperationException("SecurityGuard failed to block LAN URL without opt-in");
                if (!SecurityGuard.ValidateEngineUrl("http://198.51.100.50:19113", true, out norm, out err))
                    throw new InvalidOperationException("SecurityGuard blocked LAN URL with opt-in: " + err);
                if (!SecurityGuard.ValidateEngineUrl("http://127.0.0.1:19113", false, out norm, out err))
                    throw new InvalidOperationException("SecurityGuard blocked loopback URL");
                if (SecurityGuard.ValidateEngineUrl("http://user:pass@127.0.0.1:19113", false, out norm, out err))
                    throw new InvalidOperationException("SecurityGuard failed to block credentials in URL");
                string cleanHost;
                if (!SecurityGuard.ValidateConsoleHost("192.0.2.10", out cleanHost, out err))
                    throw new InvalidOperationException("SecurityGuard blocked valid IPv4 host");
                if (SecurityGuard.ValidateConsoleHost("192.0.2.10/evil", out cleanHost, out err))
                    throw new InvalidOperationException("SecurityGuard failed to block slash in host");
                string cleanIcon;
                if (!SecurityGuard.ValidateIconUri(PresetCatalog.UriTrophy, out cleanIcon, out err))
                    throw new InvalidOperationException("SecurityGuard blocked valid trophy cxml URI");
                if (SecurityGuard.ValidateIconUri("javascript:alert(1)", out cleanIcon, out err))
                    throw new InvalidOperationException("SecurityGuard failed to block javascript: icon URI");
                if (SecurityGuard.SanitizeText("Hello\r\nWorld\0!", 120) != "HelloWorld!")
                    throw new InvalidOperationException("SecurityGuard failed to strip control chars");
                if (SecurityGuard.ValidatePort(0, out err) || SecurityGuard.ValidatePort(70000, out err) || !SecurityGuard.ValidatePort(9021, out err))
                    throw new InvalidOperationException("SecurityGuard ValidatePort failed");

                // 2. UTF-8 safe boundary truncation test (emoji = 4 bytes)
                byte[] trunc = SecurityGuard.TruncateUtf8Bytes("Hi \U0001F3C6!", 5); // "Hi " (3) + 4-byte trophy -> must cut at 3!
                if (trunc.Length != 3 || Encoding.UTF8.GetString(trunc) != "Hi ")
                    throw new InvalidOperationException("TruncateUtf8Bytes sliced a multi-byte UTF-8 character: len=" + trunc.Length);

                // 3. Dynamic token expansion
                string exp = SecurityGuard.ExpandDynamicTokens("{console}@{ip} #{rand100}", "PS5-DEV", "192.0.2.10");
                if (exp.IndexOf("PS5-DEV@192.0.2.10 #", StringComparison.Ordinal) != 0)
                    throw new InvalidOperationException("ExpandDynamicTokens failed: " + exp);

                // 4. Embedded icons (22 Lucide icons)
                int iconCount = IconStore.VerifyAllEmbedded();
                if (iconCount != 22)
                    throw new InvalidOperationException("Expected 22 embedded icons, got " + iconCount);

                // 5. Standalone ELF synthesis & validation (with icon and without icon)
                byte[] elfWithIcon = Ps5ElfBuilder.BuildToastElf("You have earned a trophy!", "Platinum - Test", PresetCatalog.UriTrophy);
                Ps5ElfBuilder.ValidateGeneratedElf(elfWithIcon, "You have earned a trophy!", PresetCatalog.UriTrophy);
                byte[] elfPlain = Ps5ElfBuilder.BuildToastElf("Plain Toast", "", "");
                Ps5ElfBuilder.ValidateGeneratedElf(elfPlain, "Plain Toast", "");

                // 6. Companion payload source generation
                string js = CompanionPayloads.BuildCustomPsNotifyPlusJs(6969);
                string cSrc = CompanionPayloads.BuildPs5ToastdC(6969);
                if (js.IndexOf("LISTEN_PORT = 6969", StringComparison.Ordinal) < 0 || cSrc.IndexOf("OrbisNotificationRequest", StringComparison.Ordinal) < 0)
                    throw new InvalidOperationException("Companion payload generator failed");

                // 7. Sequence parser (with per-step delay + custom cxml URI)
                List<SequenceStep> steps = PresetCatalog.ParseSequence(
                    "T1 | S1 | trophy | 3.5\nT2 | S2 | cxml://psnotification/tex_icon_ban | 1.5\n# comment\n\nT3 | S3 | default");
                if (steps.Count != 3 || steps[0].DelaySecondsOverride != 3.5m || steps[1].IconUri != "cxml://psnotification/tex_icon_ban")
                    throw new InvalidOperationException("Sequence parser check failed");

                // 8. Live optional probe (non-fatal if offline)
                AppSettings s = SettingsStore.LoadSettings();
                ConsoleHealthReport report = Ps5LanDiscovery.ProbeConsoleHealth(s.SelectedConsoleHost, s.ElfLoaderPort, s.TcpNotifyPort, s.EngineUrl, s.AllowLanEngine);

                WriteLine(string.Format("OK: dpi scale={0:0.00}x", Theme.Scale));
                WriteLine("OK: SecurityGuard assertions passed (including UTF-8 truncation & port guard)");
                WriteLine("OK: ExpandDynamicTokens passed");
                WriteLine("OK: embedded icons loaded=" + iconCount);
                WriteLine(string.Format("OK: Ps5ElfBuilder validated ET_DYN x86-64 ELF ({0} bytes, 0x4000 aligned, native icon=true/false)", elfWithIcon.Length));
                WriteLine("OK: CompanionPayloads JS/C generators passed");
                WriteLine("OK: Built-in presets=" + PresetCatalog.BuiltInPresets.Length + ", Sequences=" + PresetCatalog.SequencePresets.Length);
                WriteLine("OK: Live probe (" + s.SelectedConsoleHost + ") -> " + report.Summary);
                return 0;
            }
            catch (Exception ex)
            {
                WriteLine("FAIL: " + ex.Message);
                return 1;
            }
        }

        private static int RunDiscoverCli()
        {
            AppSettings s = SettingsStore.LoadSettings();
            WriteLine("Scanning LAN for PS5 consoles (UDP :9302 DDP + /24 TCP sweep)...");
            List<DiscoveredConsole> found = Ps5LanDiscovery.DiscoverAll(s.EngineUrl, s.AllowLanEngine, true, delegate(string msg)
            {
                WriteLine("  " + msg);
            });
            WriteLine(string.Format("Found {0} console(s):", found.Count));
            for (int i = 0; i < found.Count; i++)
            {
                DiscoveredConsole dc = found[i];
                WriteLine(string.Format("  [{0}] {1} | FW {2} | {3}", i, dc.DisplayText, string.IsNullOrEmpty(dc.SystemVersion) ? "?" : dc.SystemVersion, dc.ServicesSummary));
            }
            return 0;
        }

        private static int RunSendCli(string[] args)
        {
            AppSettings s = SettingsStore.LoadSettings();
            string ip = s.SelectedConsoleHost;
            string mode = s.TransportMode;
            int elfPort = s.ElfLoaderPort;
            int notifyPort = s.TcpNotifyPort;
            string title = "";
            string sub = "";
            string iconArg = "default";

            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if ((a == "--ip" || a == "--host") && i + 1 < args.Length) { ip = args[++i]; }
                else if (a == "--mode" && i + 1 < args.Length) { mode = args[++i]; }
                else if (a == "--port" && i + 1 < args.Length)
                {
                    int p;
                    if (int.TryParse(args[++i], out p))
                    {
                        elfPort = p;
                        notifyPort = p;
                    }
                }
                else if (a == "--title" && i + 1 < args.Length) { title = args[++i]; }
                else if ((a == "--subtitle" || a == "--sub") && i + 1 < args.Length) { sub = args[++i]; }
                else if (a == "--icon" && i + 1 < args.Length) { iconArg = args[++i]; }
            }

            if (string.IsNullOrEmpty(title))
            {
                WriteLine("FAIL: --title is required.");
                return 2;
            }

            string iconUri = "";
            if (iconArg.StartsWith("cxml://", StringComparison.OrdinalIgnoreCase) ||
                iconArg.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                iconArg.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                iconUri = iconArg;
            }
            else
            {
                iconUri = PresetCatalog.FindIconByKey(iconArg).Uri;
            }

            ToastRequestOptions opts = new ToastRequestOptions();
            opts.Host = ip;
            opts.ConsoleName = s.SelectedConsoleName;
            opts.Mode = mode;
            opts.ElfLoaderPort = elfPort;
            opts.TcpNotifyPort = notifyPort;
            opts.EngineUrl = s.EngineUrl;
            opts.AllowLanEngine = s.AllowLanEngine;
            opts.Title = title;
            opts.Subtitle = sub;
            opts.IconUri = iconUri;

            ToastResult res = ToastRouter.Send(opts);
            if (res.Ok)
            {
                WriteLine(string.Format("OK: sent via {0} ({1}ms) -> {2}", res.TransportUsed, res.LatencyMs, ip));
                if (!string.IsNullOrEmpty(res.IconWarning)) { WriteLine("WARN: " + res.IconWarning); }
                return 0;
            }
            WriteLine(string.Format("FAIL: {0} -> {1}", res.TransportUsed, res.Err));
            return 1;
        }

        private static int RunDumpUi(string outputDir)
        {
            try
            {
                Directory.CreateDirectory(outputDir);
                AppSettings s = SettingsStore.LoadSettings();
                using (MainForm form = new MainForm(s))
                {
                    form.Show();
                    PumpUi(700);
                    SaveFormBitmap(form, Path.Combine(outputDir, "01_preset_deck.png"));

                    form.SelectTabForDump(1);
                    PumpUi(300);
                    SaveFormBitmap(form, Path.Combine(outputDir, "02_toast_studio.png"));

                    form.SelectTabForDump(2);
                    PumpUi(300);
                    SaveFormBitmap(form, Path.Combine(outputDir, "03_sequence_director.png"));

                    form.SelectTabForDump(3);
                    PumpUi(450);
                    SaveFormBitmap(form, Path.Combine(outputDir, "04_standalone_hub.png"));

                    form.SelectTabForDump(0);
                    form.SetFullscreenForDump(true);
                    PumpUi(350);
                    SaveFormBitmap(form, Path.Combine(outputDir, "05_preset_deck_fullscreen.png"));

                    form.SetFullscreenForDump(false);
                    form.Close();
                }
                WriteLine("OK: dumped 5 UI screenshots to " + outputDir);
                return 0;
            }
            catch (Exception ex)
            {
                WriteLine("FAIL: " + ex.Message);
                return 1;
            }
        }

        private static void PumpUi(int durationMs)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(durationMs);
            while (DateTime.UtcNow < end)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
        }

        private static void SaveFormBitmap(Form form, string path)
        {
            form.Refresh();
            Application.DoEvents();
            using (Bitmap bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                bmp.Save(path, ImageFormat.Png);
            }
            WriteLine(string.Format("SAVED: {0} ({1}x{2})", path, form.Width, form.Height));
        }
    }
}
