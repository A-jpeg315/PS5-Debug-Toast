using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PS5DebugToast.Core;

public sealed class DaemonToastRequest
{
    public string Cmd { get; set; } = "toast";
    public string Message { get; set; } = string.Empty;
    public string SubMessage { get; set; } = string.Empty;
    public string? Icon { get; set; }
}

public sealed class DaemonInteractiveRequest
{
    public string Cmd { get; set; } = "interactive";
    public string Message { get; set; } = string.Empty;
    public string SubMessage { get; set; } = string.Empty;
    public string Icon { get; set; } = "download";
    public string IconType { get; set; } = "Predefined";
    public string ActionName { get; set; } = string.Empty;
    public string ActionUrl { get; set; } = string.Empty;
    public string ChannelType { get; set; } = "Downloads";
    public bool IsLogged { get; set; } = true;
}

public sealed class BridgeToastRequest
{
    public string Addr { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? Icon { get; set; }
}

public sealed class PresetDto
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconKey { get; set; } = "default";
    public string Icon { get; set; } = string.Empty;
    public string Category { get; set; } = PresetCatalog.CatCustom;
}

public sealed class SequenceDto
{
    public string Name { get; set; } = string.Empty;
    public decimal DelaySeconds { get; set; } = 2.5m;
    public bool Loop { get; set; }
    public string Script { get; set; } = string.Empty;
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    MaxDepth = 16,
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(DaemonToastRequest))]
[JsonSerializable(typeof(DaemonInteractiveRequest))]
[JsonSerializable(typeof(BridgeToastRequest))]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(List<SavedConsoleEntry>))]
[JsonSerializable(typeof(List<PresetDto>))]
[JsonSerializable(typeof(List<SequenceDto>))]
[JsonSerializable(typeof(List<SendHistoryEntry>))]
public partial class CoreJsonContext : JsonSerializerContext
{
    private static readonly Lazy<CoreJsonContext> CompactUtf8Lazy = new(() => new CoreJsonContext(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        MaxDepth = 16,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    }));

    private static readonly Lazy<CoreJsonContext> PrettyUtf8Lazy = new(() => new CoreJsonContext(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        MaxDepth = 16,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    }));

    /// <summary>Compact UTF-8 JSON context (no surrogate-pair bloat for emojis; trim-safe).</summary>
    public static CoreJsonContext Compact => CompactUtf8Lazy.Value;

    /// <summary>Indented UTF-8 JSON context for human-readable settings/preset files.</summary>
    public static CoreJsonContext Pretty => PrettyUtf8Lazy.Value;
}
