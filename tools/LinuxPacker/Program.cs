using System.Formats.Tar;
using System.IO.Compression;
using System.Text;

// Deterministic cross-OS .tar.gz packer preserving exact POSIX 0755 / 0644 modes and root:root (0/0) ownership.
// Usage: LinuxPacker <stageDir> <outputTarGz> <archiveRootName>
if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: LinuxPacker <stageDir> <outputTarGz> <archiveRootName>");
    return 2;
}

string stageDir = Path.GetFullPath(args[0]);
string outPath = Path.GetFullPath(args[1]);
string rootName = args[2].Trim('/');

if (!Directory.Exists(stageDir))
{
    Console.Error.WriteLine($"Stage directory not found: {stageDir}");
    return 1;
}

string? outDir = Path.GetDirectoryName(outPath);
if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

var execMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
    | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
    | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
var fileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
    | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

bool IsExecutable(string relPath) =>
    relPath.StartsWith("bin/", StringComparison.Ordinal) ||
    relPath.EndsWith(".sh", StringComparison.OrdinalIgnoreCase);

bool NormalizeLf(string relPath) =>
    relPath.EndsWith(".sh", StringComparison.OrdinalIgnoreCase) ||
    relPath.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase) ||
    string.Equals(Path.GetFileName(relPath), "Makefile", StringComparison.Ordinal);

using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None))
using (var gz = new GZipStream(fs, CompressionLevel.SmallestSize))
using (var tw = new TarWriter(gz, TarEntryFormat.Pax, leaveOpen: false))
{
    var rootDirEntry = new PaxTarEntry(TarEntryType.Directory, $"{rootName}/")
    {
        Mode = execMode,
        Uid = 0,
        Gid = 0,
        UserName = "root",
        GroupName = "root"
    };
    tw.WriteEntry(rootDirEntry);

    foreach (string dir in Directory.GetDirectories(stageDir, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        string rel = Path.GetRelativePath(stageDir, dir).Replace('\\', '/');
        tw.WriteEntry(new PaxTarEntry(TarEntryType.Directory, $"{rootName}/{rel}/")
        {
            Mode = execMode,
            Uid = 0,
            Gid = 0,
            UserName = "root",
            GroupName = "root"
        });
    }

    foreach (string file in Directory.GetFiles(stageDir, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        string rel = Path.GetRelativePath(stageDir, file).Replace('\\', '/');
        byte[] bytes = File.ReadAllBytes(file);
        if (NormalizeLf(rel))
        {
            string txt = Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n");
            bytes = new UTF8Encoding(false).GetBytes(txt);
        }

        using var ms = new MemoryStream(bytes);
        tw.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, $"{rootName}/{rel}")
        {
            Mode = IsExecutable(rel) ? execMode : fileMode,
            Uid = 0,
            Gid = 0,
            UserName = "root",
            GroupName = "root",
            DataStream = ms
        });
    }
}

Console.WriteLine($"Packed {outPath} ({new FileInfo(outPath).Length:N0} bytes)");
return 0;
