using System.Text;
using PS5DebugToast.Core;
using Xunit;

namespace PS5DebugToast.Tests;

public sealed class SecurityGuardTests
{
    [Theory]
    [InlineData("http://127.0.0.1:19113", false, true)]
    [InlineData("http://localhost:19113", false, true)]
    [InlineData("http://loopback:19113", false, false)] // SSRF bypass blocked
    [InlineData("http://198.51.100.50:19113", false, false)]
    [InlineData("http://198.51.100.50:19113", true, true)]
    [InlineData("http://169.254.169.254/latest", true, false)] // cloud metadata blocked
    [InlineData("http://8.8.8.8:19113", true, false)] // public IP blocked under Allow LAN
    [InlineData("http://user:pass@127.0.0.1:19113", false, false)]
    [InlineData("http://127.0.0.1:19113?foo=bar", false, false)]
    [InlineData("http://127.0.0.1:19113#frag", false, false)]
    [InlineData("file:///etc/passwd", false, false)]
    public void ValidateEngineUrl_EnforcesRules(string url, bool allowLan, bool expected)
    {
        Assert.Equal(expected, SecurityGuard.ValidateEngineUrl(url, allowLan, out _, out _));
    }

    [Theory]
    [InlineData("192.0.2.10", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("[::1]", true)]
    [InlineData("ps5-dev.local", true)]
    [InlineData("12345", false)] // integer shorthand rejected
    [InlineData("0.0.0.0", false)]
    [InlineData("255.255.255.255", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("192.0.2.10/evil", false)]
    [InlineData("-bad.local", false)]
    [InlineData("a..b", false)]
    public void ValidateConsoleHost_EnforcesRules(string host, bool expected)
    {
        Assert.Equal(expected, SecurityGuard.ValidateConsoleHost(host, out _, out _));
    }

    [Theory]
    [InlineData("cxml://psnotification/tex_default_icon_trophy", true)]
    [InlineData("CXML://psnotification/tex_icon_system", true)]
    [InlineData("cxml://psnotification/../../etc/passwd", false)]
    [InlineData("file:///data/ps5toast/icon.png", true)]
    [InlineData("file:///data/../../system/priv/a.png", false)]
    [InlineData("file:///data/%2e%2e/secret.png", false)]
    [InlineData("https://example.com/icon.png", true)]
    [InlineData("https://user:pass@example.com/icon.png", false)]
    [InlineData("javascript:alert(1)", false)]
    public void ValidateIconUri_EnforcesRules(string uri, bool expected)
    {
        Assert.Equal(expected, SecurityGuard.ValidateIconUri(uri, out _, out _));
    }

    [Theory]
    [InlineData("pssettings:play?function=debug_settings", true)]
    [InlineData("PSGAMEHUB:main?titleId=PPSA01234", true)]
    [InlineData("psgm:play?id=PPSA01234", true)]
    [InlineData("pssettings:", false)]
    [InlineData("javascript:evil()", false)]
    [InlineData("https://example.com/x\"y", false)]
    public void ValidateActionUrl_EnforcesRules(string url, bool expected)
    {
        Assert.Equal(expected, SecurityGuard.ValidateActionUrl(url, out _, out _));
    }

    [Fact]
    public void TruncateUtf8Bytes_NeverSlicesMultiByteChar()
    {
        byte[] result = SecurityGuard.TruncateUtf8Bytes("Hi \U0001F3C6!", 5);
        Assert.Equal(3, result.Length);
        Assert.Equal("Hi ", Encoding.UTF8.GetString(result));
    }

    [Fact]
    public void SanitizeText_DropsLoneHighSurrogateAtLimit()
    {
        string input = "ab\U0001F3C6"; // length 4 (high surrogate at index 2)
        string cleaned = SecurityGuard.SanitizeText(input, 3);
        Assert.Equal("ab", cleaned);
    }

    [Fact]
    public void ExpandDynamicTokens_IsSinglePass()
    {
        string expanded = SecurityGuard.ExpandDynamicTokens("{console}@{ip}", "Console-{ip}", "192.0.2.10");
        Assert.Equal("Console-{ip}@192.0.2.10", expanded);
    }
}
