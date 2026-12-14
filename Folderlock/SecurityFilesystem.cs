using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Folderlock;

// Unknown or changed plaintext survives cleanup. This is not a filesystem snapshot
// or protection against a compromised OS.
internal static class SecurityFilesystem
{
    internal static void CreatePrivateDirectory(string path)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Folderlock requires Windows.");
        CreatePrivateWindowsDirectory(path);
    }

    [SupportedOSPlatform("windows")]
    private static void CreatePrivateWindowsDirectory(string path)
    {
        string full = Path.GetFullPath(path);
        string format = new DriveInfo(Path.GetPathRoot(full)!).DriveFormat;
        if (format is not ("NTFS" or "ReFS"))
            throw new IOException("Private working folders require a local NTFS or ReFS volume with Windows permissions.");
        if (Directory.Exists(full) || File.Exists(full)) throw new IOException("The private folder location already exists.");
        Vault.SafeTree(full); // Before creation this checks ancestors, not unrelated siblings.
        using var identity = WindowsIdentity.GetCurrent();
        var owner = identity.User ?? throw new IOException("Cannot determine the current Windows user.");
        var acl = new DirectorySecurity();
        acl.SetOwner(owner);
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var principal in new[] { owner, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            acl.AddAccessRule(new FileSystemAccessRule(principal, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        byte[] descriptor = acl.GetSecurityDescriptorBinaryForm();
        var pinned = GCHandle.Alloc(descriptor, GCHandleType.Pinned);
        try
        {
            var attributes = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = pinned.AddrOfPinnedObject() };
            // Unlike an ensure-directory API, native creation fails if another process
            // creates the name first. Never adopt a pre-existing directory with other ACLs.
            if (!CreateDirectoryW(full, ref attributes)) throw new IOException("Cannot create a new private directory: " + full, new Win32Exception(Marshal.GetLastWin32Error()));
        }
        finally { pinned.Free(); }
        Vault.SafeTree(full);
    }

    internal static void DeleteVerified(string path, string parent, Manifest committed, Func<Entry, IDisposable> verifyEncrypted)
    {
        string full = Path.GetFullPath(path), boundary = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(boundary, StringComparison.OrdinalIgnoreCase)) throw new IOException("Cleanup is outside the expected parent.");
        if (!Directory.Exists(full)) return;
        var expected = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in committed.Entries)
        {
            string relative = entry.Path.Replace('/', Path.DirectorySeparatorChar);
            if (!expected.TryAdd(relative, entry)) throw new InvalidDataException("Duplicate cleanup path.");
        }
        foreach (string relative in expected.Keys.ToArray())
            for (string? directory = Path.GetDirectoryName(relative); !string.IsNullOrEmpty(directory); directory = Path.GetDirectoryName(directory))
            {
                if (expected.TryGetValue(directory, out var existing) && !existing.Directory)
                    throw new InvalidDataException("Conflicting file and directory paths.");
                expected.TryAdd(directory, new Entry { Path = directory, Directory = true });
            }
        var pins = new List<SafeFileHandle>();
        try
        {
            var ancestors = new Stack<string>();
            for (var directory = Directory.GetParent(full); directory != null; directory = directory.Parent) ancestors.Push(directory.FullName);
            while (ancestors.Count > 0) pins.Add(PinDirectory(ancestors.Pop()));
            Visit(full);
        }
        finally { for (int i = pins.Count - 1; i >= 0; i--) pins[i].Dispose(); }

        void Visit(string directory)
        {
            using (var pin = PinDirectory(directory))
            {
                ProtectedFolder.RejectExtraStreams(directory);
                foreach (string item in Directory.EnumerateFileSystemEntries(directory))
                {
                    string relative = Path.GetRelativePath(full, item);
                    if (!expected.TryGetValue(relative, out var entry))
                        throw Preserve(item, "an unexpected file or directory appeared");
                    if (entry.Directory) Visit(item);
                    else DeleteFile(item, entry, verifyEncrypted);
                }
            }
            // No recursive delete: concurrent additions survive and cause failure.
            Directory.Delete(directory, recursive: false);
        }
    }

    private static SafeFileHandle PinDirectory(string path)
    {
        // Read attributes; share read/write but deny rename/delete; inspect links themselves.
        var handle = CreateFileW(path, 0x80, 3, IntPtr.Zero, 3, 0x02200000, IntPtr.Zero);
        if (handle.IsInvalid) { handle.Dispose(); throw Preserve(path, "the directory cannot be held safely"); }
        try
        {
            if (!GetFileInformationByHandle(handle, out var info) || (info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                (info.Attributes & FileAttributes.Directory) == 0) throw Preserve(path, "a directory was replaced or linked");
            return handle;
        }
        catch { handle.Dispose(); throw; }
    }

    private static void DeleteFile(string path, Entry entry, Func<Entry, IDisposable> verifyEncrypted)
    {
        // Read and DELETE access on the same object through verification and deletion.
        // Deny writers and renames; an already active writer prevents opening.
        using var handle = CreateFileW(path, 0x80010000, 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
        if (handle.IsInvalid) throw Preserve(path, "the file is in use or cannot be held safely");
        if (!GetFileInformationByHandle(handle, out var info) || info.NumberOfLinks != 1 ||
            (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory | FileAttributes.ReadOnly)) != 0)
            throw Preserve(path, "the file is linked, read-only or has changed type");
        using var streams = AlternateStreams.VerifyAndHold(path, entry.Streams);
        using var input = new FileStream(handle, FileAccess.Read);
        if (input.Length != entry.Length || Convert.ToHexString(SHA256.HashData(input)) != entry.Sha256)
            throw Preserve(path, "its contents differ from the committed encrypted snapshot");
        // Verify and hold the corresponding ciphertext until its plaintext has been
        // marked for deletion. A damaged/missing snapshot must not consume a recovery copy.
        using var encrypted = verifyEncrypted(entry);
        AlternateStreams.EnsureNames(path, entry.Streams);
        var disposition = new FileDisposition { Delete = true };
        if (!SetFileInformationByHandle(handle, 4, ref disposition, (uint)Marshal.SizeOf<FileDisposition>()))
            throw Preserve(path, "Windows refused verified deletion");
        input.Dispose(); // Close the plaintext handle before releasing its verified ciphertext.
    }

    private static IOException Preserve(string path, string reason) =>
        new("Cleanup stopped because " + reason + ". Plaintext is preserved at " + path + ". Keep this recovery folder and the encrypted vault; copy any changed files to a safe location before retrying.");

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public FileAttributes Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
        public uint Volume, SizeHigh, SizeLow, NumberOfLinks, IndexHigh, IndexLow;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct FileDisposition { [MarshalAs(UnmanagedType.Bool)] public bool Delete; }
    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes { public int Length; public IntPtr Descriptor; [MarshalAs(UnmanagedType.Bool)] public bool Inherit; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CreateDirectoryW(string path, ref SecurityAttributes attributes);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInformation info);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int type, ref FileDisposition info, uint size);
}
