using PS5DebugToast.Core;
using Xunit;

namespace PS5DebugToast.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _tempDir;

    public SettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"ps5toast_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void DefaultSettings_HasNoHardcodedLanIp()
    {
        var defaults = new AppSettings();
        Assert.Equal(string.Empty, defaults.SelectedConsoleHost);
        Assert.False(defaults.AllowLanEngine);
    }

    [Fact]
    public void SettingsAndHistory_HandleNullArrayElementsAndSanitize()
    {
        string presetsPath = Path.Combine(_tempDir, "presets.json");
        File.WriteAllText(presetsPath, "[null, {\"title\":\"OK\\u0007\",\"subtitle\":\"Sub\",\"icon\":\"javascript:bad\"}]");
        List<PresetItem> presets = SettingsStore.LoadCustomPresets(presetsPath);
        Assert.Single(presets);
        Assert.Equal("OK", presets[0].Title);
        Assert.Equal(string.Empty, presets[0].IconUri);

        string histPath = Path.Combine(_tempDir, "history.json");
        File.WriteAllText(histPath, "[null, {\"title\":\"T\",\"consoleHost\":\"192.0.2.10/evil\",\"iconUri\":\"javascript:bad\",\"actionUrl\":\"javascript:evil\"}]");
        List<SendHistoryEntry> hist = SettingsStore.LoadHistory(histPath);
        Assert.Single(hist);
        Assert.Equal(string.Empty, hist[0].ConsoleHost);
        Assert.Equal(string.Empty, hist[0].IconUri);
        Assert.Equal(string.Empty, hist[0].ActionUrl);
    }

    [Fact]
    public void SaveAndReloadSettings_RoundTripsAtomically()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        var s = new AppSettings
        {
            SelectedConsoleHost = "192.0.2.25",
            SelectedConsoleName = "PS5-DEV",
            TransportMode = "daemon",
            ElfLoaderPort = 9021,
            TcpNotifyPort = 6969,
            FavoriteKeys = ["Cat|Title|Sub"]
        };
        SettingsStore.SaveSettings(s, path);
        AppSettings loaded = SettingsStore.LoadSettings(path);
        Assert.Equal("192.0.2.25", loaded.SelectedConsoleHost);
        Assert.Equal("PS5-DEV", loaded.SelectedConsoleName);
        Assert.Equal("daemon", loaded.TransportMode);
        Assert.Contains("Cat|Title|Sub", loaded.FavoriteKeys);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
