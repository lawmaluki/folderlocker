using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Folderlock;

// Versioned, authenticated chunk format. Every object has an independently derived key.
public static class Blob
{
    public const int Chunk = 1024 * 1024;
    public static void Encrypt(Stream input, Stream output, byte[] master, byte[]? context = null)
    {
        byte[] header = new byte[36];
        Encoding.ASCII.GetBytes(context == null ? "FLB1" : "FLB2").CopyTo(header, 0);
        RandomNumberGenerator.Fill(header.AsSpan(4));
        byte[] key = HMACSHA256.HashData(master, context == null ? header : header.Concat(context).ToArray());
        byte[] plain = new byte[Chunk];
        byte[] cipher = new byte[Chunk];
        try
        {
            using var aes = new AesGcm(key, 16);
            output.Write(header);
            ulong index = 0;
            while (true)
            {
                int count = 0, read;
                while (count < Chunk && (read = input.Read(plain, count, Chunk - count)) > 0) count += read;
                byte[] length = new byte[4], nonce = new byte[12], tag = new byte[16];
                BinaryPrimitives.WriteInt32LittleEndian(length, count);
                BinaryPrimitives.WriteUInt64LittleEndian(nonce.AsSpan(4), index++);
                byte[] aad = header.Concat(nonce).Concat(length).ToArray();
                aes.Encrypt(nonce, plain.AsSpan(0, count), cipher.AsSpan(0, count), tag, aad);
                output.Write(length); output.Write(cipher, 0, count); output.Write(tag);
                if (count == 0) break; // Authenticated final record prevents truncation.
            }
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(plain); }
    }

    public static void Decrypt(Stream input, Stream output, byte[] master, byte[]? context = null)
    {
        byte[] header = new byte[36]; input.ReadExactly(header);
        if (!header.AsSpan(0, 4).SequenceEqual(context == null ? "FLB1"u8 : "FLB2"u8))
            throw new InvalidDataException("Encrypted format does not match the expected vault version.");
        byte[] key = HMACSHA256.HashData(master, context == null ? header : header.Concat(context).ToArray()), plain = new byte[Chunk], cipher = new byte[Chunk];
        try
        {
            using var aes = new AesGcm(key, 16);
            ulong index = 0;
            while (true)
            {
                byte[] length = new byte[4], nonce = new byte[12], tag = new byte[16];
                input.ReadExactly(length);
                int count = BinaryPrimitives.ReadInt32LittleEndian(length);
                if (count < 0 || count > Chunk) throw new InvalidDataException("Invalid encrypted block length.");
                input.ReadExactly(cipher.AsSpan(0, count)); input.ReadExactly(tag);
                BinaryPrimitives.WriteUInt64LittleEndian(nonce.AsSpan(4), index++);
                aes.Decrypt(nonce, cipher.AsSpan(0, count), tag, plain.AsSpan(0, count), header.Concat(nonce).Concat(length).ToArray());
                if (count == 0)
                {
                    if (input.ReadByte() != -1) throw new InvalidDataException("Unexpected trailing data.");
                    return;
                }
                output.Write(plain, 0, count);
            }
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(plain); }
    }

    public static byte[] Seal(byte[] value, byte[] key, byte[]? context = null)
    {
        using var input = new MemoryStream(value); using var output = new MemoryStream();
        Encrypt(input, output, key, context); return output.ToArray();
    }
    public static byte[] Open(byte[] value, byte[] key, byte[]? context = null)
    {
        // Plaintext cannot exceed ciphertext length. Preallocation prevents secret-bearing
        // buffers being abandoned during MemoryStream growth, and Dispose clears this copy.
        using var input = new MemoryStream(value); using var output = new WipingBuffer(value.Length);
        Decrypt(input, output, key, context); return output.ToArray();
    }
    internal static byte[] OpenKey(byte[] value, byte[] wrapping, byte[]? context)
    {
        byte[] key = new byte[32];
        try
        {
            using var input = new MemoryStream(value);
            using var output = new MemoryStream(key, writable: true);
            output.SetLength(0); // Fixed buffer: no ToArray and no second retained key copy.
            Decrypt(input, output, wrapping, context);
            if (output.Length != key.Length) throw new CryptographicException("Invalid data key length.");
            return key;
        }
        catch (Exception error)
        {
            CryptographicOperations.ZeroMemory(key);
            if (error is NotSupportedException) throw new CryptographicException("Invalid data key length.", error);
            throw;
        }
    }
}

