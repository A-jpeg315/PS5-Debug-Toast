using System.Text;

namespace PS5DebugToast.Core;

/// <summary>
/// Builds dual-ABI one-shot PS5 notification ELF payloads by cloning and patching
/// the SDK-compiled GPLv3 template (ps5_toast_oneshot.elf), which uses crt1.o to
/// support BOTH legacy :9020 (sceKernelDlsym) AND modern :9021 (getpid + kernel R/W) loaders.
/// </summary>
public static class Ps5ElfBuilder
{
    public const int PageAlign = 0x4000;
    public const int OrbisRequestSize = 0xC30;
    public const int OneShotHeaderSize = 0x18; // magic[16] + version(4) + reserved(4)
    public const int OneShotBlockSize = OneShotHeaderSize + OrbisRequestSize; // 0xC48

    private static readonly byte[] OneShotMagic = Encoding.ASCII.GetBytes("PS5TOAST_1SHOT!\0");

    public static byte[] BuildToastElf(string title, string? subtitle, string? iconUri)
    {
        PayloadFileInfo template = PayloadLocator.LoadOneShotElf();
        return BuildToastElfFromTemplate(template.Bytes, title, subtitle, iconUri);
    }

    public static byte[] BuildToastElfFromTemplate(byte[] templateElf, string title, string? subtitle, string? iconUri)
    {
        ValidatePs5ElfHeader(templateElf, "ps5_toast_oneshot.elf");

        string cleanTitle = SecurityGuard.SanitizeText(title, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(cleanTitle))
        {
            throw new ArgumentException("Toast title cannot be empty.");
        }
        string cleanSub = SecurityGuard.SanitizeText(subtitle, SecurityGuard.MaxSubtitleLength);
        string messageText = string.IsNullOrEmpty(cleanSub) ? cleanTitle : $"{cleanTitle}\n{cleanSub}";

        string cleanIcon = string.Empty;
        if (!string.IsNullOrEmpty(iconUri) && !SecurityGuard.ValidateIconUri(iconUri, out cleanIcon, out string err))
        {
            throw new ArgumentException(err);
        }
        bool hasIcon = !string.IsNullOrEmpty(cleanIcon);

        int magicOffset = FindMagicOffset(templateElf);
        if (magicOffset < 0 || magicOffset + OneShotBlockSize > templateElf.Length)
        {
            throw new InvalidDataException("ps5_toast_oneshot.elf is missing a valid PS5TOAST_1SHOT! patch block.");
        }

        uint blockVersion = ReadUInt32(templateElf, magicOffset + 16);
        if (blockVersion != 1)
        {
            throw new InvalidDataException($"Unsupported ps5_toast_oneshot.elf block version: {blockVersion}");
        }

        byte[] elf = (byte[])templateElf.Clone();
        int reqOff = magicOffset + OneShotHeaderSize;

        // Zero entire 0xC30-byte OrbisNotificationRequest before populating
        Array.Clear(elf, reqOff, OrbisRequestSize);
        WriteUInt32(elf, reqOff + 0x10, 0xFFFFFFFF); // target_id = -1
        elf[reqOff + 0x2C] = (byte)(hasIcon ? 1 : 0);

        byte[] msgBytes = SecurityGuard.TruncateUtf8Bytes(messageText, SecurityGuard.MaxMessageUtf8Bytes);
        Buffer.BlockCopy(msgBytes, 0, elf, reqOff + 0x2D, msgBytes.Length);

        if (hasIcon)
        {
            byte[] uriBytes = SecurityGuard.TruncateUtf8Bytes(cleanIcon, SecurityGuard.MaxIconUriUtf8Bytes);
            Buffer.BlockCopy(uriBytes, 0, elf, reqOff + 0x42D, uriBytes.Length);
        }

        return elf;
    }

