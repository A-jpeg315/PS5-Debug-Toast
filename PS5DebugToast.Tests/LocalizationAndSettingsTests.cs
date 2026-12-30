using System.Text.RegularExpressions;
using PS5DebugToast.Core;
using Xunit;

namespace PS5DebugToast.Tests;

public sealed partial class LocalizationAndSettingsTests
{
    private static readonly string[] ExpectedCodes = ["en", "es", "fr", "de", "it", "pt", "zh", "ko", "ja"];

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderRegex();

    [Fact]
    public void AllNineLanguagesAreSupported()
    {
        Assert.Equal(ExpectedCodes.Length, AppLocalization.SupportedLanguages.Length);
        string[] actualCodes = AppLocalization.SupportedLanguages.Select(l => l.Code).ToArray();
        Assert.Equal(ExpectedCodes, actualCodes);
        Assert.All(AppLocalization.SupportedLanguages, opt =>
        {
            Assert.False(string.IsNullOrWhiteSpace(opt.NativeName));
            Assert.False(string.IsNullOrWhiteSpace(opt.EnglishName));
            Assert.False(string.IsNullOrWhiteSpace(opt.DisplayLabel));
        });
    }

    [Fact]
    public void AllLanguagesHaveCompleteKeyParityWithEnglish()
    {
        IReadOnlyDictionary<string, string> en = AppLocalization.GetLanguageDictionary("en");
        Assert.True(en.Count >= 95, $"Expected comprehensive key set, got {en.Count}");

        foreach (string code in ExpectedCodes)
        {
            IReadOnlyDictionary<string, string> dict = AppLocalization.GetLanguageDictionary(code);
            string[] missing = en.Keys.Where(k => !dict.ContainsKey(k)).ToArray();
            string[] extra = dict.Keys.Where(k => !en.ContainsKey(k)).ToArray();
            string[] blank = dict.Where(kv => string.IsNullOrWhiteSpace(kv.Value)).Select(kv => kv.Key).ToArray();

            Assert.True(missing.Length == 0, $"Language '{code}' missing keys: {string.Join(", ", missing)}");
            Assert.True(extra.Length == 0, $"Language '{code}' has extra keys: {string.Join(", ", extra)}");
            Assert.True(blank.Length == 0, $"Language '{code}' has blank values: {string.Join(", ", blank)}");
        }
    }

    [Fact]
    public void AllTranslationsPreserveFormatPlaceholders()
    {
        IReadOnlyDictionary<string, string> en = AppLocalization.GetLanguageDictionary("en");

        foreach (string code in ExpectedCodes)
        {
            IReadOnlyDictionary<string, string> dict = AppLocalization.GetLanguageDictionary(code);
            foreach ((string key, string enVal) in en)
            {
                string[] enPlaceholders = PlaceholderRegex().Matches(enVal).Select(m => m.Value).OrderBy(x => x).ToArray();
                string[] locPlaceholders = PlaceholderRegex().Matches(dict[key]).Select(m => m.Value).OrderBy(x => x).ToArray();
                Assert.True(
                    enPlaceholders.SequenceEqual(locPlaceholders),
                    $"Language '{code}' key '{key}' placeholder mismatch: expected [{string.Join(",", enPlaceholders)}], got [{string.Join(",", locPlaceholders)}]");

                if (enPlaceholders.Length > 0)
                {
                    object[] sampleArgs = Enumerable.Range(0, enPlaceholders.Length).Select(i => (object)$"v{i}").ToArray();
                    string formatted = AppLocalization.Format(code, key, sampleArgs);
                    Assert.False(string.IsNullOrWhiteSpace(formatted));
                    Assert.Contains("v0", formatted);
                }
            }
        }
    }

    [Fact]
    public void AllNonEnglishLanguagesContainGenuineTranslationsAndExpectedScripts()
    {
        IReadOnlyDictionary<string, string> en = AppLocalization.GetLanguageDictionary("en");

        foreach (string code in ExpectedCodes.Where(c => c != "en"))
        {
            IReadOnlyDictionary<string, string> dict = AppLocalization.GetLanguageDictionary(code);
            int translated = en.Keys.Count(k => !string.Equals(dict[k], en[k], StringComparison.Ordinal));
            double ratio = (double)translated / en.Count;
            Assert.True(ratio >= 0.85, $"Language '{code}' translation ratio too low: {ratio:P1} ({translated}/{en.Count})");
        }

        // Script sanity checks for CJK languages
        string zhJoined = string.Concat(AppLocalization.GetLanguageDictionary("zh").Values);
        string koJoined = string.Concat(AppLocalization.GetLanguageDictionary("ko").Values);
        string jaJoined = string.Concat(AppLocalization.GetLanguageDictionary("ja").Values);

        Assert.True(zhJoined.Any(c => c is >= '\u4E00' and <= '\u9FFF'), "Mandarin localization must contain Han characters.");
        Assert.True(koJoined.Any(c => c is >= '\uAC00' and <= '\uD7AF'), "Korean localization must contain Hangul characters.");
        Assert.True(jaJoined.Any(c => c is >= '\u3040' and <= '\u30FF'), "Japanese localization must contain Hiragana/Katakana characters.");
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("en-US", "en")]
    [InlineData("es-MX", "es")]
    [InlineData("fr_CA", "fr")]
    [InlineData("de-DE", "de")]
    [InlineData("it-IT", "it")]
    [InlineData("pt-BR", "pt")]
    [InlineData("zh-CN", "zh")]
    [InlineData("zh-Hans-SG", "zh")]
    [InlineData("ko-KR", "ko")]
    [InlineData("ja-JP", "ja")]
    [InlineData("xx-INVALID", "en")]
    [InlineData("", "en")]
    public void NormalizeLanguageHandlesRegionalAndUnknownCodes(string input, string expected)
    {
        Assert.Equal(expected, AppLocalization.NormalizeLanguage(input));
    }

    [Fact]
    public void SettingsStoreRoundTripsLanguageAndAccessibilitySettings()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"ps5dt_a11y_{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                Language = "ja-JP",
                ThemeMode = "light",
                ReduceMotion = true,
                TextScalePercent = 115,
                HighContrastFocus = true,
                ShowKeyboardHints = false,
                AutoProbeOnStartup = false
            };
            SettingsStore.SaveSettings(settings, tmp);

            AppSettings loaded = SettingsStore.LoadSettings(tmp);
            Assert.Equal("ja", loaded.Language);
            Assert.Equal("light", loaded.ThemeMode);
            Assert.True(loaded.ReduceMotion);
            Assert.Equal(115, loaded.TextScalePercent);
            Assert.True(loaded.HighContrastFocus);
            Assert.False(loaded.ShowKeyboardHints);
            Assert.False(loaded.AutoProbeOnStartup);

            // Invalid values sanitize safely
            var bad = new AppSettings
            {
                Language = "zz",
                ThemeMode = "neon",
                TextScalePercent = 999
            };
            SettingsStore.SaveSettings(bad, tmp);
            AppSettings sanitized = SettingsStore.LoadSettings(tmp);
            Assert.Equal("en", sanitized.Language);
            Assert.Equal("dark", sanitized.ThemeMode);
            Assert.Equal(130, sanitized.TextScalePercent);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
        }
    }
}