internal sealed class WipingBuffer : MemoryStream
{
    public WipingBuffer(int capacity) : base(capacity) { }
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (Position + buffer.Length > Capacity) throw new InvalidDataException("Plaintext exceeds its bounded buffer.");
        long end = Position + buffer.Length;
        if (end > Length) SetLength(end);
        buffer.CopyTo(GetBuffer().AsSpan((int)Position, buffer.Length));
        Position = end;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && TryGetBuffer(out var buffer)) CryptographicOperations.ZeroMemory(buffer.Array!);
        base.Dispose(disposing);
    }
}

public sealed class VaultHeader
{
    public const int CurrentIterations = 1200000;
    public const int LegacyIterations = 600000;
    public int Version { get; set; } = 1;
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int Iterations { get; set; } = CurrentIterations;
    public byte[] Salt { get; set; } = RandomNumberGenerator.GetBytes(32);
    public byte[] WrappedKey { get; set; } = Array.Empty<byte>();
    public bool ExistingFolder { get; set; }
}
public sealed class Entry
{
    public string Path { get; set; } = "";
    public string Object { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Length { get; set; }
    public bool Directory { get; set; }
    public List<NamedStreamEntry> Streams { get; set; } = new();
}
public sealed class NamedStreamEntry
{
    public string Name { get; set; } = "";
    public string Object { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Length { get; set; }
}
public sealed class Manifest
{
    public string VaultId { get; set; } = "";
    public List<Entry> Entries { get; set; } = new();
}

public sealed partial class Vault : IDisposable
{
    public string Root { get; }
    public VaultHeader Header { get; private set; }
    private readonly FileStream lease;
    private readonly FileStream workspaceLease;
    private const string HeaderName = "vault.json";
    public static string LocalRoot { get; internal set; } = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Folderlock");
    public string Workspace => Header.ExistingFolder ? System.IO.Path.Combine(Root, "working") : System.IO.Path.Combine(LocalRoot, "Open", Header.Id);
    public bool HasWorkspace => System.IO.Directory.Exists(Workspace);
    public string[] PendingCleanup => System.IO.Directory.Exists(System.IO.Path.GetDirectoryName(Workspace)!)
        ? System.IO.Directory.GetDirectories(System.IO.Path.GetDirectoryName(Workspace)!, System.IO.Path.GetFileName(Workspace) + ".cleanup-*") : Array.Empty<string>();