    public static void ValidatePatchedOneShotElf(byte[] elf, string expectedTitle, string? expectedIconUri)
    {
        ValidatePs5ElfHeader(elf, "patched oneshot ELF");
        int magicOffset = FindMagicOffset(elf);
        if (magicOffset < 0 || magicOffset + OneShotBlockSize > elf.Length)
        {
            throw new InvalidDataException("Patched ELF missing PS5TOAST_1SHOT! block.");
        }
        int reqOff = magicOffset + OneShotHeaderSize;
        if (ReadUInt32(elf, reqOff + 0x10) != 0xFFFFFFFF)
        {
            throw new InvalidDataException("OrbisNotificationRequest target_id is not -1.");
        }
        bool expectIcon = !string.IsNullOrEmpty(expectedIconUri);
        if (elf[reqOff + 0x2C] != (byte)(expectIcon ? 1 : 0))
        {
            throw new InvalidDataException("OrbisNotificationRequest use_icon_image_uri mismatch.");
        }
        string msg = ReadUtf8Z(elf, reqOff + 0x2D, 1024);
        if (!msg.StartsWith(expectedTitle, StringComparison.Ordinal))
        {
            throw new InvalidDataException("OrbisNotificationRequest message mismatch.");
        }
        if (expectIcon)
        {
            string uri = ReadUtf8Z(elf, reqOff + 0x42D, 1024);
            if (!string.Equals(uri, expectedIconUri, StringComparison.Ordinal))
            {
                throw new InvalidDataException("OrbisNotificationRequest uri mismatch.");
            }
        }
    }

    public static void ValidatePs5ElfHeader(byte[] elf, string label)
    {
        if (elf.Length < 120)
        {
            throw new InvalidDataException($"{label} is too small ({elf.Length} bytes).");
        }
        if (elf[0] != 0x7F || elf[1] != (byte)'E' || elf[2] != (byte)'L' || elf[3] != (byte)'F')
        {
            throw new InvalidDataException($"{label} missing ELF magic header.");
        }
        if (elf[4] != 2 || elf[5] != 1)
        {
            throw new InvalidDataException($"{label} is not ELF64 little-endian.");
        }
        ushort eType = ReadUInt16(elf, 16);
        ushort eMachine = ReadUInt16(elf, 18);
        if (eType != 3 || eMachine != 62)
        {
            throw new InvalidDataException($"{label} must be ET_DYN (3) EM_X86_64 (62); got type={eType} machine={eMachine}.");
        }

        ulong phoff = ReadUInt64(elf, 32);
        ushort phentsize = ReadUInt16(elf, 54);
        ushort phnum = ReadUInt16(elf, 56);
        if (phentsize < 56 || phnum == 0 || phoff > (ulong)elf.Length)
        {
            throw new InvalidDataException($"{label} has invalid program header table.");
        }

        ulong fileLen = (ulong)elf.Length;
        int ptLoadCount = 0;
        var loadRanges = new List<(ulong StartPage, ulong EndPage)>();
        for (int i = 0; i < phnum; i++)
        {
            ulong uoff = phoff + (ulong)i * phentsize;
            if (uoff > fileLen - 56)
            {
                throw new InvalidDataException($"{label} program header[{i}] out of bounds.");
            }
            int off = (int)uoff;
            if (ReadUInt32(elf, off) == 1) // PT_LOAD
            {
                ulong pOffset = ReadUInt64(elf, off + 8);
                ulong pVaddr = ReadUInt64(elf, off + 16);
                ulong pFilesz = ReadUInt64(elf, off + 32);
                ulong pMemsz = ReadUInt64(elf, off + 40);
                ulong align = ReadUInt64(elf, off + 48);

                if (pFilesz > fileLen || pOffset > fileLen - pFilesz)
                {
                    throw new InvalidDataException($"{label} PT_LOAD[{ptLoadCount}] exceeds file bounds.");
                }
                if (pMemsz < pFilesz)
                {
                    throw new InvalidDataException($"{label} PT_LOAD[{ptLoadCount}] memsz < filesz.");
                }
                if (align < PageAlign || (align & (align - 1)) != 0 || (align & (PageAlign - 1)) != 0)
                {
                    throw new InvalidDataException($"{label} PT_LOAD[{ptLoadCount}] alignment is 0x{align:X}, expected power-of-two multiple of 0x4000.");
                }
                if ((pOffset % align) != (pVaddr % align))
                {
                    throw new InvalidDataException($"{label} PT_LOAD[{ptLoadCount}] violates p_offset % align == p_vaddr % align.");
                }
                if ((pVaddr & (PageAlign - 1)) != 0)
                {
                    throw new InvalidDataException($"{label} PT_LOAD[{ptLoadCount}] vaddr 0x{pVaddr:X} is not 0x4000-page-aligned.");
                }
                ulong startPage = pVaddr >> 14;
                ulong endPage = pMemsz > 0 ? ((pVaddr + pMemsz + (PageAlign - 1)) >> 14) : startPage;
                loadRanges.Add((startPage, endPage));
                ptLoadCount++;
            }
        }
        if (ptLoadCount == 0)
        {
            throw new InvalidDataException($"{label} has no PT_LOAD segments.");
        }
        loadRanges.Sort((a, b) => a.StartPage.CompareTo(b.StartPage));
        for (int i = 1; i < loadRanges.Count; i++)
        {
            if (loadRanges[i - 1].EndPage > loadRanges[i].StartPage)
            {
                throw new InvalidDataException($"{label} PT_LOAD segments overlap on 0x4000 page boundary.");
            }
        }
    }

