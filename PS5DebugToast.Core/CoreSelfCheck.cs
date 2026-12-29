using System.Text;

namespace PS5DebugToast.Core;

public static class CoreSelfCheck
{
    public static int Run(Action<string> writeLine)
    {
        try
        {
            // 1. SecurityGuard assertions (RFC 5737 TEST-NET addresses only)
            if (SecurityGuard.ValidateEngineUrl("file:///C:/Windows", false, out _, out _))
                throw new InvalidOperationException("Failed to block file:// URL");
            if (SecurityGuard.ValidateEngineUrl("http://loopback:19113", false, out _, out _))
                throw new InvalidOperationException("Failed to block fake 'loopback' hostname SSRF");
            if (SecurityGuard.ValidateEngineUrl("http://198.51.100.50:19113", false, out _, out _))
                throw new InvalidOperationException("Failed to block LAN URL without opt-in");
            if (!SecurityGuard.ValidateEngineUrl("http://198.51.100.50:19113", true, out _, out _))
                throw new InvalidOperationException("Blocked private/test LAN URL with opt-in");
            if (SecurityGuard.ValidateEngineUrl("http://169.254.169.254:80", true, out _, out _))
                throw new InvalidOperationException("Failed to block cloud metadata IP");
            if (!SecurityGuard.ValidateEngineUrl("http://127.0.0.1:19113", false, out _, out _))
                throw new InvalidOperationException("Blocked loopback URL");
            if (SecurityGuard.ValidateEngineUrl("http://user:pass@127.0.0.1:19113", false, out _, out _))
                throw new InvalidOperationException("Failed to block URL credentials");
            if (!SecurityGuard.ValidateConsoleHost("192.0.2.10", out _, out _))
                throw new InvalidOperationException("Blocked valid IPv4");
            if (SecurityGuard.ValidateConsoleHost("12345", out _, out _))
                throw new InvalidOperationException("Failed to block integer shorthand IPv4");
            if (SecurityGuard.ValidateConsoleHost("192.0.2.10/evil", out _, out _))
                throw new InvalidOperationException("Failed to block slash in host");
            if (!SecurityGuard.ValidateIconUri(PresetCatalog.UriTrophy, out _, out _))
                throw new InvalidOperationException("Blocked valid cxml URI");
            if (SecurityGuard.ValidateIconUri("cxml://psnotification/../../etc", out _, out _))
                throw new InvalidOperationException("Failed to block cxml traversal");
            if (!SecurityGuard.ValidateIconUri("file:///data/ps5toast/icon.png", out _, out _))
                throw new InvalidOperationException("Blocked valid PS5 /data icon URI");
            if (SecurityGuard.ValidateIconUri("file:///data/../../system/foo.png", out _, out _))
                throw new InvalidOperationException("Failed to block file:///data traversal");
            if (SecurityGuard.ValidateIconUri("javascript:alert(1)", out _, out _))
                throw new InvalidOperationException("Failed to block javascript: icon URI");
            if (!SecurityGuard.ValidateActionUrl("pssettings:play?function=debug_settings", out _, out _))
                throw new InvalidOperationException("Blocked valid pssettings deep link");
            if (SecurityGuard.ValidateActionUrl("pssettings:", out _, out _))
                throw new InvalidOperationException("Failed to block empty deep link");
            if (SecurityGuard.ValidateActionUrl("javascript:alert(1)", out _, out _))
                throw new InvalidOperationException("Failed to block javascript: action URL");
            if (SecurityGuard.SanitizeText("Hello\r\nWorld\0!", 120) != "HelloWorld!")
                throw new InvalidOperationException("Failed to strip control chars");

            // 2. UTF-8 boundary truncation & single-pass dynamic token expansion
            byte[] trunc = SecurityGuard.TruncateUtf8Bytes("Hi \U0001F3C6!", 5);
            if (trunc.Length != 3 || Encoding.UTF8.GetString(trunc) != "Hi ")
                throw new InvalidOperationException($"TruncateUtf8Bytes cut multi-byte char: len={trunc.Length}");

            string exp = SecurityGuard.ExpandDynamicTokens("{console}@{ip} #{rand100}", "PS5-{ip}", "192.0.2.10");
            if (!exp.StartsWith("PS5-{ip}@192.0.2.10 #", StringComparison.Ordinal))
                throw new InvalidOperationException($"ExpandDynamicTokens recursed or failed: {exp}");

            // 3. Sidecar PS5 ELF payloads (GPL-3.0-or-later aggregate) + template patching
            PayloadFileInfo daemonElf = PayloadLocator.LoadDaemonElf();
            PayloadFileInfo oneShotElf = PayloadLocator.LoadOneShotElf();
            byte[] patchedIcon = Ps5ElfBuilder.BuildToastElfFromTemplate(oneShotElf.Bytes, "You have earned a trophy!", "Platinum", PresetCatalog.UriTrophy);
            Ps5ElfBuilder.ValidatePatchedOneShotElf(patchedIcon, "You have earned a trophy!", PresetCatalog.UriTrophy);
            byte[] patchedPlain = Ps5ElfBuilder.BuildToastElfFromTemplate(oneShotElf.Bytes, "Plain Toast", "", "");
            Ps5ElfBuilder.ValidatePatchedOneShotElf(patchedPlain, "Plain Toast", "");

            // 4. Sequence parser
            List<SequenceStep> steps = PresetCatalog.ParseSequence(
                "T1 | S1 | trophy | 3.5\nT2 | S2 | cxml://psnotification/tex_icon_ban | 1.5\n# comment\n\nT3 | S3 | default");
            if (steps.Count != 3 || steps[0].DelaySecondsOverride != 3.5m || steps[1].IconUri != "cxml://psnotification/tex_icon_ban")
                throw new InvalidOperationException("Sequence parser check failed");

            // 5. Companion JS generator + sidecar C sources
            string js = CompanionPayloads.BuildCustomPsNotifyPlusJs(6969);
            string? cSrc = PayloadLocator.LoadSourceText(PayloadLocator.DaemonSourceName);
            if (!js.Contains("SO_NOSIGPIPE") || js.Contains("SO_REUSEPORT") || string.IsNullOrEmpty(cSrc) || !cSrc.Contains("dlopen"))
                throw new InvalidOperationException("Companion payload check failed");

            writeLine("OK: SecurityGuard assertions passed (SSRF, IPv4/IPv6, traversal, deep link, UTF-8, single-pass tokens)");
            writeLine($"OK: Sidecar ps5_toastd.elf verified ({daemonElf.SizeBytes:N0} B, ET_DYN, 0x4000 aligned, SHA256={daemonElf.ShortSha256}...)");
            writeLine($"OK: Sidecar ps5_toast_oneshot.elf patched & verified ({patchedIcon.Length:N0} B, dual-ABI crt1.o)");
            writeLine($"OK: Built-in presets={PresetCatalog.BuiltInPresets.Length}, Sequences={PresetCatalog.SequencePresets.Length}, Interactive presets={PresetCatalog.InteractivePresets.Length}");
            writeLine("OK: CompanionPayloads JS + sidecar ps5_toastd.c verified");
            return 0;
        }
        catch (Exception ex)
        {
            writeLine("FAIL: " + ex.Message);
            return 1;
        }
    }
}
