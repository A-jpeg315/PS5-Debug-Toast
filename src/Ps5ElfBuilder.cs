using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PS5DebugToast
{
    /// <summary>
    /// Synthesizes a standalone 8,704-byte (0x2200) x86-64 ET_DYN ELF payload
    /// compatible with ps5-payload-dev/elfldr (:9021 / :9020) and PS5 16 KiB pages.
    /// Calls sceKernelSendNotificationRequest(0, &OrbisNotificationRequest, 0xC30, 0)
    /// with target_id = -1 and use_icon_image_uri = 1 so native cxml:// icons render!
    /// </summary>
    internal static class Ps5ElfBuilder
    {
        public const int ElfTotalSize = 0x2200;
        public const int TextFileOffset = 0x0000;
        public const int EntryVaddr = 0x0100;
        public const int DataFileOffset = 0x1000;
        public const int DataVaddr = 0x4000;
        public const int ShstrtabFileOffset = 0x2000;
        public const int ShdrFileOffset = 0x2100;
        public const int PageAlign = 0x4000;
        public const int OrbisRequestSize = 0xC30;

        // Data segment virtual addresses (file offset = DataFileOffset + (vaddr - DataVaddr))
        private const uint AddrFnNotify = DataVaddr + 0x0000;
        private const uint AddrFnWrite = DataVaddr + 0x0008;
        private const uint AddrFnDlsymChk = DataVaddr + 0x0010;
        private const uint AddrFnExit = DataVaddr + 0x0018;

        private const uint AddrStrNotify = DataVaddr + 0x0020;     // "sceKernelSendNotificationRequest\0"
        private const uint AddrStrWrite = DataVaddr + 0x0048;      // "write\0"
        private const uint AddrStrDlsym = DataVaddr + 0x0050;      // "sceKernelDlsym\0"
        private const uint AddrStrExit = DataVaddr + 0x0060;       // "exit\0"
        private const uint AddrStrUnderExit = DataVaddr + 0x0068;  // "_exit\0"
        private const uint AddrStrAck = DataVaddr + 0x0070;        // "{\"ok\":true,\"mode\":\"elfldr\"}\n\0"
        private const uint AddrOrbisReq = DataVaddr + 0x0100;      // 0xC30 bytes (0x4100..0x4D2F)

        private const string AckText = "{\"ok\":true,\"mode\":\"elfldr\"}\n";

        private sealed class X64Emitter
        {
            private readonly uint _baseVaddr;
            private readonly List<byte> _code = new List<byte>();
            private readonly Dictionary<string, uint> _labels = new Dictionary<string, uint>(StringComparer.Ordinal);
            private readonly List<KeyValuePair<int, string>> _fixups = new List<KeyValuePair<int, string>>();

            public X64Emitter(uint baseVaddr)
            {
                _baseVaddr = baseVaddr;
            }

            public uint CurrentVaddr
            {
                get { return _baseVaddr + (uint)_code.Count; }
            }

            public void Emit(params byte[] bytes)
            {
                for (int i = 0; i < bytes.Length; i++)
                {
                    _code.Add(bytes[i]);
                }
            }

            public void EmitUInt32(uint value)
            {
                _code.Add((byte)(value & 0xFF));
                _code.Add((byte)((value >> 8) & 0xFF));
                _code.Add((byte)((value >> 16) & 0xFF));
                _code.Add((byte)((value >> 24) & 0xFF));
            }

            public void Mark(string label)
            {
                _labels[label] = CurrentVaddr;
            }

            private void EmitRipDisp32(uint targetVaddr)
            {
                uint nextRip = CurrentVaddr + 4;
                int disp = unchecked((int)(targetVaddr - nextRip));
                EmitUInt32(unchecked((uint)disp));
            }

            public void EmitLeaRip(int regIndex, uint targetVaddr)
            {
                byte rex = (byte)(0x48 | ((regIndex >= 8) ? 0x04 : 0x00));
                byte modrm = (byte)(0x05 | ((regIndex & 7) << 3));
                Emit(rex, 0x8D, modrm);
                EmitRipDisp32(targetVaddr);
            }

            public void EmitMovRegFromRip64(int regIndex, uint targetVaddr)
            {
                byte rex = (byte)(0x48 | ((regIndex >= 8) ? 0x04 : 0x00));
                byte modrm = (byte)(0x05 | ((regIndex & 7) << 3));
                Emit(rex, 0x8B, modrm);
                EmitRipDisp32(targetVaddr);
            }

            public void EmitMovRegImm32(int regIndex, uint imm32)
            {
                if (regIndex >= 8)
                {
                    Emit(0x41, (byte)(0xB8 + (regIndex & 7)));
                }
                else
                {
                    Emit((byte)(0xB8 + (regIndex & 7)));
                }
                EmitUInt32(imm32);
            }

            public void EmitJe(string label)
            {
                Emit(0x0F, 0x84);
                _fixups.Add(new KeyValuePair<int, string>(_code.Count, label));
                EmitUInt32(0);
            }

            public void EmitJne(string label)
            {
                Emit(0x0F, 0x85);
                _fixups.Add(new KeyValuePair<int, string>(_code.Count, label));
                EmitUInt32(0);
            }

            public void EmitJmp(string label)
            {
                Emit(0xE9);
                _fixups.Add(new KeyValuePair<int, string>(_code.Count, label));
                EmitUInt32(0);
            }

            public byte[] FinalizeCode()
            {
                for (int i = 0; i < _fixups.Count; i++)
                {
                    int patchOffset = _fixups[i].Key;
                    string label = _fixups[i].Value;
                    uint target;
                    if (!_labels.TryGetValue(label, out target))
                    {
                        throw new InvalidOperationException("Unresolved x64 label: " + label);
                    }
                    uint nextRip = _baseVaddr + (uint)patchOffset + 4;
                    int rel = unchecked((int)(target - nextRip));
                    _code[patchOffset + 0] = (byte)(rel & 0xFF);
                    _code[patchOffset + 1] = (byte)((rel >> 8) & 0xFF);
                    _code[patchOffset + 2] = (byte)((rel >> 16) & 0xFF);
                    _code[patchOffset + 3] = (byte)((rel >> 24) & 0xFF);
                }
                return _code.ToArray();
            }
        }

        public static byte[] BuildToastElf(string title, string subtitle, string iconUri)
        {
            string cleanTitle = SecurityGuard.SanitizeText(title, SecurityGuard.MaxTitleLength);
            if (string.IsNullOrEmpty(cleanTitle))
            {
                throw new ArgumentException("Toast title cannot be empty.");
            }
            string cleanSub = SecurityGuard.SanitizeText(subtitle, SecurityGuard.MaxSubtitleLength);
            string messageText = string.IsNullOrEmpty(cleanSub)
                ? cleanTitle
                : (cleanTitle + "\n" + cleanSub);

            string cleanIcon = "";
            if (!string.IsNullOrEmpty(iconUri))
            {
                string err;
                if (!SecurityGuard.ValidateIconUri(iconUri, out cleanIcon, out err))
                {
                    throw new ArgumentException(err);
                }
            }
            bool hasIcon = !string.IsNullOrEmpty(cleanIcon);

            byte[] elf = new byte[ElfTotalSize];

            // ── 1. Elf64_Ehdr (0x0000..0x003F) ───────────────────────────────
            elf[0] = 0x7F;
            elf[1] = (byte)'E';
            elf[2] = (byte)'L';
            elf[3] = (byte)'F';
            elf[4] = 2; // ELFCLASS64
            elf[5] = 1; // ELFDATA2LSB
            elf[6] = 1; // EV_CURRENT
            elf[7] = 9; // ELFOSABI_FREEBSD
            WriteUInt16(elf, 16, 3);              // e_type = ET_DYN
            WriteUInt16(elf, 18, 62);             // e_machine = EM_X86_64
            WriteUInt32(elf, 20, 1);              // e_version = EV_CURRENT
            WriteUInt64(elf, 24, EntryVaddr);     // e_entry
            WriteUInt64(elf, 32, 0x0040);         // e_phoff
            WriteUInt64(elf, 40, ShdrFileOffset); // e_shoff
            WriteUInt32(elf, 48, 0);              // e_flags
            WriteUInt16(elf, 52, 64);             // e_ehsize
            WriteUInt16(elf, 54, 56);             // e_phentsize
            WriteUInt16(elf, 56, 2);              // e_phnum
            WriteUInt16(elf, 58, 64);             // e_shentsize
            WriteUInt16(elf, 60, 4);              // e_shnum
            WriteUInt16(elf, 62, 3);              // e_shstrndx

            // ── 2. Program Headers (0x0040..0x00AF) ──────────────────────────
            // PT_LOAD[0]: .text (R|X)
            WritePhdr(elf, 0x0040, 1, 5, TextFileOffset, 0x0000, 0x0000, 0x1000, PageAlign, PageAlign);
            // PT_LOAD[1]: .data (R|W)
            WritePhdr(elf, 0x0078, 1, 6, DataFileOffset, DataVaddr, DataVaddr, 0x1000, PageAlign, PageAlign);

            // ── 3. Position-Independent x86-64 Code (_start @ 0x0100) ────────
            X64Emitter em = new X64Emitter(EntryVaddr);

            // Prologue: save rbp, rbx, r12; align rsp to 16 bytes for SysV calls
            em.Emit(0x55);             // push rbp
            em.Emit(0x48, 0x89, 0xE5); // mov rbp, rsp
            em.Emit(0x53);             // push rbx
            em.Emit(0x41, 0x54);       // push r12
            em.Emit(0x48, 0x83, 0xE4, 0xF0); // and rsp, -16

            // Guard args (rdi != NULL) and args->sys_dynlib_dlsym (r12 != NULL)
            em.Emit(0x48, 0x85, 0xFF); // test rdi, rdi
            em.EmitJe("epilogue");
            em.Emit(0x48, 0x89, 0xFB); // mov rbx, rdi
            em.Emit(0x4C, 0x8B, 0x23); // mov r12, [rbx]
            em.Emit(0x4D, 0x85, 0xE4); // test r12, r12
            em.EmitJe("epilogue");

            // Resolve sceKernelSendNotificationRequest: try handle 1, fallback 0x2001
            em.EmitMovRegImm32(7, 1);                  // mov edi, 1
            em.EmitLeaRip(6, AddrStrNotify);           // lea rsi, [rip + str_notify]
            em.EmitLeaRip(2, AddrFnNotify);            // lea rdx, [rip + fn_notify]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12
            em.Emit(0x85, 0xC0);                       // test eax, eax
            em.EmitJe("check_notify_ptr");

            em.Mark("try_notify_2001");
            em.EmitMovRegImm32(7, 0x2001);             // mov edi, 0x2001
            em.EmitLeaRip(6, AddrStrNotify);           // lea rsi, [rip + str_notify]
            em.EmitLeaRip(2, AddrFnNotify);            // lea rdx, [rip + fn_notify]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12

            em.Mark("check_notify_ptr");
            em.EmitMovRegFromRip64(0, AddrFnNotify);   // mov rax, [rip + fn_notify]
            em.Emit(0x48, 0x85, 0xC0);                 // test rax, rax
            em.EmitJe("do_write");

            // Call sceKernelSendNotificationRequest(0, &orbis_req, 0xC30, 0)
            em.Emit(0x31, 0xFF);                       // xor edi, edi
            em.EmitLeaRip(6, AddrOrbisReq);            // lea rsi, [rip + orbis_req]
            em.EmitMovRegImm32(2, OrbisRequestSize);   // mov edx, 0xC30
            em.Emit(0x31, 0xC9);                       // xor ecx, ecx
            em.Emit(0xFF, 0xD0);                       // call rax

            // Store return code in *args->payloadout if non-null
            em.Emit(0x48, 0x8B, 0x4B, 0x28);           // mov rcx, [rbx + 0x28]
            em.Emit(0x48, 0x85, 0xC9);                 // test rcx, rcx
            em.EmitJe("do_write");
            em.Emit(0x89, 0x01);                       // mov [rcx], eax

            // Resolve write(1, ack, ackLen) via handle 1, fallback 0x2001
            em.Mark("do_write");
            em.EmitMovRegImm32(7, 1);                  // mov edi, 1
            em.EmitLeaRip(6, AddrStrWrite);            // lea rsi, [rip + str_write]
            em.EmitLeaRip(2, AddrFnWrite);             // lea rdx, [rip + fn_write]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12
            em.Emit(0x85, 0xC0);                       // test eax, eax
            em.EmitJe("check_write_ptr");

            em.EmitMovRegImm32(7, 0x2001);             // mov edi, 0x2001
            em.EmitLeaRip(6, AddrStrWrite);            // lea rsi, [rip + str_write]
            em.EmitLeaRip(2, AddrFnWrite);             // lea rdx, [rip + fn_write]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12

            em.Mark("check_write_ptr");
            em.EmitMovRegFromRip64(0, AddrFnWrite);    // mov rax, [rip + fn_write]
            em.Emit(0x48, 0x85, 0xC0);                 // test rax, rax
            em.EmitJe("check_exit_mode");
            em.EmitMovRegImm32(7, 1);                  // mov edi, 1 (stdout/socket)
            em.EmitLeaRip(6, AddrStrAck);              // lea rsi, [rip + str_ack]
            em.EmitMovRegImm32(2, (uint)Encoding.ASCII.GetByteCount(AckText)); // mov edx, 28
            em.Emit(0xFF, 0xD0);                       // call rax

            // Match ps5-payload-sdk crt.c termination:
            // If dlsym(0x2001, "sceKernelDlsym", &chk) == 0 && chk != 0, we're in a hijacked proc -> just return.
            em.Mark("check_exit_mode");
            em.EmitMovRegImm32(7, 0x2001);             // mov edi, 0x2001
            em.EmitLeaRip(6, AddrStrDlsym);            // lea rsi, [rip + str_dlsym]
            em.EmitLeaRip(2, AddrFnDlsymChk);          // lea rdx, [rip + fn_dlsym_chk]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12
            em.Emit(0x85, 0xC0);                       // test eax, eax
            em.EmitJne("do_exit");
            em.EmitMovRegFromRip64(0, AddrFnDlsymChk); // mov rax, [rip + fn_dlsym_chk]
            em.Emit(0x48, 0x85, 0xC0);                 // test rax, rax
            em.EmitJne("epilogue");

            // Spawned child process -> resolve exit (handle 2) or _exit (handle 1) and call exit(0)
            em.Mark("do_exit");
            em.EmitMovRegImm32(7, 2);                  // mov edi, 2 (libc)
            em.EmitLeaRip(6, AddrStrExit);             // lea rsi, [rip + str_exit]
            em.EmitLeaRip(2, AddrFnExit);              // lea rdx, [rip + fn_exit]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12
            em.Emit(0x85, 0xC0);                       // test eax, eax
            em.EmitJe("call_exit");

            em.EmitMovRegImm32(7, 1);                  // mov edi, 1 (libkernel)
            em.EmitLeaRip(6, AddrStrUnderExit);        // lea rsi, [rip + str__exit]
            em.EmitLeaRip(2, AddrFnExit);              // lea rdx, [rip + fn_exit]
            em.Emit(0x41, 0xFF, 0xD4);                 // call r12

            em.Mark("call_exit");
            em.EmitMovRegFromRip64(0, AddrFnExit);     // mov rax, [rip + fn_exit]
            em.Emit(0x48, 0x85, 0xC0);                 // test rax, rax
            em.EmitJe("epilogue");
            em.Emit(0x31, 0xFF);                       // xor edi, edi
            em.Emit(0xFF, 0xD0);                       // call rax

            // Epilogue: restore exact stack frame & registers
            em.Mark("epilogue");
            em.Emit(0x48, 0x8D, 0x65, 0xF0); // lea rsp, [rbp - 16]
            em.Emit(0x41, 0x5C);             // pop r12
            em.Emit(0x5B);                   // pop rbx
            em.Emit(0x5D);                   // pop rbp
            em.Emit(0x31, 0xC0);             // xor eax, eax
            em.Emit(0xC3);                   // ret

            byte[] codeBytes = em.FinalizeCode();
            if (EntryVaddr + codeBytes.Length > 0x1000)
            {
                throw new InvalidOperationException("Generated .text exceeded 0x1000 bytes.");
            }
            Array.Copy(codeBytes, 0, elf, EntryVaddr, codeBytes.Length);

            // ── 4. Data Section (file offset 0x1000, vaddr 0x4000) ───────────
            WriteAsciiZ(elf, DataOffset(AddrStrNotify), "sceKernelSendNotificationRequest");
            WriteAsciiZ(elf, DataOffset(AddrStrWrite), "write");
            WriteAsciiZ(elf, DataOffset(AddrStrDlsym), "sceKernelDlsym");
            WriteAsciiZ(elf, DataOffset(AddrStrExit), "exit");
            WriteAsciiZ(elf, DataOffset(AddrStrUnderExit), "_exit");
            WriteAsciiZ(elf, DataOffset(AddrStrAck), AckText);

            // OrbisNotificationRequest (0xC30 bytes at 0x1100 / vaddr 0x4100)
            int reqOff = DataOffset(AddrOrbisReq);
            WriteUInt32(elf, reqOff + 0x00, 0);          // type = 0
            WriteUInt32(elf, reqOff + 0x10, 0xFFFFFFFF); // target_id = -1
            elf[reqOff + 0x2C] = (byte)(hasIcon ? 1 : 0); // use_icon_image_uri

            byte[] msgBytes = SecurityGuard.TruncateUtf8Bytes(messageText, SecurityGuard.MaxMessageUtf8Bytes);
            Array.Copy(msgBytes, 0, elf, reqOff + 0x2D, msgBytes.Length);

            if (hasIcon)
            {
                byte[] uriBytes = SecurityGuard.TruncateUtf8Bytes(cleanIcon, SecurityGuard.MaxIconUriUtf8Bytes);
                Array.Copy(uriBytes, 0, elf, reqOff + 0x42D, uriBytes.Length);
            }

            // ── 5. .shstrtab (file offset 0x2000, size 0x0040) ───────────────
            // "\0.text\0.data\0.shstrtab\0"
            string shstr = "\0.text\0.data\0.shstrtab\0";
            byte[] shstrBytes = Encoding.ASCII.GetBytes(shstr);
            Array.Copy(shstrBytes, 0, elf, ShstrtabFileOffset, shstrBytes.Length);

            // ── 6. Section Headers (file offset 0x2100, 4 entries * 64 = 0x100)
            // [0] SHT_NULL
            // [1] .text (SHT_PROGBITS=1, SHF_ALLOC|SHF_EXECINSTR=6)
            WriteShdr(elf, ShdrFileOffset + 64 * 1, 1, 1, 6, 0x0000, TextFileOffset, 0x1000, 0, 0, 16, 0);
            // [2] .data (SHT_PROGBITS=1, SHF_WRITE|SHF_ALLOC=3)
            WriteShdr(elf, ShdrFileOffset + 64 * 2, 7, 1, 3, DataVaddr, DataFileOffset, 0x1000, 0, 0, 16, 0);
            // [3] .shstrtab (SHT_STRTAB=3, flags=0)
            WriteShdr(elf, ShdrFileOffset + 64 * 3, 13, 3, 0, 0x0000, ShstrtabFileOffset, 0x0040, 0, 0, 1, 0);

            return elf;
        }

        public static void ValidateGeneratedElf(byte[] elf, string expectedTitle, string expectedIconUri)
        {
            if (elf == null || elf.Length != ElfTotalSize)
            {
                throw new InvalidDataException("ELF size mismatch: expected " + ElfTotalSize);
            }
            if (elf[0] != 0x7F || elf[1] != (byte)'E' || elf[2] != (byte)'L' || elf[3] != (byte)'F')
            {
                throw new InvalidDataException("Invalid ELF magic header.");
            }
            if (elf[4] != 2 || elf[5] != 1 || elf[7] != 9)
            {
                throw new InvalidDataException("Unexpected ELF class/endianness/OSABI.");
            }
            ushort eType = ReadUInt16(elf, 16);
            ushort eMachine = ReadUInt16(elf, 18);
            ulong eEntry = ReadUInt64(elf, 24);
            ulong ePhoff = ReadUInt64(elf, 32);
            ulong eShoff = ReadUInt64(elf, 40);
            ushort ePhnum = ReadUInt16(elf, 56);
            ushort eShnum = ReadUInt16(elf, 60);

            if (eType != 3 || eMachine != 62 || eEntry != EntryVaddr || ePhoff != 0x40 || ePhnum != 2 || eShnum != 4)
            {
                throw new InvalidDataException("Invalid ELF64 header metadata.");
            }
            if (eShoff + (ulong)(eShnum * 64) != (ulong)elf.Length)
            {
                throw new InvalidDataException("ELF section header table bounds mismatch.");
            }
            // Verify PT_LOAD alignment is 0x4000
            if (ReadUInt64(elf, 0x0040 + 48) != PageAlign || ReadUInt64(elf, 0x0078 + 48) != PageAlign)
            {
                throw new InvalidDataException("PT_LOAD alignment must be 0x4000 for PS5.");
            }
            // Verify _start prologue starts with push rbp; mov rbp, rsp; push rbx; push r12
            if (elf[EntryVaddr] != 0x55 || elf[EntryVaddr + 1] != 0x48 || elf[EntryVaddr + 2] != 0x89 ||
                elf[EntryVaddr + 3] != 0xE5 || elf[EntryVaddr + 4] != 0x53 || elf[EntryVaddr + 5] != 0x41 ||
                elf[EntryVaddr + 6] != 0x54)
            {
                throw new InvalidDataException("Unexpected _start prologue bytes.");
            }
            // Verify OrbisNotificationRequest target_id = -1, use_icon_image_uri, message, uri
            int reqOff = DataOffset(AddrOrbisReq);
            if (ReadUInt32(elf, reqOff + 0x10) != 0xFFFFFFFF)
            {
                throw new InvalidDataException("OrbisNotificationRequest target_id is not -1.");
            }
            bool expectIcon = !string.IsNullOrEmpty(expectedIconUri);
            if (elf[reqOff + 0x2C] != (byte)(expectIcon ? 1 : 0))
            {
                throw new InvalidDataException("OrbisNotificationRequest use_icon_image_uri flag mismatch.");
            }
            string msg = ReadUtf8Z(elf, reqOff + 0x2D, 1024);
            if (string.IsNullOrEmpty(msg) || msg.IndexOf(expectedTitle, StringComparison.Ordinal) != 0)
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

        private static int DataOffset(uint vaddr)
        {
            return DataFileOffset + (int)(vaddr - DataVaddr);
        }

        private static void WriteAsciiZ(byte[] buf, int offset, string text)
        {
            byte[] b = Encoding.ASCII.GetBytes(text);
            Array.Copy(b, 0, buf, offset, b.Length);
            buf[offset + b.Length] = 0;
        }

        private static string ReadUtf8Z(byte[] buf, int offset, int maxLen)
        {
            int len = 0;
            while (len < maxLen && (offset + len) < buf.Length && buf[offset + len] != 0)
            {
                len++;
            }
            return Encoding.UTF8.GetString(buf, offset, len);
        }

        private static void WritePhdr(byte[] buf, int off, uint pType, uint pFlags, ulong pOffset, ulong pVaddr, ulong pPaddr, ulong pFilesz, ulong pMemsz, ulong pAlign)
        {
            WriteUInt32(buf, off + 0, pType);
            WriteUInt32(buf, off + 4, pFlags);
            WriteUInt64(buf, off + 8, pOffset);
            WriteUInt64(buf, off + 16, pVaddr);
            WriteUInt64(buf, off + 24, pPaddr);
            WriteUInt64(buf, off + 32, pFilesz);
            WriteUInt64(buf, off + 40, pMemsz);
            WriteUInt64(buf, off + 48, pAlign);
        }

        private static void WriteShdr(byte[] buf, int off, uint shName, uint shType, ulong shFlags, ulong shAddr, ulong shOffset, ulong shSize, uint shLink, uint shInfo, ulong shAddralign, ulong shEntsize)
        {
            WriteUInt32(buf, off + 0, shName);
            WriteUInt32(buf, off + 4, shType);
            WriteUInt64(buf, off + 8, shFlags);
            WriteUInt64(buf, off + 16, shAddr);
            WriteUInt64(buf, off + 24, shOffset);
            WriteUInt64(buf, off + 32, shSize);
            WriteUInt32(buf, off + 40, shLink);
            WriteUInt32(buf, off + 44, shInfo);
            WriteUInt64(buf, off + 48, shAddralign);
            WriteUInt64(buf, off + 56, shEntsize);
        }

        private static void WriteUInt16(byte[] buf, int off, ushort v)
        {
            buf[off + 0] = (byte)(v & 0xFF);
            buf[off + 1] = (byte)((v >> 8) & 0xFF);
        }

        private static void WriteUInt32(byte[] buf, int off, uint v)
        {
            buf[off + 0] = (byte)(v & 0xFF);
            buf[off + 1] = (byte)((v >> 8) & 0xFF);
            buf[off + 2] = (byte)((v >> 16) & 0xFF);
            buf[off + 3] = (byte)((v >> 24) & 0xFF);
        }

        private static void WriteUInt64(byte[] buf, int off, ulong v)
        {
            WriteUInt32(buf, off, (uint)(v & 0xFFFFFFFF));
            WriteUInt32(buf, off + 4, (uint)((v >> 32) & 0xFFFFFFFF));
        }

        private static ushort ReadUInt16(byte[] buf, int off)
        {
            return (ushort)(buf[off] | (buf[off + 1] << 8));
        }

        private static uint ReadUInt32(byte[] buf, int off)
        {
            return (uint)(buf[off] | (buf[off + 1] << 8) | (buf[off + 2] << 16) | (buf[off + 3] << 24));
        }

        private static ulong ReadUInt64(byte[] buf, int off)
        {
            return (ulong)ReadUInt32(buf, off) | ((ulong)ReadUInt32(buf, off + 4) << 32);
        }
    }

    internal static class CompanionPayloads
    {
        public static string BuildCustomPsNotifyPlusJs(int port)
        {
            return "// customPSNotify_plus.js - Generated by PS5 Debug Toast v3.0\r\n" +
                   "// Based on CustomPSNotify (UTF-8, SO_RCVTIMEO, reusable buffer)\r\n" +
                   "// Adds native cxml:// icon support via OrbisNotificationRequest when available.\r\n" +
                   "// Drop into /data/ps5_autoloader/ or load via your PS5 JS payload loader.\r\n\r\n" +
                   "const LISTEN_PORT = " + port.ToString() + ";\r\n" +
                   "const MAX_READ_BYTES = 8192;\r\n" +
                   "const RECV_TIMEOUT_S = 5;\r\n\r\n" +
                   "const SYSCALL = {\r\n" +
                   "  read: 3n, write: 4n, open: 5n, close: 6n, ioctl: 54n,\r\n" +
                   "  accept: 30n, socket: 97n, bind: 104n, setsockopt: 105n, listen: 106n\r\n" +
                   "};\r\n" +
                   "const SOL_SOCKET = 0xffffn;\r\n" +
                   "const SO_REUSEADDR = 0x4n;\r\n" +
                   "const SO_REUSEPORT = 0x200n;\r\n" +
                   "const SO_RCVTIMEO = 0x1006n;\r\n\r\n" +
                   "const READ_BUF = malloc(MAX_READ_BYTES);\r\n" +
                   "const TIMEVAL_BUF = malloc(16);\r\n" +
                   "write32(TIMEVAL_BUF + 0n, BigInt(RECV_TIMEOUT_S));\r\n" +
                   "write32(TIMEVAL_BUF + 4n, 0n);\r\n" +
                   "write32(TIMEVAL_BUF + 8n, 0n);\r\n" +
                   "write32(TIMEVAL_BUF + 12n, 0n);\r\n\r\n" +
                   "function makeSockaddr(p) {\r\n" +
                   "  const sa = malloc(16);\r\n" +
                   "  for (let i = 0n; i < 16n; i++) write8(sa + i, 0n);\r\n" +
                   "  write8(sa + 0n, 16n); write8(sa + 1n, 2n);\r\n" +
                   "  write8(sa + 2n, BigInt((p >> 8) & 0xff));\r\n" +
                   "  write8(sa + 3n, BigInt(p & 0xff));\r\n" +
                   "  return sa;\r\n" +
                   "}\r\n\r\n" +
                   "function setSockOptInt(fd, opt) {\r\n" +
                   "  const v = malloc(4); write32(v, 1n);\r\n" +
                   "  syscall(SYSCALL.setsockopt, fd, SOL_SOCKET, opt, v, 4n);\r\n" +
                   "}\r\n\r\n" +
                   "function decodeUtf8(bytes) {\r\n" +
                   "  let out = '', i = 0;\r\n" +
                   "  while (i < bytes.length) {\r\n" +
                   "    const b = bytes[i];\r\n" +
                   "    if (b < 0x80) { out += String.fromCharCode(b); i += 1; }\r\n" +
                   "    else if ((b & 0xE0) === 0xC0 && i + 1 < bytes.length) { out += String.fromCharCode(((b & 0x1F) << 6) | (bytes[i + 1] & 0x3F)); i += 2; }\r\n" +
                   "    else if ((b & 0xF0) === 0xE0 && i + 2 < bytes.length) { out += String.fromCharCode(((b & 0x0F) << 12) | ((bytes[i + 1] & 0x3F) << 6) | (bytes[i + 2] & 0x3F)); i += 3; }\r\n" +
                   "    else if ((b & 0xF8) === 0xF0 && i + 3 < bytes.length) {\r\n" +
                   "      const cp = ((b & 0x07) << 18) | ((bytes[i + 1] & 0x3F) << 12) | ((bytes[i + 2] & 0x3F) << 6) | (bytes[i + 3] & 0x3F);\r\n" +
                   "      const o = cp - 0x10000; out += String.fromCharCode(0xD800 + (o >> 10), 0xDC00 + (o & 0x3FF)); i += 4;\r\n" +
                   "    } else { out += String.fromCharCode(b); i += 1; }\r\n" +
                   "  }\r\n" +
                   "  return out;\r\n" +
                   "}\r\n\r\n" +
                   "function readLine(fd) {\r\n" +
                   "  const bytes = [];\r\n" +
                   "  while (true) {\r\n" +
                   "    const n = Number(syscall(SYSCALL.read, fd, READ_BUF, BigInt(MAX_READ_BYTES)));\r\n" +
                   "    if (n <= 0) break;\r\n" +
                   "    for (let i = 0; i < n; i++) bytes.push(Number(read8(READ_BUF + BigInt(i))));\r\n" +
                   "    if (bytes.indexOf(0x0A) !== -1 || bytes.length >= MAX_READ_BYTES) break;\r\n" +
                   "  }\r\n" +
                   "  return decodeUtf8(bytes).trim();\r\n" +
                   "}\r\n\r\n" +
                   "function writeStr(fd, s) { syscall(SYSCALL.write, fd, alloc_string(s), BigInt(s.length)); }\r\n\r\n" +
                   "function main() {\r\n" +
                   "  const srv = syscall(SYSCALL.socket, 2n, 1n, 0n);\r\n" +
                   "  if (Number(srv) < 0) return;\r\n" +
                   "  setSockOptInt(srv, SO_REUSEADDR);\r\n" +
                   "  setSockOptInt(srv, SO_REUSEPORT);\r\n" +
                   "  if (Number(syscall(SYSCALL.bind, srv, makeSockaddr(LISTEN_PORT), 16n)) < 0) return;\r\n" +
                   "  if (Number(syscall(SYSCALL.listen, srv, 8n)) < 0) return;\r\n" +
                   "  send_notification('PS5 Debug Toast Notify ready\\nTCP :' + LISTEN_PORT);\r\n" +
                   "  while (true) {\r\n" +
                   "    try {\r\n" +
                   "      const cli = syscall(SYSCALL.accept, srv, 0n, 0n);\r\n" +
                   "      if (Number(cli) < 0) continue;\r\n" +
                   "      syscall(SYSCALL.setsockopt, cli, SOL_SOCKET, SO_RCVTIMEO, TIMEVAL_BUF, 16n);\r\n" +
                   "      try {\r\n" +
                   "        const raw = readLine(cli);\r\n" +
                   "        let msg = raw, sub = '', icon = '';\r\n" +
                   "        try {\r\n" +
                   "          const p = JSON.parse(raw);\r\n" +
                   "          if (p.message) msg = String(p.message);\r\n" +
                   "          if (p.subMessage) sub = String(p.subMessage);\r\n" +
                   "          if (p.icon) icon = String(p.icon);\r\n" +
                   "        } catch (_) {}\r\n" +
                   "        const body = sub ? (msg + '\\n' + sub) : msg;\r\n" +
                   "        if (typeof send_notification_icon === 'function' && icon) {\r\n" +
                   "          send_notification_icon(body, icon);\r\n" +
                   "        } else {\r\n" +
                   "          send_notification(body);\r\n" +
                   "        }\r\n" +
                   "        writeStr(cli, '{\"ok\":true,\"icon\":' + (icon ? 'true' : 'false') + '}\\n');\r\n" +
                   "      } catch (_) {\r\n" +
                   "        try { writeStr(cli, '{\"ok\":false}\\n'); } catch (__) {}\r\n" +
                   "      }\r\n" +
                   "      try { syscall(SYSCALL.close, cli); } catch (_) {}\r\n" +
                   "    } catch (_) {}\r\n" +
                   "  }\r\n" +
                   "}\r\n" +
                   "main();\r\n";
        }

        public static string BuildPs5ToastdC(int port)
        {
            return "/* ps5_toastd.c - Persistent PS5 Notification Daemon (Generated by PS5 Debug Toast v3.0)\n" +
                   " * Build with ps5-payload-dev/sdk: clang --target=x86_64-sie-ps5 -o ps5_toastd.elf ps5_toastd.c\n" +
                   " * Listens on TCP :" + port.ToString() + " for JSON lines: {\"message\":\"...\",\"subMessage\":\"...\",\"icon\":\"cxml://...\"}\n" +
                   " * Sends full 0xC30-byte OrbisNotificationRequest with native cxml:// icon support!\n" +
                   " */\n" +
                   "#include <arpa/inet.h>\n" +
                   "#include <netinet/in.h>\n" +
                   "#include <stdint.h>\n" +
                   "#include <stdio.h>\n" +
                   "#include <stdlib.h>\n" +
                   "#include <string.h>\n" +
                   "#include <sys/socket.h>\n" +
                   "#include <sys/time.h>\n" +
                   "#include <unistd.h>\n\n" +
                   "typedef struct {\n" +
                   "    int32_t type;                 /* 0x00 */\n" +
                   "    int32_t req_id;               /* 0x04 */\n" +
                   "    int32_t priority;             /* 0x08 */\n" +
                   "    int32_t msg_id;               /* 0x0C */\n" +
                   "    int32_t target_id;            /* 0x10 */\n" +
                   "    int32_t user_id;              /* 0x14 */\n" +
                   "    int32_t unk1, unk2, app_id, error_num, unk3;\n" +
                   "    uint8_t use_icon_image_uri;   /* 0x2C */\n" +
                   "    char message[1024];           /* 0x2D */\n" +
                   "    char uri[1024];               /* 0x42D */\n" +
                   "    char unkstr[1024];            /* 0x82D */\n" +
                   "} OrbisNotificationRequest;       /* Size = 0xC30 */\n\n" +
                   "extern int sceKernelSendNotificationRequest(int dev, OrbisNotificationRequest *req, size_t size, int blocking);\n\n" +
                   "static void json_get_str(const char *json, const char *key, char *out, size_t cap) {\n" +
                   "    char needle[64];\n" +
                   "    snprintf(needle, sizeof(needle), \"\\\"%s\\\"\", key);\n" +
                   "    const char *p = strstr(json, needle);\n" +
                   "    out[0] = '\\0';\n" +
                   "    if (!p) return;\n" +
                   "    p = strchr(p + strlen(needle), ':');\n" +
                   "    if (!p) return;\n" +
                   "    while (*p == ':' || *p == ' ' || *p == '\\t') p++;\n" +
                   "    if (*p != '\"') return;\n" +
                   "    p++;\n" +
                   "    size_t n = 0;\n" +
                   "    while (*p && *p != '\"' && n + 1 < cap) {\n" +
                   "        if (*p == '\\\\' && p[1]) {\n" +
                   "            p++;\n" +
                   "            if (*p == 'n') out[n++] = '\\n';\n" +
                   "            else if (*p == 't') out[n++] = '\\t';\n" +
                   "            else out[n++] = *p;\n" +
                   "        } else {\n" +
                   "            out[n++] = *p;\n" +
                   "        }\n" +
                   "        p++;\n" +
                   "    }\n" +
                   "    out[n] = '\\0';\n" +
                   "}\n\n" +
                   "static void show_toast(const char *title, const char *sub, const char *icon) {\n" +
                   "    OrbisNotificationRequest req;\n" +
                   "    memset(&req, 0, sizeof(req));\n" +
                   "    req.target_id = -1;\n" +
                   "    if (sub && sub[0]) snprintf(req.message, sizeof(req.message), \"%s\\n%s\", title, sub);\n" +
                   "    else snprintf(req.message, sizeof(req.message), \"%s\", title);\n" +
                   "    if (icon && icon[0]) {\n" +
                   "        req.use_icon_image_uri = 1;\n" +
                   "        snprintf(req.uri, sizeof(req.uri), \"%s\", icon);\n" +
                   "    }\n" +
                   "    sceKernelSendNotificationRequest(0, &req, sizeof(req), 0);\n" +
                   "}\n\n" +
                   "int main(void) {\n" +
                   "    int srv = socket(AF_INET, SOCK_STREAM, 0);\n" +
                   "    if (srv < 0) return -1;\n" +
                   "    int one = 1;\n" +
                   "    setsockopt(srv, SOL_SOCKET, SO_REUSEADDR, &one, sizeof(one));\n" +
                   "    struct sockaddr_in addr;\n" +
                   "    memset(&addr, 0, sizeof(addr));\n" +
                   "    addr.sin_family = AF_INET;\n" +
                   "    addr.sin_port = htons(" + port.ToString() + ");\n" +
                   "    addr.sin_addr.s_addr = INADDR_ANY;\n" +
                   "    if (bind(srv, (struct sockaddr *)&addr, sizeof(addr)) < 0) return -1;\n" +
                   "    if (listen(srv, 8) < 0) return -1;\n" +
                   "    show_toast(\"ps5_toastd ready\", \"Listening on TCP :" + port.ToString() + " (native icons)\", \"cxml://psnotification/tex_icon_system\");\n" +
                   "    for (;;) {\n" +
                   "        int cli = accept(srv, NULL, NULL);\n" +
                   "        if (cli < 0) continue;\n" +
                   "        struct timeval tv = { 5, 0 };\n" +
                   "        setsockopt(cli, SOL_SOCKET, SO_RCVTIMEO, &tv, sizeof(tv));\n" +
                   "        char buf[4096];\n" +
                   "        ssize_t n = read(cli, buf, sizeof(buf) - 1);\n" +
                   "        if (n > 0) {\n" +
                   "            buf[n] = '\\0';\n" +
                   "            char title[512], sub[512], icon[512];\n" +
                   "            json_get_str(buf, \"message\", title, sizeof(title));\n" +
                   "            json_get_str(buf, \"subMessage\", sub, sizeof(sub));\n" +
                   "            json_get_str(buf, \"icon\", icon, sizeof(icon));\n" +
                   "            if (title[0]) {\n" +
                   "                show_toast(title, sub, icon);\n" +
                   "                const char *ack = \"{\\\"ok\\\":true,\\\"icon\\\":true}\\n\";\n" +
                   "                write(cli, ack, strlen(ack));\n" +
                   "            } else {\n" +
                   "                const char *err = \"{\\\"ok\\\":false,\\\"err\\\":\\\"missing_message\\\"}\\n\";\n" +
                   "                write(cli, err, strlen(err));\n" +
                   "            }\n" +
                   "        }\n" +
                   "        close(cli);\n" +
                   "    }\n" +
                   "    return 0;\n" +
                   "}\n";
        }
    }
}