    private Vault(string root)
    {
        Root = System.IO.Path.GetFullPath(root);
        SafeTree(Root);
        Header = JsonSerializer.Deserialize<VaultHeader>(ReadBounded(System.IO.Path.Combine(Root, HeaderName), 16384)) ?? throw new InvalidDataException("Invalid vault header.");
        if (Header.Version is not (1 or 2 or 3) || !Guid.TryParseExact(Header.Id, "N", out _) || Header.Salt == null || Header.Salt.Length != 32 ||
            Header.Iterations is not (VaultHeader.CurrentIterations or VaultHeader.LegacyIterations) || Header.WrappedKey == null || Header.WrappedKey.Length > 1024)
            throw new InvalidDataException("Unsupported vault header.");
        lease = new FileStream(System.IO.Path.Combine(Root, ".lease"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            string locks = System.IO.Path.Combine(LocalRoot, "Locks");
            System.IO.Directory.CreateDirectory(locks); SafeTree(locks);
            workspaceLease = new FileStream(System.IO.Path.Combine(locks, Header.Id), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch { lease.Dispose(); throw; }
    }

    public static Vault Load(string root) => new(root);
    public static Vault Create(string root, string password, bool existingFolder = false)
    {
        ValidateSecret(password);
        if (System.IO.Directory.Exists(root) || File.Exists(root)) throw new IOException("Choose a new vault name.");
        SecurityFilesystem.CreatePrivateDirectory(root);
        var header = new VaultHeader { Version = 3, ExistingFolder = existingFolder }; byte[] key = RandomNumberGenerator.GetBytes(32);
        byte[] wrapping = Derive(password, header);
        try
        {
            header.WrappedKey = Blob.Seal(key, wrapping, WrappingContext(header));
            AtomicWrite(System.IO.Path.Combine(root, HeaderName), JsonSerializer.SerializeToUtf8Bytes(header));
            var vault = new Vault(root);
            try
            {
                string snapshot = Guid.NewGuid().ToString("N");
                string folder = System.IO.Path.Combine(root, snapshot); System.IO.Directory.CreateDirectory(folder);
                AtomicWrite(System.IO.Path.Combine(folder, "manifest"), Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(new Manifest { VaultId = header.Id }), key, vault.Context("manifest", snapshot)));
                AtomicWrite(System.IO.Path.Combine(root, "current"), Encoding.ASCII.GetBytes(snapshot));
                return vault;
            }
            catch { vault.Dispose(); throw; }
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(wrapping); }
    }

    public static void ValidateSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.EnumerateRunes().Count() < 16 || secret.Length > 1024 || secret.EnumerateRunes().All(Rune.IsNumber))
            throw new ArgumentException("Use a password or passphrase of 16 to 1024 characters; numeric-only credentials are not accepted. Prefer a generated password or several randomly chosen words.");
    }

    public static string GeneratePassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%*-_";
        var characters = new char[24];
        try
        {
            for (int i = 0; i < characters.Length; i++) characters[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
            return new string(characters);
        }
        finally { Array.Clear(characters); }
    }

    public bool IsLegacy => Header.Version == 1;
    public bool SupportsStreams => Header.Version >= 3;
    internal byte[]? Context(string role, string snapshot = "", string objectId = "") => IsLegacy ? null :
        JsonSerializer.SerializeToUtf8Bytes(new { Domain = Header.Version >= 3 ? "Folderlock/v3" : "Folderlock/v2", Header.Version, Header.Id, Header.ExistingFolder, Role = role, Snapshot = snapshot, Object = objectId });
    private static byte[]? WrappingContext(VaultHeader header) => header.Version == 1 ? null :
        JsonSerializer.SerializeToUtf8Bytes(new { Domain = header.Version >= 3 ? "Folderlock/v3/key-wrap" : "Folderlock/v2/key-wrap", header.Version, header.Id, header.ExistingFolder, Kdf = "PBKDF2-HMAC-SHA256", header.Iterations, Salt = Convert.ToBase64String(header.Salt) });

    private static byte[] Derive(string password, VaultHeader header) =>
        Rfc2898DeriveBytes.Pbkdf2(password, header.Salt, header.Iterations, HashAlgorithmName.SHA256, 32);

    public byte[] PasswordKey(string password)
    {
        byte[] wrapping = Derive(password, Header);
        try
        {
            byte[] key = Blob.OpenKey(Header.WrappedKey, wrapping, WrappingContext(Header));
            try { ReadManifest(key); return key; }
            catch { CryptographicOperations.ZeroMemory(key); throw; }
        }
        finally { CryptographicOperations.ZeroMemory(wrapping); }
    }

    private string Snapshot()
    {
        string id = Encoding.ASCII.GetString(ReadBounded(System.IO.Path.Combine(Root, "current"), 32));
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid snapshot pointer.");
        return System.IO.Path.Combine(Root, id);
    }

    public Manifest ReadManifest(byte[] key)
        => ReadManifest(key, Snapshot());