    private static int FindMagicOffset(byte[] buf)
    {
        ReadOnlySpan<byte> span = buf;
        return span.IndexOf(OneShotMagic);
    }

    private static string ReadUtf8Z(byte[] buf, int offset, int maxLen)
    {
        int len = 0;
        while (len < maxLen && offset + len < buf.Length && buf[offset + len] != 0)
        {
            len++;
        }
        return Encoding.UTF8.GetString(buf, offset, len);
    }

    private static void WriteUInt32(byte[] buf, int off, uint v)
    {
        buf[off] = (byte)(v & 0xFF);
        buf[off + 1] = (byte)((v >> 8) & 0xFF);
        buf[off + 2] = (byte)((v >> 16) & 0xFF);
        buf[off + 3] = (byte)((v >> 24) & 0xFF);
    }

    private static ushort ReadUInt16(byte[] buf, int off) => (ushort)(buf[off] | (buf[off + 1] << 8));
    private static uint ReadUInt32(byte[] buf, int off) => (uint)(buf[off] | (buf[off + 1] << 8) | (buf[off + 2] << 16) | (buf[off + 3] << 24));
    private static ulong ReadUInt64(byte[] buf, int off) => ReadUInt32(buf, off) | ((ulong)ReadUInt32(buf, off + 4) << 32);
}

