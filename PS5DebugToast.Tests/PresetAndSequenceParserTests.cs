using PS5DebugToast.Core;
using Xunit;

namespace PS5DebugToast.Tests;

public sealed class PresetAndSequenceParserTests
{
    [Fact]
    public void CatalogCounts_MatchExpected()
    {
        Assert.Equal(56, PresetCatalog.BuiltInPresets.Length);
        Assert.Equal(10, PresetCatalog.SequencePresets.Length);
        Assert.Equal(5, PresetCatalog.InteractivePresets.Length);
        Assert.All(PresetCatalog.IconOptions, o => Assert.False(string.IsNullOrWhiteSpace(o.LucideKey)));
    }

    [Fact]
    public void ParseSequence_HandlesCommentsOverridesAndCaps()
    {
        string script = string.Join("\n",
            "# comment",
            "T1 | S1 | trophy | 0.1",
            "T2 | S2 | cxml://psnotification/tex_icon_ban | 999",
            "T3 | S3 | javascript:evil");
        List<SequenceStep> steps = PresetCatalog.ParseSequence(script);
        Assert.Equal(3, steps.Count);
        Assert.Equal(PresetCatalog.MinSequenceDelaySeconds, steps[0].DelaySecondsOverride);
        Assert.Equal(PresetCatalog.MaxSequenceDelaySeconds, steps[1].DelaySecondsOverride);
        Assert.Equal("default", steps[2].IconKey);
        Assert.Equal(string.Empty, steps[2].IconUri);

        string huge = string.Join("\n", Enumerable.Range(0, 300).Select(i => $"Step {i} | Body | default"));
        Assert.Equal(SecurityGuard.MaxSequenceSteps, PresetCatalog.ParseSequence(huge).Count);
    }
}
