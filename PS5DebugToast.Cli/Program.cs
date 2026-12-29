using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using PS5DebugToast.Core;

namespace PS5DebugToast.Cli;

internal sealed class CliOkResult
{
    public bool Ok { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
    public string? Transport { get; set; }
    public int? LatencyMs { get; set; }
    public string? Warning { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(CliOkResult))]
[JsonSerializable(typeof(DaemonStatus))]
[JsonSerializable(typeof(ConsoleHealthReport))]
[JsonSerializable(typeof(List<DiscoveredConsole>))]
[JsonSerializable(typeof(List<PresetItem>))]
internal sealed partial class CliJsonContext : JsonSerializerContext
{
    private static readonly Lazy<CliJsonContext> Utf8Lazy = new(() => new CliJsonContext(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    }));

    public static CliJsonContext Pretty => Utf8Lazy.Value;
}

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);

        if (args.Length == 0 || HasFlag(args, "--help") || HasFlag(args, "-h"))
        {
            PrintHelp();
            return 0;
        }

        string cmd = args[0].ToLowerInvariant();
        bool json = HasFlag(args, "--json");

        try
        {
            return cmd switch
            {
                "--version" or "-v" => PrintVersion(),
                "--check" => CoreSelfCheck.Run(Console.WriteLine),
                "--discover" => await RunDiscoverAsync(args, json).ConfigureAwait(false),
                "--probe" => await RunProbeAsync(args, json).ConfigureAwait(false),
                "--deploy-daemon" => await RunDeployAsync(args, json).ConfigureAwait(false),
                "--install-pldmgr" => await RunInstallPldmgrAsync(args, json).ConfigureAwait(false),
                "--ping-daemon" => await RunPingAsync(args, json).ConfigureAwait(false),
                "--stop-daemon" => await RunStopAsync(args, json).ConfigureAwait(false),
                "--send" => await RunSendAsync(args, json).ConfigureAwait(false),
                "--send-trophy" => await RunSendTrophyAsync(args, json).ConfigureAwait(false),
                "--send-native" => await RunSendNativeAsync(args, json).ConfigureAwait(false),
                "--send-interactive" => await RunSendInteractiveAsync(args, json).ConfigureAwait(false),
                "--sequence" => await RunSequenceAsync(args, json).ConfigureAwait(false),
                "--export-elf" => RunExportElf(args, json),
                "--presets" => RunPresets(args, json),
                _ => UnknownCommand(cmd)
            };
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Cancelled.");
            return 130;
        }
        catch (Exception ex)
        {
            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(new CliOkResult { Ok = false, Error = ex.Message }, CliJsonContext.Pretty.CliOkResult));
            }
            else
            {
                Console.Error.WriteLine($"FAIL: {ex.Message}");
            }
            return 1;
        }
    }

    private static int PrintVersion()
    {
        Console.WriteLine("ps5debugtoast 1.0.1 (ps5_toastd 1.0.1)");
        return 0;
    }

    private static int UnknownCommand(string cmd)
    {
        Console.Error.WriteLine($"Unknown command: {cmd}. Run 'ps5debugtoast --help' for usage.");
        return 2;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            PS5 Debug Toast CLI V1.0.1 — Standalone PS5 Notification Tool (Windows & Linux)

            Usage:
              ps5debugtoast --check
              ps5debugtoast --discover [--notify-port 6969] [--engine-url URL] [--allow-lan-engine] [--json]
              ps5debugtoast --probe --ip <HOST> [--elf-port 9021] [--notify-port 6969] [--json]
              ps5debugtoast --deploy-daemon --ip <HOST> [--elf-port 9021] [--notify-port 6969] [--json]
              ps5debugtoast --install-pldmgr --ip <HOST> [--pldmgr-port 8084] [--json]
              ps5debugtoast --ping-daemon --ip <HOST> [--notify-port 6969] [--json]
              ps5debugtoast --stop-daemon --ip <HOST> [--notify-port 6969] [--json]
              ps5debugtoast --send --ip <HOST> --title <TEXT> [--subtitle <TEXT>] [--icon <KEY|URI>]
                                   [--mode auto|daemon|elfldr|ps5upload] [--elf-port 9021] [--notify-port 6969] [--json]
              ps5debugtoast --send-trophy --ip <HOST> --title <TROPHY_NAME> [--subtitle|--game <TEXT>]
                                          [--grade bronze|silver|gold|platinum] [--progress 0..100] [--icon-url <URI>]
                                          [--no-log] [--notify-port 6969] [--json]
              ps5debugtoast --send-native --ip <HOST> --template message|friend_request|friend_online|party|volume|mix|device|icon_only|custom_a|custom_b
                                          [--title <TEXT>] [--subtitle <TEXT>] [--extra <TEXT>] [--icon <PREDEFINED>]
                                          [--channel <CH>] [--sound default|none|trophy|platinum] [--value 0..100]
                                          [--device game|psmove] [--battery low|empty] [--no-log] [--notify-port 6969] [--json]
              ps5debugtoast --send-interactive --ip <HOST> --title <TEXT> [--subtitle <TEXT>]
                                               [--icon download] [--icon-type Predefined|Url]
                                               --action-name <TEXT> --action-url <URL> [--channel Downloads]
                                               [--no-log] [--notify-port 6969] [--json]
              ps5debugtoast --sequence --ip <HOST> (--preset <NAME> | --file <PATH>) [--delay 2.5] [--loop] [--mode auto|daemon|elfldr]
              ps5debugtoast --export-elf --out <PATH> [--type daemon|toast] [--title <TEXT> --subtitle <TEXT> --icon <KEY|URI>]
              ps5debugtoast --presets [--category <NAME>] [--search <QUERY>] [--json]
              ps5debugtoast --version | --help
            """);
    }

    private static async Task<int> RunDiscoverAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        int notifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort);
        string? engineUrl = GetOpt(args, "--engine-url") ?? s.EngineUrl;
        bool allowLan = HasFlag(args, "--allow-lan-engine") || s.AllowLanEngine;

        IProgress<string>? prog = json ? null : new Progress<string>(m => Console.WriteLine("  " + m));
        if (!json) Console.WriteLine("Scanning LAN for PS5 consoles...");

        List<DiscoveredConsole> found = await Ps5LanDiscovery
            .DiscoverAllAsync(engineUrl, allowLan, notifyPort, prog)
            .ConfigureAwait(false);

        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(found, CliJsonContext.Pretty.ListDiscoveredConsole));
            return 0;
        }

        Console.WriteLine($"Found {found.Count} console(s):");
        for (int i = 0; i < found.Count; i++)
        {
            DiscoveredConsole dc = found[i];
            Console.WriteLine($"  [{i}] {dc.DisplayText} | FW {(string.IsNullOrEmpty(dc.SystemVersion) ? "?" : dc.SystemVersion)} | {dc.ServicesSummary}");
        }
        return 0;
    }

    private static async Task<int> RunProbeAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        if (!SecurityGuard.ValidateConsoleHost(ip, out string cleanHost, out string err))
        {
            Console.Error.WriteLine($"ERROR: {err} Pass --ip <PS5_IP>.");
            return 2;
        }

        int elfPort = GetInt(args, "--elf-port", s.ElfLoaderPort);
        int notifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort);
        string? engineUrl = GetOpt(args, "--engine-url") ?? s.EngineUrl;
        bool allowLan = HasFlag(args, "--allow-lan-engine") || s.AllowLanEngine;

        ConsoleHealthReport report = await Ps5LanDiscovery
            .ProbeConsoleHealthAsync(cleanHost, elfPort, notifyPort, engineUrl, allowLan)
            .ConfigureAwait(false);

        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Pretty.ConsoleHealthReport));
            return report.RecommendedTransport == "Offline" ? 1 : 0;
        }

        Console.WriteLine($"Console: {cleanHost} ({report.Summary})");
        foreach (ServiceProbeResult svc in report.Services)
        {
            Console.WriteLine($"  [{(svc.Online ? "ON " : "OFF")}] {svc.Label,-22} {svc.PortText,-12} {svc.StatusText,-16} {svc.Detail}");
        }
        return report.RecommendedTransport == "Offline" ? 1 : 0;
    }

    private static async Task<int> RunDeployAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        if (!SecurityGuard.ValidateConsoleHost(ip, out string cleanHost, out string err))
        {
            Console.Error.WriteLine($"ERROR: {err} Pass --ip <PS5_IP>.");
            return 2;
        }

        int elfPort = GetInt(args, "--elf-port", s.ElfLoaderPort);
        int notifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort);

        ToastResult res = await Ps5ToastDaemonClient.DeployDaemonElfAsync(cleanHost, elfPort, notifyPort).ConfigureAwait(false);
        return EmitResult(res, json, string.IsNullOrEmpty(res.RawBody) ? "ps5_toastd.elf deployed" : res.RawBody);
    }

    private static async Task<int> RunInstallPldmgrAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        if (!SecurityGuard.ValidateConsoleHost(ip, out string cleanHost, out string err))
        {
            Console.Error.WriteLine($"ERROR: {err} Pass --ip <PS5_IP>.");
            return 2;
        }

        int pldmgrPort = GetInt(args, "--pldmgr-port", Ps5ToastDaemonClient.DefaultPayloadManagerPort);
        ToastResult res = await Ps5ToastDaemonClient.InstallToPayloadManagerAsync(cleanHost, pldmgrPort).ConfigureAwait(false);
        return EmitResult(res, json, string.IsNullOrEmpty(res.RawBody) ? "ps5_toastd.elf saved in Payload Manager" : res.RawBody);
    }

    private static async Task<int> RunPingAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        if (!SecurityGuard.ValidateConsoleHost(ip, out string cleanHost, out string err))
        {
            Console.Error.WriteLine($"ERROR: {err} Pass --ip <PS5_IP>.");
            return 2;
        }

        int notifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort);
        DaemonStatus ping = await Ps5ToastDaemonClient.PingAsync(cleanHost, notifyPort).ConfigureAwait(false);
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(ping, CliJsonContext.Pretty.DaemonStatus));
            return ping.Online ? 0 : 1;
        }

        if (ping.Online)
        {
            Console.WriteLine($"OK: {ping.DaemonName} v{ping.Version} on {cleanHost}:{ping.Port} ({ping.LatencyMs} ms, interactive={ping.SupportsInteractive}, nativeTrophy={ping.SupportsNativeTrophy}, nativeTemplates={ping.SupportsNativeTemplates})");
            return 0;
        }
        Console.Error.WriteLine($"FAIL: {cleanHost}:{ping.Port} -> {ping.RawMessage}");
        return 1;
    }

    private static async Task<int> RunStopAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        if (!SecurityGuard.ValidateConsoleHost(ip, out string cleanHost, out string err))
        {
            Console.Error.WriteLine($"ERROR: {err} Pass --ip <PS5_IP>.");
            return 2;
        }

        int notifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort);
        ToastResult res = await Ps5ToastDaemonClient.StopDaemonAsync(cleanHost, notifyPort).ConfigureAwait(false);
        return EmitResult(res, json, "ps5_toastd stopped cleanly");
    }

    private static async Task<int> RunSendAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        string? title = GetOpt(args, "--title");
        if (string.IsNullOrWhiteSpace(title))
        {
            Console.Error.WriteLine("ERROR: --title is required.");
            return 2;
        }

        string sub = GetOpt(args, "--subtitle") ?? GetOpt(args, "--sub") ?? string.Empty;
        string iconArg = GetOpt(args, "--icon") ?? "default";
        string iconUri = IsDirectUri(iconArg) ? iconArg : PresetCatalog.FindIconByKey(iconArg).Uri;

        var opts = new ToastRequestOptions
        {
            Host = ip,
            ConsoleName = GetOpt(args, "--console-name") ?? s.SelectedConsoleName,
            Mode = GetOpt(args, "--mode") ?? s.TransportMode,
            ElfLoaderPort = GetInt(args, "--elf-port", s.ElfLoaderPort),
            TcpNotifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort),
            EngineUrl = GetOpt(args, "--engine-url") ?? s.EngineUrl,
            AllowLanEngine = HasFlag(args, "--allow-lan-engine") || s.AllowLanEngine,
            Title = title,
            Subtitle = sub,
            IconUri = iconUri
        };

        ToastResult res = await ToastRouter.SendAsync(opts).ConfigureAwait(false);
        return EmitResult(res, json, $"sent to {ip}");
    }

    private static async Task<int> RunSendTrophyAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        string? title = GetOpt(args, "--title") ?? GetOpt(args, "--name");
        if (string.IsNullOrWhiteSpace(title))
        {
            Console.Error.WriteLine("ERROR: --title is required.");
            return 2;
        }

        string game = GetOpt(args, "--game") ?? GetOpt(args, "--subtitle") ?? GetOpt(args, "--sub") ?? "PS5 Debug Toast";
        string grade = SecurityGuard.NormalizeTrophyGrade(GetOpt(args, "--grade") ?? SecurityGuard.InferTrophyGradeFromText(title, game));
        int progress = GetIntRange(args, "--progress", 100, 0, 100);
        string? iconUrl = GetOpt(args, "--icon-url");

        var opts = new ToastRequestOptions
        {
            Host = ip,
            ConsoleName = GetOpt(args, "--console-name") ?? s.SelectedConsoleName,
            TcpNotifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort),
            Title = title,
            Subtitle = game,
            IsNativeTrophy = true,
            TrophyGrade = grade,
            TrophyProgress = progress,
            TrophyIconUrl = iconUrl,
            IsLogged = !HasFlag(args, "--no-log")
        };

        ToastResult res = await ToastRouter.SendAsync(opts).ConfigureAwait(false);
        return EmitResult(res, json, $"native {grade} trophy sent to {ip}");
    }

    private static async Task<int> RunSendNativeAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        string tmpl = SecurityGuard.NormalizeNativeTemplate(GetOpt(args, "--template"));
        var opts = new ToastRequestOptions
        {
            Host = ip,
            ConsoleName = GetOpt(args, "--console-name") ?? s.SelectedConsoleName,
            TcpNotifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort),
            IsNativeTemplate = true,
            NativeTemplate = tmpl,
            Title = GetOpt(args, "--title") ?? string.Empty,
            Subtitle = GetOpt(args, "--subtitle") ?? GetOpt(args, "--sub") ?? string.Empty,
            ExtraMessage = GetOpt(args, "--extra") ?? string.Empty,
            NativeIcon = GetOpt(args, "--icon") ?? string.Empty,
            ChannelType = GetOpt(args, "--channel") ?? "SystemFeedback",
            SoundEffect = GetOpt(args, "--sound") ?? "default",
            IndicatorValue = GetIntRange(args, "--value", 75, 0, 100),
            DeviceType = GetOpt(args, "--device") ?? "game",
            BatteryState = GetOpt(args, "--battery") ?? string.Empty,
            IsLogged = !HasFlag(args, "--no-log")
        };

        ToastResult res = await ToastRouter.SendAsync(opts).ConfigureAwait(false);
        return EmitResult(res, json, $"native '{tmpl}' toast sent to {ip}");
    }

    private static async Task<int> RunSendInteractiveAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        string? title = GetOpt(args, "--title");
        if (string.IsNullOrWhiteSpace(title))
        {
            Console.Error.WriteLine("ERROR: --title is required.");
            return 2;
        }

        var opts = new ToastRequestOptions
        {
            Host = ip,
            ConsoleName = GetOpt(args, "--console-name") ?? s.SelectedConsoleName,
            TcpNotifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort),
            Title = title,
            Subtitle = GetOpt(args, "--subtitle") ?? GetOpt(args, "--sub") ?? string.Empty,
            IsInteractive = true,
            InteractiveIcon = GetOpt(args, "--icon") ?? "download",
            InteractiveIconType = GetOpt(args, "--icon-type") ?? "Predefined",
            ActionName = GetOpt(args, "--action-name") ?? string.Empty,
            ActionUrl = GetOpt(args, "--action-url") ?? string.Empty,
            ChannelType = GetOpt(args, "--channel") ?? "Downloads",
            IsLogged = !HasFlag(args, "--no-log")
        };

        ToastResult res = await ToastRouter.SendAsync(opts).ConfigureAwait(false);
        return EmitResult(res, json, $"interactive toast sent to {ip}");
    }

    private static async Task<int> RunSequenceAsync(string[] args, bool json)
    {
        AppSettings s = SettingsStore.LoadSettings();
        string ip = GetOpt(args, "--ip") ?? GetOpt(args, "--host") ?? s.SelectedConsoleHost;
        if (!SecurityGuard.ValidateConsoleHost(ip, out string cleanHost, out string err))
        {
            Console.Error.WriteLine($"ERROR: {err} Pass --ip <PS5_IP>.");
            return 2;
        }

        string? presetName = GetOpt(args, "--preset");
        string? filePath = GetOpt(args, "--file");
        string script;
        decimal defaultDelay = PresetCatalog.DefaultSequenceDelaySeconds;

        if (!string.IsNullOrWhiteSpace(filePath))
        {
            script = await File.ReadAllTextAsync(filePath).ConfigureAwait(false);
        }
        else if (!string.IsNullOrWhiteSpace(presetName))
        {
            SequencePreset? match = PresetCatalog.SequencePresets
                .Concat(SettingsStore.LoadCustomSequences())
                .FirstOrDefault(p => p.Name.Contains(presetName, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                Console.Error.WriteLine($"ERROR: Sequence preset '{presetName}' not found.");
                return 2;
            }
            script = match.Script;
            defaultDelay = match.DelaySeconds;
        }
        else
        {
            Console.Error.WriteLine("ERROR: Pass --preset <NAME> or --file <PATH>.");
            return 2;
        }

        string? delayOpt = GetOpt(args, "--delay");
        if (delayOpt != null && decimal.TryParse(delayOpt, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsedDelay))
        {
            defaultDelay = parsedDelay;
        }
        defaultDelay = Math.Clamp(defaultDelay, PresetCatalog.MinSequenceDelaySeconds, PresetCatalog.MaxSequenceDelaySeconds);

        List<SequenceStep> steps = PresetCatalog.ParseSequence(script);
        if (steps.Count == 0)
        {
            Console.Error.WriteLine("ERROR: Sequence contains no valid steps.");
            return 2;
        }

        bool loop = HasFlag(args, "--loop");
        string mode = GetOpt(args, "--mode") ?? s.TransportMode;
        int elfPort = GetInt(args, "--elf-port", s.ElfLoaderPort);
        int notifyPort = GetInt(args, "--notify-port", s.TcpNotifyPort);

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        do
        {
            for (int i = 0; i < steps.Count; i++)
            {
                cts.Token.ThrowIfCancellationRequested();
                SequenceStep st = steps[i];
                var opts = new ToastRequestOptions
                {
                    Host = cleanHost,
                    ConsoleName = s.SelectedConsoleName,
                    Mode = mode,
                    ElfLoaderPort = elfPort,
                    TcpNotifyPort = notifyPort,
                    EngineUrl = s.EngineUrl,
                    AllowLanEngine = s.AllowLanEngine,
                    Title = st.Title,
                    Subtitle = st.Subtitle,
                    IconUri = st.IconUri
                };
                ToastResult res = await ToastRouter.SendAsync(opts, cts.Token).ConfigureAwait(false);
                if (!json)
                {
                    Console.WriteLine($"[{i + 1}/{steps.Count}] {(res.Ok ? "OK" : "FAIL")} ({res.TransportUsed}, {res.LatencyMs} ms) {st.Title}");
                    if (!res.Ok) Console.Error.WriteLine($"  ERR: {res.Err}");
                }
                if (i < steps.Count - 1 || loop)
                {
                    decimal waitSec = st.DelaySecondsOverride > 0 ? st.DelaySecondsOverride : defaultDelay;
                    int waitMs = Math.Max(ToastRouter.MinimumSequenceIntervalMs, (int)(waitSec * 1000m));
                    await Task.Delay(waitMs, cts.Token).ConfigureAwait(false);
                }
            }
        } while (loop && !cts.IsCancellationRequested);

        return 0;
    }

    private static int RunExportElf(string[] args, bool json)
    {
        string? outPath = GetOpt(args, "--out");
        if (string.IsNullOrWhiteSpace(outPath))
        {
            Console.Error.WriteLine("ERROR: --out <PATH> is required.");
            return 2;
        }

        string type = (GetOpt(args, "--type") ?? "daemon").ToLowerInvariant();
        byte[] bytes;
        if (type == "daemon")
        {
            bytes = PayloadLocator.LoadDaemonElf().Bytes;
        }
        else if (type == "toast")
        {
            string? title = GetOpt(args, "--title");
            if (string.IsNullOrWhiteSpace(title))
            {
                Console.Error.WriteLine("ERROR: --title is required for --type toast.");
                return 2;
            }
            string sub = GetOpt(args, "--subtitle") ?? string.Empty;
            string iconArg = GetOpt(args, "--icon") ?? "default";
            string iconUri = IsDirectUri(iconArg) ? iconArg : PresetCatalog.FindIconByKey(iconArg).Uri;
            bytes = Ps5ElfBuilder.BuildToastElf(title, sub, iconUri);
        }
        else
        {
            Console.Error.WriteLine("ERROR: --type must be 'daemon' or 'toast'.");
            return 2;
        }

        string? dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(outPath, bytes);

        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new CliOkResult { Ok = true, Message = $"Exported {bytes.Length} bytes to {outPath}" }, CliJsonContext.Pretty.CliOkResult));
        }
        else
        {
            Console.WriteLine($"OK: exported {type} ELF ({bytes.Length:N0} bytes) to {outPath}");
        }
        return 0;
    }

    private static int RunPresets(string[] args, bool json)
    {
        string? cat = GetOpt(args, "--category");
        string? search = GetOpt(args, "--search");

        IEnumerable<PresetItem> q = PresetCatalog.BuiltInPresets.Concat(SettingsStore.LoadCustomPresets());
        if (!string.IsNullOrWhiteSpace(cat) && !string.Equals(cat, "All", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(p => string.Equals(p.Category, cat, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            q = q.Where(p =>
                p.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                p.Subtitle.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        List<PresetItem> list = q.ToList();
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(list, CliJsonContext.Pretty.ListPresetItem));
            return 0;
        }

        foreach (PresetItem p in list)
        {
            Console.WriteLine($"[{p.Category}] {p.Title} — {p.Subtitle} ({p.IconKey})");
        }
        return 0;
    }

    private static int EmitResult(ToastResult res, bool json, string okMsg)
    {
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new CliOkResult
            {
                Ok = res.Ok,
                Message = res.Ok ? okMsg : null,
                Error = res.Ok ? null : res.Err,
                Transport = res.TransportUsed,
                LatencyMs = res.LatencyMs,
                Warning = string.IsNullOrEmpty(res.IconWarning) ? null : res.IconWarning
            }, CliJsonContext.Pretty.CliOkResult));
        }
        else if (res.Ok)
        {
            Console.WriteLine($"OK: [{res.TransportUsed}] {res.LatencyMs} ms — {okMsg}");
            if (!string.IsNullOrEmpty(res.IconWarning)) Console.WriteLine($"WARN: {res.IconWarning}");
        }
        else
        {
            Console.Error.WriteLine($"FAIL: [{res.TransportUsed}] {res.Err}");
        }
        return res.Ok ? 0 : 1;
    }

    private static bool IsDirectUri(string val) =>
        val.StartsWith("cxml://", StringComparison.OrdinalIgnoreCase) ||
        val.StartsWith("file:///data/", StringComparison.OrdinalIgnoreCase) ||
        val.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        val.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static bool HasFlag(string[] args, string flag) =>
        args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

    private static string? GetOpt(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }

    private static int GetInt(string[] args, string name, int fallback)
    {
        string? raw = GetOpt(args, name);
        return raw != null && int.TryParse(raw, out int v) && v is >= 1 and <= 65535 ? v : fallback;
    }

    private static int GetIntRange(string[] args, string name, int fallback, int min, int max)
    {
        string? raw = GetOpt(args, name);
        return raw != null && int.TryParse(raw, out int v) ? Math.Clamp(v, min, max) : fallback;
    }
}
