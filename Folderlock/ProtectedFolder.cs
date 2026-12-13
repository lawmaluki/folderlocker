using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Folderlock;

// An encrypted sibling owns its staging directory. Never recursively delete the selected path.
public sealed class ProtectedFolder
{
    private sealed class Binding
    {
        public string VaultId { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Open { get; set; }
        public string DirectoryId { get; set; } = "";
    }

    public Vault Vault { get; }
    public string? FolderPath { get; private set; }
    private string BindingPath => Path.Combine(Vault.Root, "folder.binding");
    public ProtectedFolder(Vault vault)
    {
        if (!vault.Header.ExistingFolder) throw new InvalidOperationException("This is not an existing-folder vault.");
        Vault = vault;
    }

    public static ProtectedFolder Prepare(string source, string secret, bool preserveExisting = false)
    {
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        ValidateSource(source);
        Vault.ValidateSecret(secret);
        string destination = source + ".folderlock";
        if (Directory.Exists(destination) || File.Exists(destination))
        {
            if (!preserveExisting)
                throw new IOException("A sibling .folderlock already exists. Open it to unlock, or explicitly start new protection for the accessible original while preserving the old vault.");
            destination = source + "." + Guid.NewGuid().ToString("N") + ".folderlock";
        }
        var vault = Vault.Create(destination, secret, existingFolder: true);
        try
        {
            var result = new ProtectedFolder(vault);
            byte[] key = vault.PasswordKey(secret);
            try { result.Save(new Binding { VaultId = vault.Header.Id, Name = Path.GetFileName(source), Open = true, DirectoryId = DirectoryIdentity(source) }, key); }
            finally { CryptographicOperations.ZeroMemory(key); }
            result.FolderPath = source;
            return result;
        }
        catch { vault.Dispose(); throw; } // Original is untouched if preparation fails.
    }

