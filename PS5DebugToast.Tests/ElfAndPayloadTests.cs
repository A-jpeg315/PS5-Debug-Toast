using PS5DebugToast.Core;
using Xunit;

namespace PS5DebugToast.Tests;

public sealed class ElfAndPayloadTests
{
    [Fact]
    public void SidecarDaemonElf_IsValidPs5Elf64Pie()
    {
        PayloadFileInfo info = PayloadLocator.LoadDaemonElf();
        Assert.True(info.SizeBytes > 10_000);
        Assert.Equal(64, info.Sha256.Length);
        Assert.Matches(@"^\d+\.\d KB \([\d,]+ B\)$", info.SizeFormatted);
        Ps5ElfBuilder.ValidatePs5ElfHeader(info.Bytes, "ps5_toastd.elf");
    }

    [Fact]
    public void SidecarOneShotElf_PatchesIconAndPlainCleanly()
    {
        PayloadFileInfo info = PayloadLocator.LoadOneShotElf();
        byte[] withIcon = Ps5ElfBuilder.BuildToastElfFromTemplate(info.Bytes, "Trophy Unlocked", "Platinum!", PresetCatalog.UriTrophy);
        Ps5ElfBuilder.ValidatePatchedOneShotElf(withIcon, "Trophy Unlocked", PresetCatalog.UriTrophy);
        Assert.Equal(info.SizeBytes, withIcon.Length);

        byte[] plain = Ps5ElfBuilder.BuildToastElfFromTemplate(info.Bytes, "Plain Test", "Body", string.Empty);
        Ps5ElfBuilder.ValidatePatchedOneShotElf(plain, "Plain Test", string.Empty);
    }

    [Fact]
    public void ValidatePs5ElfHeader_RejectsPhoffOverflow()
    {
        byte[] bad = new byte[256];
        bad[0] = 0x7F;
        bad[1] = (byte)'E';
        bad[2] = (byte)'L';
        bad[3] = (byte)'F';
        bad[4] = 2;
        bad[5] = 1;
        bad[16] = 3; // ET_DYN
        bad[18] = 62; // EM_X86_64
        // e_phoff = 0xFFFFFFFFFFFFFFC0
        for (int i = 32; i < 40; i++) bad[i] = 0xFF;
        bad[32] = 0xC0;
        bad[54] = 56;
        bad[56] = 1;

        Assert.Throws<InvalidDataException>(() => Ps5ElfBuilder.ValidatePs5ElfHeader(bad, "malformed"));
    }

    [Fact]
    public void SidecarElfs_IncludeFw1440And1442Support()
    {
        byte[][] fwImmediates =
        [
            [0x00, 0x00, 0x23, 0x14], // 0x14230000 (FW 14.23)
            [0x00, 0x00, 0x40, 0x14], // 0x14400000 (FW 14.40)
            [0x00, 0x00, 0x42, 0x14]  // 0x14420000 (FW 14.42)
        ];

        foreach (PayloadFileInfo info in new[] { PayloadLocator.LoadDaemonElf(), PayloadLocator.LoadOneShotElf() })
        {
            foreach (byte[] needle in fwImmediates)
            {
                Assert.True(
                    info.Bytes.AsSpan().IndexOf(needle) >= 0,
                    $"{info.FileName} is missing little-endian firmware check {BitConverter.ToString(needle)}");
            }
        }
    }

    [Fact]
    public void CompanionJs_HasFixesAndNoReusePort()
    {
        string js = CompanionPayloads.BuildCustomPsNotifyPlusJs(6969);
        Assert.Contains("SO_NOSIGPIPE", js);
        Assert.Contains("ACK_ICON_BUF", js);
        Assert.DoesNotContain("SO_REUSEPORT", js);
    }

    [Fact]
    public void PayloadLocator_SearchesParentPayloadsDirectory()
    {
        string expected = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "payloads"));
        string[] dirs = PayloadLocator.GetSearchDirectories().ToArray();
        Assert.Contains(dirs, d => string.Equals(
            Path.GetFullPath(d),
            expected,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));
    }

    [Fact]
    public void PayloadLocator_RespectsPayloadDirEnvOverride()
    {
        string? prev = Environment.GetEnvironmentVariable("PS5DEBUGTOAST_PAYLOAD_DIR");
        string fakeDir = Path.Combine(Path.GetTempPath(), "ps5dt_env_override_test");
        try
        {
            Environment.SetEnvironmentVariable("PS5DEBUGTOAST_PAYLOAD_DIR", fakeDir);
            string[] dirs = PayloadLocator.GetSearchDirectories().ToArray();
            Assert.NotEmpty(dirs);
            Assert.Equal(fakeDir, dirs[0]);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PS5DEBUGTOAST_PAYLOAD_DIR", prev);
        }
    }

    [Fact]
    public void PayloadLocator_SearchesXdgDataHomeOnUnix()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string? prev = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        string fakeXdg = Path.Combine(Path.GetTempPath(), "ps5dt_xdg_data_test");
        try
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", fakeXdg);
            string expected = Path.Combine(fakeXdg, "ps5debugtoast", "payloads");
            string[] dirs = PayloadLocator.GetSearchDirectories().ToArray();
            Assert.Contains(expected, dirs);
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", prev);
        }
    }
}