public static class CompanionPayloads
{
    public static string BuildCustomPsNotifyPlusJs(int port)
    {
        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Port must be between 1 and 65535.");
        }
        return $$"""
            // customPSNotify_plus.js - Generated by PS5 Debug Toast V1.0
            // Fixed: proper UTF-8 decoder, pre-allocated ACK buffers (zero leak), SO_NOSIGPIPE, SO_SNDTIMEO.
            const LISTEN_PORT = {{port}};
            const MAX_READ_BYTES = 8192;
            const SYSCALL = { read: 3n, write: 4n, close: 6n, accept: 30n, socket: 97n, bind: 104n, setsockopt: 105n, listen: 106n };
            const SOL_SOCKET = 0xffffn, SO_REUSEADDR = 0x4n, SO_NOSIGPIPE = 0x800n, SO_RCVTIMEO = 0x1006n, SO_SNDTIMEO = 0x1005n;
            const READ_BUF = malloc(MAX_READ_BYTES);
            const TV = malloc(16); write32(TV, 5n); write32(TV + 4n, 0n); write32(TV + 8n, 0n); write32(TV + 12n, 0n);
            const ACK_ICON_STR = '{"ok":true,"icon":true}\n';
            const ACK_TEXT_STR = '{"ok":true,"icon":false}\n';
            const ACK_ICON_BUF = alloc_string(ACK_ICON_STR);
            const ACK_TEXT_BUF = alloc_string(ACK_TEXT_STR);
            function sockaddr(p) {
              const sa = malloc(16); for (let i = 0n; i < 16n; i++) write8(sa + i, 0n);
              write8(sa, 16n); write8(sa + 1n, 2n); write8(sa + 2n, BigInt((p >> 8) & 0xff)); write8(sa + 3n, BigInt(p & 0xff));
              return sa;
            }
            function decodeUtf8(bytes) {
              let out = '', i = 0;
              while (i < bytes.length) {
                const b = bytes[i];
                if (b < 0x80) { out += String.fromCharCode(b); i += 1; }
                else if ((b & 0xE0) === 0xC0 && i + 1 < bytes.length) { out += String.fromCharCode(((b & 0x1F) << 6) | (bytes[i + 1] & 0x3F)); i += 2; }
                else if ((b & 0xF0) === 0xE0 && i + 2 < bytes.length) { out += String.fromCharCode(((b & 0x0F) << 12) | ((bytes[i + 1] & 0x3F) << 6) | (bytes[i + 2] & 0x3F)); i += 3; }
                else if ((b & 0xF8) === 0xF0 && i + 3 < bytes.length) {
                  const cp = ((b & 0x07) << 18) | ((bytes[i + 1] & 0x3F) << 12) | ((bytes[i + 2] & 0x3F) << 6) | (bytes[i + 3] & 0x3F);
                  const o = cp - 0x10000; out += String.fromCharCode(0xD800 + (o >> 10), 0xDC00 + (o & 0x3FF)); i += 4;
                } else { i += 1; }
              }
              return out;
            }
            function readLine(fd) {
              const bytes = [];
              while (bytes.length < MAX_READ_BYTES) {
                const n = Number(syscall(SYSCALL.read, fd, READ_BUF, BigInt(MAX_READ_BYTES - bytes.length)));
                if (n <= 0) break;
                for (let i = 0; i < n; i++) {
                  const b = Number(read8(READ_BUF + BigInt(i)));
                  if (b === 0x0A) return decodeUtf8(bytes).trim();
                  if (b !== 0x00) bytes.push(b);
                }
              }
              return decodeUtf8(bytes).trim();
            }
            function main() {
              const srv = syscall(SYSCALL.socket, 2n, 1n, 0n);
              if (Number(srv) < 0) return;
              const one = malloc(4); write32(one, 1n);
              syscall(SYSCALL.setsockopt, srv, SOL_SOCKET, SO_REUSEADDR, one, 4n);
              syscall(SYSCALL.setsockopt, srv, SOL_SOCKET, SO_NOSIGPIPE, one, 4n);
              if (Number(syscall(SYSCALL.bind, srv, sockaddr(LISTEN_PORT), 16n)) < 0) return;
              if (Number(syscall(SYSCALL.listen, srv, 8n)) < 0) return;
              send_notification('CustomPSNotify+ listening on :' + LISTEN_PORT);
              while (true) {
                const cli = syscall(SYSCALL.accept, srv, 0n, 0n);
                if (Number(cli) < 0) continue;
                syscall(SYSCALL.setsockopt, cli, SOL_SOCKET, SO_NOSIGPIPE, one, 4n);
                syscall(SYSCALL.setsockopt, cli, SOL_SOCKET, SO_RCVTIMEO, TV, 16n);
                syscall(SYSCALL.setsockopt, cli, SOL_SOCKET, SO_SNDTIMEO, TV, 16n);
                try {
                  const raw = readLine(cli);
                  if (raw.length > 0) {
                    const p = JSON.parse(raw);
                    const msg = String(p.message || '');
                    const sub = String(p.subMessage || '');
                    const icon = String(p.icon || '');
                    const safeIcon = /^(cxml:\/\/psnotification\/[A-Za-z0-9_.-]+|file:\/\/\/data\/|https?:\/\/)/i.test(icon) && !icon.includes('..') ? icon : '';
                    const body = sub ? (msg + '\n' + sub) : msg;
                    if (typeof send_notification_icon === 'function' && safeIcon) {
                      send_notification_icon(body, safeIcon);
                      syscall(SYSCALL.write, cli, ACK_ICON_BUF, BigInt(ACK_ICON_STR.length));
                    } else {
                      send_notification(body);
                      syscall(SYSCALL.write, cli, ACK_TEXT_BUF, BigInt(ACK_TEXT_STR.length));
                    }
                  }
                } catch (_) {}
                try { syscall(SYSCALL.close, cli); } catch (_) {}
              }
            }
            main();
            """;
    }

    public static string? TryLoadEmbeddedSource(string fileName) => PayloadLocator.LoadSourceText(fileName);
}