    private Binding Read(byte[] key)
    {
        byte[] bytes;
        try
        {
            Vault.ReadManifest(key);
            bytes = Blob.Open(Vault.ReadBounded(BindingPath, 16384), key, Vault.Context("folder-binding"));
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new IOException("Encrypted vault metadata is missing. If the original folder is still accessible, use Restart folder protection (or Lock existing folder in a new window) to create a new encrypted sibling. Keep the incomplete .folderlock directory; retrying cannot repair its missing metadata.", error);
        }
        try
        {
            var binding = JsonSerializer.Deserialize<Binding>(bytes) ?? throw new InvalidDataException("Invalid folder binding.");
            Vault.ValidateRelative(binding.Name);
            if (binding.VaultId != Vault.Header.Id || binding.Name.IndexOfAny(new[] { '/', '\\' }) >= 0)
                throw new InvalidDataException("Invalid folder binding.");
            FolderPath = Path.Combine(Path.GetDirectoryName(Vault.Root)!, binding.Name);
            ValidateLocation(FolderPath);
            return binding;
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private void Save(Binding binding, byte[] key)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(binding);
        try { Vault.AtomicWrite(BindingPath, Blob.Seal(bytes, key, Vault.Context("folder-binding"))); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public void Unlock(byte[] key)
    {
        var binding = Read(key);
        if (File.Exists(FolderPath)) throw new IOException("A file occupies the original folder location. Move it elsewhere first.");
        if (Directory.Exists(FolderPath))
        {
            if (!binding.Open || Vault.HasWorkspace)
                throw new IOException("A folder already occupies the original location. Move it elsewhere before restoring; nothing was overwritten.");
            Vault.SafeTree(FolderPath!); // Recover an authenticated interrupted open session.
            CheckIdentity(binding);
            return;
        }
        Vault.Unlock(key); // Restore and verify in private staging before exposing the original path.
        binding.Open = true;
        binding.DirectoryId = DirectoryIdentity(Vault.Workspace);
        Save(binding, key); // Persist recovery intent before the atomic directory rename.
        Directory.Move(Vault.Workspace, FolderPath!);
    }

    public void Lock(byte[] key)
    {
        var binding = Read(key);
        if (!binding.Open)
        {
            if (Directory.Exists(FolderPath) || File.Exists(FolderPath) || Vault.HasWorkspace)
                throw new IOException("The snapshot is already locked, but accessible files occupy its original or staging location. Preserve them elsewhere before retrying.");
            Vault.Lock(key); // Retry cleanup or acknowledge an already completed commit.
            return;
        }
        if (Directory.Exists(FolderPath))
        {
            if (Vault.HasWorkspace) throw new IOException("Both the original folder and recovery staging exist. Keep both copies and resolve the conflict before retrying.");
            ValidateSource(FolderPath!);
            CheckIdentity(binding);
            // Same-volume rename moves the entire original, without copying then deleting its path.
            Directory.Move(FolderPath!, Vault.Workspace);
        }
        else if (!Vault.HasWorkspace && Vault.PendingCleanup.Length == 0)
            throw new IOException("The open folder is missing. Unlock again to restore the last encrypted snapshot.");
        try
        {
            Vault.Lock(key); // Verifies the snapshot before removing managed staging.
            binding.Open = false;
            Save(binding, key);
        }
        catch (Exception error)
        {
            // Before commit, restore the whole original. After commit, preserve cleanup remnants
            // and let the next authenticated unlock restore the complete encrypted snapshot.
            if (Vault.HasWorkspace && !Directory.Exists(FolderPath) && !File.Exists(FolderPath))
            {
                try { Directory.Move(Vault.Workspace, FolderPath!); }
                catch (Exception restoreError)
                {
                    throw new IOException("Locking failed. Your files are preserved at " + Vault.Workspace + ". Reopen this .folderlock to recover them. " + restoreError.Message, error);
                }
            }
            throw new IOException("Locking did not finish. Files may remain accessible at " + FolderPath + " or inside " + Vault.Root + ". Keep both locations and retry. " + error.Message, error);
        }
        if (Directory.Exists(FolderPath) || File.Exists(FolderPath))
            throw new IOException("The encrypted snapshot was saved, but another application recreated the original path. Inspect that path before considering the folder locked.");
    }

    private void CheckIdentity(Binding binding)
    {
        if (DirectoryIdentity(FolderPath!) != binding.DirectoryId)
            throw new IOException("The original folder was replaced by a different directory. Nothing was removed. Keep it elsewhere before restoring your encrypted folder.");
    }

    private static string DirectoryIdentity(string path)
    {
        using var handle = CreateFileW(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
        if (handle.IsInvalid || !GetFileInformationByHandle(handle.DangerousGetHandle(), out var info))
            throw new IOException("Cannot verify the folder identity: " + path);
        return $"{info.Volume:X8}:{info.IndexHigh:X8}{info.IndexLow:X8}";
    }

    private static bool Within(string path, string root) =>
        path.Equals(Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public static void ValidateLocation(string source)
    {
        source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        string drive = Path.GetPathRoot(source)!;
        if (source.Equals(Path.TrimEndingDirectorySeparator(drive), StringComparison.OrdinalIgnoreCase) ||
            new DriveInfo(drive).DriveType is not (DriveType.Fixed or DriveType.Removable))
            throw new IOException("Choose a normal folder on a local drive, not a drive root or network share.");
        string[] protectedTrees = {
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Vault.LocalRoot, AppContext.BaseDirectory,
            Environment.GetEnvironmentVariable("OneDrive") ?? "",
            Environment.GetEnvironmentVariable("OneDriveCommercial") ?? "",
            Environment.GetEnvironmentVariable("OneDriveConsumer") ?? ""
        };
        foreach (string item in protectedTrees.Where(x => !string.IsNullOrWhiteSpace(x)))
            if (Within(source, item) || Within(item, source))
                throw new IOException("System, application, app-data and OneDrive folders cannot be locked. Choose a separate local data folder.");
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(profile) && Within(profile, source)) throw new IOException("The user profile and its parent folders cannot be locked.");
        for (var parent = new DirectoryInfo(source); parent != null; parent = parent.Parent)
            if (parent.Name.EndsWith(".folderlock", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(parent.FullName, "vault.json")))
                throw new IOException("Choose a folder outside existing encrypted vaults.");
        Vault.SafeTree(source);
    }

    public static void ValidateSource(string source)
    {
        ValidateLocation(source);
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("The selected folder no longer exists.");
        var paths = Vault.Walk(source).Prepend(source).ToArray();
        if (paths.Length > 100001) throw new IOException("This version supports up to 100,000 entries.");
        foreach (string path in paths)
        {
            if (path != source) Vault.ValidateRelative(Path.GetRelativePath(source, path));
            var attributes = File.GetAttributes(path);
            if ((attributes & (FileAttributes.System | FileAttributes.Offline | FileAttributes.Encrypted)) != 0 ||
                (!Directory.Exists(path) && (attributes & FileAttributes.ReadOnly) != 0))
                throw new IOException("System, offline, EFS-encrypted and read-only files are unsupported: " + path);
            if (Path.GetFileName(path).Equals("vault.json", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".folderlock", StringComparison.OrdinalIgnoreCase))
                throw new IOException("The selected folder contains another vault.");
            RejectExtraStreams(path);
            if (!Directory.Exists(path))
            {
                // Reject files held open by other programs before moving the original folder.
                using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                if (!GetFileInformationByHandle(probe.SafeFileHandle.DangerousGetHandle(), out var info))
                    throw new IOException("Cannot inspect file links: " + path);
                if (info.NumberOfLinks > 1) throw new IOException("Hard-linked files are unsupported: " + path);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StreamData { public long Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 296)] public string Name; }
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes; public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
        public uint Volume, SizeHigh, SizeLow, NumberOfLinks, IndexHigh, IndexLow;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindFirstStreamW(string file, int level, out StreamData data, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool FindNextStreamW(IntPtr handle, out StreamData data);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool FindClose(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetFileInformationByHandle(IntPtr file, out FileInformation info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    internal static void RejectExtraStreams(string path)
    {
        IntPtr handle = FindFirstStreamW(path, 0, out var stream, 0);
        if (handle == new IntPtr(-1))
        {
            int error = Marshal.GetLastWin32Error();
            if (error == 38) return; // No streams on an empty directory.
            throw new IOException("Cannot inspect alternate streams for " + path + " (Windows error " + error + "). Use a local NTFS folder.");
        }
        try
        {
            do
            {
                if (stream.Name != "::$DATA") throw new IOException("Files with alternate data streams are unsupported: " + path);
            } while (FindNextStreamW(handle, out stream));
            if (Marshal.GetLastWin32Error() != 38) throw new IOException("Could not inspect all file streams: " + path);
        }
        finally { FindClose(handle); }
    }
}