    private Manifest ReadManifest(byte[] key, string snapshot)
    {
        SafeTree(Root);
        byte[] plain = Blob.Open(ReadBounded(System.IO.Path.Combine(snapshot, "manifest"), 32 * 1024 * 1024), key, Context("manifest", System.IO.Path.GetFileName(snapshot)));
        try
        {
            Manifest manifest = JsonSerializer.Deserialize<Manifest>(plain) ?? throw new InvalidDataException("Invalid manifest.");
            if (manifest.VaultId != Header.Id || manifest.Entries == null || manifest.Entries.Count > 100000) throw new InvalidDataException("Invalid vault identity or too many files.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var objects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int streamCount = 0;
            foreach (var entry in manifest.Entries)
            {
                if (entry == null) throw new InvalidDataException("Invalid null entry.");
                ValidateRelative(entry.Path);
                if (!names.Add(entry.Path.Replace('/', '\\')) || (!entry.Directory && (!Guid.TryParseExact(entry.Object, "N", out _) || entry.Length < 0 ||
                    entry.Sha256 == null || entry.Sha256.Length != 64 || !entry.Sha256.All(Uri.IsHexDigit))))
                    throw new InvalidDataException("Invalid or duplicate entry.");
                if (entry.Streams == null || entry.Streams.Count > AlternateStreams.MaximumPerFile
                    || ((entry.Directory || !SupportsStreams) && entry.Streams.Count != 0)) throw new InvalidDataException("Unsupported alternate stream manifest.");
                if (!entry.Directory && !objects.Add(entry.Object)) throw new InvalidDataException("Duplicate file object.");
                var streamNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var stream in entry.Streams)
                {
                    if (stream == null) throw new InvalidDataException("Null stream entry.");
                    AlternateStreams.ValidateName(stream.Name);
                    if (++streamCount > 100000 || !streamNames.Add(stream.Name) || !Guid.TryParseExact(stream.Object, "N", out _)
                        || !objects.Add(stream.Object) || stream.Length < 0 || stream.Sha256 == null || stream.Sha256.Length != 64
                        || !stream.Sha256.All(Uri.IsHexDigit)) throw new InvalidDataException("Invalid or duplicate stream entry.");
                }
            }
            return manifest;
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public void Unlock(byte[] key)
    {
        string snapshot = Snapshot();
        var manifest = ReadManifest(key, snapshot);
        if (HasWorkspace) { SafeTree(Workspace); return; } // Recover edits left by an interrupted session.
        string openRoot = System.IO.Path.GetDirectoryName(Workspace)!;
        System.IO.Directory.CreateDirectory(openRoot); SafeTree(openRoot);
        string staging = Workspace + ".cleanup-" + Guid.NewGuid().ToString("N");
        SecurityFilesystem.CreatePrivateDirectory(staging);
        try
        {
            foreach (var item in manifest.Entries)
            {
                string destination = System.IO.Path.Combine(staging, item.Path);
                if (item.Directory) { System.IO.Directory.CreateDirectory(destination); continue; }
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination)!);
                using (var input = File.OpenRead(System.IO.Path.Combine(snapshot, item.Object)))
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    Blob.Decrypt(input, output, key, Context("file", System.IO.Path.GetFileName(snapshot), item.Object));
                using (var check = File.OpenRead(destination))
                    if (check.Length != item.Length || Convert.ToHexString(SHA256.HashData(check)) != item.Sha256) throw new CryptographicException("File verification failed.");
                foreach (var stream in item.Streams)
                {
                    using (var input = File.OpenRead(System.IO.Path.Combine(snapshot, stream.Object)))
                    using (var output = new FileStream(destination + ":" + stream.Name + ":$DATA", FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        Blob.Decrypt(input, output, key, StreamContext(item, stream, System.IO.Path.GetFileName(snapshot)));
                        output.Flush(true);
                    }
                }
                using var streams = AlternateStreams.VerifyAndHold(destination, item.Streams);
            }
            System.IO.Directory.Move(staging, Workspace);
        }
        catch
        {
            // Only remove this operation's staging directory after containment/reparse validation.
            try { SecurityFilesystem.DeleteVerified(staging, openRoot, manifest, entry => VerifyObject(entry, key, snapshot)); } catch { /* Preserve partial/changed plaintext for explicit recovery. */ }
            throw;
        }
    }

    public void Lock(byte[] key)
    {
        string previousSnapshot = Snapshot();
        var previous = ReadManifest(key, previousSnapshot); // Authenticate before deleting any previously committed plaintext.
        foreach (string pending in PendingCleanup) SecurityFilesystem.DeleteVerified(pending, System.IO.Path.GetDirectoryName(Workspace)!, previous, entry => VerifyObject(entry, key, previousSnapshot));
        if (!HasWorkspace) return;
        string folder = SaveOpenSnapshot(Workspace, key);
        var manifest = ReadManifest(key, folder);
        // Failure must leave the UI unlocked, because plaintext may still exist.
        string cleanup = Workspace + ".cleanup-" + Guid.NewGuid().ToString("N");
        System.IO.Directory.Move(Workspace, cleanup);
#if FOLDERLOCK_TESTS
        CleanupCheckpoint?.Invoke(cleanup);
#endif
        SecurityFilesystem.DeleteVerified(cleanup, System.IO.Path.GetDirectoryName(Workspace)!, manifest, entry => VerifyObject(entry, key, folder));
    }

    // Commit a verified backup without consuming the open files. Used by both
    // ordinary locking and removal of protection, so their verification stays identical.
    internal string SaveOpenSnapshot(string source, byte[] key)
    {
        ReadManifest(key);
        SafeTree(source); SafeTree(Root);
        ProtectedFolder.RejectExtraStreams(source); // Directory streams are not part of this format.
        string id = Guid.NewGuid().ToString("N"), folder = System.IO.Path.Combine(Root, id);
        System.IO.Directory.CreateDirectory(folder);
        var manifest = new Manifest { VaultId = Header.Id };
        var paths = Walk(source).ToArray();
        if (paths.Length > 100000) throw new IOException("This version supports up to 100,000 entries per vault.");
        int streamCount = 0;
        foreach (string path in paths)
        {
            string relative = System.IO.Path.GetRelativePath(source, path); ValidateRelative(relative);
            bool directory = System.IO.Directory.Exists(path);
            var item = new Entry { Path = relative, Directory = directory };
            AlternateStreams.ValidateSource(path, SupportsStreams);
            if (!directory)
            {
                item.Object = Guid.NewGuid().ToString("N");
                using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                item.Length = input.Length; item.Sha256 = Convert.ToHexString(SHA256.HashData(input)); input.Position = 0;
                string blob = System.IO.Path.Combine(folder, item.Object);
                using (var output = new FileStream(blob, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { Blob.Encrypt(input, output, key, Context("file", id, item.Object)); output.Flush(true); }
                using var encrypted = File.OpenRead(blob);
                using var verify = new HashSink(); Blob.Decrypt(encrypted, verify, key, Context("file", id, item.Object));
                if (verify.Count != item.Length || verify.Finish() != item.Sha256) throw new IOException("Source changed while locking. Close applications using these files and try again.");
                foreach (string name in AlternateStreams.Names(path))
                {
                    if (++streamCount > 100000) throw new IOException("This version supports up to 100,000 alternate streams per vault.");
                    var stream = new NamedStreamEntry { Name = name, Object = Guid.NewGuid().ToString("N") };
                    using var streamInput = AlternateStreams.OpenRead(path, name);
                    stream.Length = streamInput.Length; stream.Sha256 = Convert.ToHexString(SHA256.HashData(streamInput)); streamInput.Position = 0;
                    string streamBlob = System.IO.Path.Combine(folder, stream.Object);
                    using (var output = new FileStream(streamBlob, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    { Blob.Encrypt(streamInput, output, key, StreamContext(item, stream, id)); output.Flush(true); }
                    using var encryptedStream = VerifyEncrypted(stream.Object, stream.Length, stream.Sha256, StreamContext(item, stream, id), key, folder);
                    item.Streams.Add(stream);
                }
            }
            manifest.Entries.Add(item);
        }
        byte[] serialized = JsonSerializer.SerializeToUtf8Bytes(manifest);
        try
        {
            if (serialized.Length > 30 * 1024 * 1024) throw new IOException("Vault manifest is too large for this version.");
            AtomicWrite(System.IO.Path.Combine(folder, "manifest"), Blob.Seal(serialized, key, Context("manifest", id)));
        }
        finally { CryptographicOperations.ZeroMemory(serialized); }
        // Keep the previous encrypted snapshot intact until a complete new snapshot is verified.
        if (!Walk(source).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(paths.OrderBy(x => x, StringComparer.Ordinal)))
            throw new IOException("Folder contents changed while locking. Close applications and try again.");
        foreach (var item in manifest.Entries.Where(x => !x.Directory))
        {
            using var input = new FileStream(System.IO.Path.Combine(source, item.Path), FileMode.Open, FileAccess.Read, FileShare.Read);
            if (input.Length != item.Length || Convert.ToHexString(SHA256.HashData(input)) != item.Sha256)
                throw new IOException("A file changed while locking. Close applications and try again.");
            using var streams = AlternateStreams.VerifyAndHold(System.IO.Path.Combine(source, item.Path), item.Streams);
        }
        AtomicWrite(System.IO.Path.Combine(Root, "current"), Encoding.ASCII.GetBytes(id));
        return folder;
    }

    private IDisposable VerifyObject(Entry entry, byte[] key, string snapshot)
    {
        var held = new AlternateStreams.HeldStreams();
        try
        {
            held.Items.Add(VerifyEncrypted(entry.Object, entry.Length, entry.Sha256, Context("file", System.IO.Path.GetFileName(snapshot), entry.Object), key, snapshot));
            foreach (var stream in entry.Streams)
                held.Items.Add(VerifyEncrypted(stream.Object, stream.Length, stream.Sha256, StreamContext(entry, stream, System.IO.Path.GetFileName(snapshot)), key, snapshot));
            return held;
        }
        catch { held.Dispose(); throw; }
    }

    public string RemoveProtection(string destination, byte[] key)
    {
        if (Header.ExistingFolder) throw new InvalidOperationException("Use the existing-folder removal workflow.");
        destination = LaunchRequest.NormalizePath(destination);
        ProtectedFolder.ValidateLocation(destination);
        if (File.Exists(destination) || System.IO.Directory.Exists(destination)) throw new IOException("Choose a new output folder. Existing files will not be overwritten.");
        ReadManifest(key);
        if (PendingCleanup.Length != 0) throw new IOException("Resolve recovery copies before removing protection. Keep every recovery directory.");
        Unlock(key);
        string snapshot = SaveOpenSnapshot(Workspace, key);
        var manifest = ReadManifest(key, snapshot);
        string parent = System.IO.Path.GetDirectoryName(destination)!;
        if (!System.IO.Directory.Exists(parent)) throw new DirectoryNotFoundException("Choose an existing parent folder for the restored files.");
        string staging = System.IO.Path.Combine(parent, ".Folderlock-export-" + Guid.NewGuid().ToString("N"));
        SecurityFilesystem.CreatePrivateDirectory(staging);
        try
        {
            foreach (var entry in manifest.Entries)
            {
                string target = System.IO.Path.Combine(staging, entry.Path);
                if (entry.Directory) { System.IO.Directory.CreateDirectory(target); continue; }
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                AlternateStreams.CopyFile(System.IO.Path.Combine(Workspace, entry.Path), target, SupportsStreams);
                using var file = File.OpenRead(target);
                if (file.Length != entry.Length || Convert.ToHexString(SHA256.HashData(file)) != entry.Sha256) throw new IOException("Restored contents changed during removal.");
                using var streams = AlternateStreams.VerifyAndHold(target, entry.Streams);
                using var encrypted = VerifyObject(entry, key, snapshot);
            }
            var expected = manifest.Entries.Select(e => e.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
            if (!Walk(staging).Select(p => System.IO.Path.GetRelativePath(staging, p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).SequenceEqual(expected, StringComparer.OrdinalIgnoreCase))
                throw new IOException("Restored folder contents changed during removal.");
            System.IO.Directory.Move(staging, destination); // Atomic publish on the destination volume; never overwrite.
            SecurityFilesystem.DeleteVerified(Workspace, System.IO.Path.GetDirectoryName(Workspace)!, manifest, entry => VerifyObject(entry, key, snapshot));
            return destination;
        }
        catch (Exception error)
        {
            throw new IOException("Removal did not finish. Keep the vault, its working files, and any restored copies at " + destination
                + " or " + staging + ". " + error.Message, error);
        }
    }
    private byte[]? StreamContext(Entry file, NamedStreamEntry stream, string snapshot) =>
        Context("stream", snapshot, file.Object + "/" + stream.Name + "/" + stream.Object);
    private static IDisposable VerifyEncrypted(string objectId, long length, string hash, byte[]? context, byte[] key, string snapshot)
    {
        var input = new FileStream(System.IO.Path.Combine(snapshot, objectId), FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            using var verify = new HashSink(); Blob.Decrypt(input, verify, key, context);
            if (verify.Count != length || verify.Finish() != hash) throw new CryptographicException("Encrypted recovery copy failed verification.");
            return input;
        }
        catch { input.Dispose(); throw; }
    }
#if FOLDERLOCK_TESTS
    internal Action<string>? CleanupCheckpoint { get; set; }
#endif

    public static IEnumerable<string> Walk(string root)
    {
        CheckLink(root);
        foreach (string path in System.IO.Directory.EnumerateFileSystemEntries(root))
        {
            CheckLink(path); yield return path;
            if (System.IO.Directory.Exists(path)) foreach (string child in Walk(path)) yield return child;
        }
    }
    public static void SafeTree(string root)
    {
        for (var info = new DirectoryInfo(System.IO.Path.GetFullPath(root)); info != null; info = info.Parent)
            if (info.Exists) CheckLink(info.FullName);
        if (System.IO.Directory.Exists(root)) foreach (var _ in Walk(root)) { }
    }
    private static void CheckLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders, junctions and cloud placeholders are not supported. Use a local folder.");
    }
    public static void ValidateRelative(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || System.IO.Path.IsPathRooted(path) || path.Contains(':')) throw new InvalidDataException("Unsafe file path.");
        foreach (string part in path.Split(new[] { '/', '\\' }))
        {
            string device = part.Split('.')[0].ToUpperInvariant();
            if (part is "" or "." or ".." || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 ||
                device is "CON" or "PRN" or "AUX" or "NUL" || (device.Length == 4 && (device.StartsWith("COM") || device.StartsWith("LPT")) && char.IsDigit(device[3])))
                throw new InvalidDataException("Unsafe or unsupported file name.");
        }
    }
    public static void DeleteManaged(string path, string parent)
    {
        string full = System.IO.Path.GetFullPath(path), boundary = System.IO.Path.GetFullPath(parent).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
        if (!full.StartsWith(boundary, StringComparison.OrdinalIgnoreCase) || full.Equals(boundary.TrimEnd(System.IO.Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Refusing to remove a folder outside the app workspace.");
        SafeTree(full);
        if (System.IO.Directory.Exists(full)) System.IO.Directory.Delete(full, true);
    }
    public static byte[] ReadBounded(string path, int maximum)
    {
        using var input = File.OpenRead(path);
        if (input.Length > maximum) throw new InvalidDataException("Metadata size exceeds the limit.");
        byte[] bytes = new byte[checked((int)input.Length)]; input.ReadExactly(bytes); return bytes;
    }
    public static void AtomicWrite(string path, byte[] bytes) => AtomicWrite(path, bytes, overwrite: true);
    private static void AtomicWrite(string path, byte[] bytes, bool overwrite)
    {
        string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { output.Write(bytes); output.Flush(true); }
        File.Move(temp, path, overwrite);
    }
    public void Dispose() { workspaceLease.Dispose(); lease.Dispose(); }
}

internal sealed class HashSink : Stream
{
    private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    public long Count { get; private set; }
    public string Finish() => Convert.ToHexString(hash.GetHashAndReset());
    public override void Write(byte[] buffer, int offset, int count) { hash.AppendData(buffer, offset, count); Count += count; }
    public override void Write(ReadOnlySpan<byte> buffer) { hash.AppendData(buffer); Count += buffer.Length; }
    protected override void Dispose(bool disposing) { if (disposing) hash.Dispose(); base.Dispose(disposing); }
    public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true;
    public override long Length => Count; public override long Position { get => Count; set => throw new NotSupportedException(); }
    public override void Flush() { } public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
    public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException();
}
