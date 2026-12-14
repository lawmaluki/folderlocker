using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Folderlock;

internal static class AlternateStreams
{
    internal const int MaximumPerFile = 128;
    internal static void ValidateName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 255 || name is "." or ".."
            || name.Any(c => char.IsControl(c) || ":\\/\"<>|?*".Contains(c)))
            throw new InvalidDataException("Unsafe or unsupported alternate stream name.");
    }
    internal static string[] Names(string path)
    {
        IntPtr handle = FindFirstStreamW(path, 0, out var data, 0);
        if (handle == new IntPtr(-1))
        {
            int error = Marshal.GetLastWin32Error();
            if (error == 38) return Array.Empty<string>();
            throw new IOException("Cannot inspect alternate streams: " + path + " (Windows error " + error + ").");
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            do
            {
                if (data.Name == "::$DATA") continue;
                if (!data.Name.StartsWith(':') || !data.Name.EndsWith(":$DATA", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Unsupported stream type: " + path);
                string name = data.Name[1..^6]; ValidateName(name);
                if (!names.Add(name) || names.Count > MaximumPerFile) throw new IOException("Too many or duplicate alternate streams: " + path);
            } while (FindNextStreamW(handle, out data));
            if (Marshal.GetLastWin32Error() != 38) throw new IOException("Cannot inspect all file streams: " + path);
        }
        finally { FindClose(handle); }
        return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static FileStream OpenRead(string path, string name)
    {
        ValidateName(name);
        return new FileStream(path + ":" + name + ":$DATA", FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
    }
    internal static void ValidateSource(string path, bool supported)
    {
        string[] names = Names(path);
        if (names.Length > 0 && (!supported || Directory.Exists(path)))
            throw new IOException("Named streams on " + (Directory.Exists(path) ? "directories" : "version-1/version-2 vault files")
                + " cannot be preserved by this operation. Keep the original. For files, create fresh version-3 protection. Path: " + path);
        foreach (string name in names) { using var probe = OpenRead(path, name); }
    }
    // Hold each stream against writers while verifying it. The caller holds the base
    // file against rename/deletion; do not release these handles before marking deletion.
    internal static IDisposable VerifyAndHold(string path, IReadOnlyList<NamedStreamEntry> expected)
    {
        var held = new HeldStreams();
        try
        {
            EnsureNames(path, expected);
            foreach (var entry in expected)
            {
                var input = OpenRead(path, entry.Name); held.Items.Add(input);
                if (input.Length != entry.Length || Convert.ToHexString(SHA256.HashData(input)) != entry.Sha256)
                    throw new IOException("An alternate stream changed. Keep the original/recovery copy: " + path + ":" + entry.Name);
            }
            EnsureNames(path, expected);
            return held;
        }
        catch { held.Dispose(); throw; }
    }
    internal static void EnsureNames(string path, IReadOnlyList<NamedStreamEntry> expected)
    {
        if (!Names(path).SequenceEqual(expected.Select(e => e.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase))
            throw new IOException("Alternate streams were added or removed. Keep the original/recovery copy: " + path);
    }
    internal static void CopyFile(string source, string destination, bool supported)
    {
        ValidateSource(source, supported);
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        var expected = new List<NamedStreamEntry>();
        foreach (string name in Names(source))
        {
            using var stream = OpenRead(source, name);
            expected.Add(new NamedStreamEntry { Name = name, Length = stream.Length, Sha256 = Convert.ToHexString(SHA256.HashData(stream)) });
        }
        using var held = VerifyAndHold(source, expected);
        File.Copy(source, destination, overwrite: false); // Windows copies named streams too; verify that claim below.
        using var copied = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (copied.Length != input.Length || !SHA256.HashData(copied).SequenceEqual(SHA256.HashData(input)))
            throw new IOException("Imported file changed while copying. The original remains at " + source);
        using var copiedStreams = VerifyAndHold(destination, expected);
    }
    internal sealed class HeldStreams : IDisposable
    {
        internal readonly List<IDisposable> Items = new();
        public void Dispose() { for (int i = Items.Count - 1; i >= 0; i--) Items[i].Dispose(); Items.Clear(); }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StreamData { public long Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 296)] public string Name; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindFirstStreamW(string path, int level, out StreamData data, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool FindNextStreamW(IntPtr handle, out StreamData data);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool FindClose(IntPtr handle);
}
