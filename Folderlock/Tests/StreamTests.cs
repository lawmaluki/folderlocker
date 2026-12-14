using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Folderlock.Tests;

internal static class StreamTests
{
    private const string Password = "test alternate streams passphrase!";
    private static int passed;
    private static void Check(bool value, string name)
    { if (!value) throw new Exception("FAILED: " + name); passed++; Console.WriteLine("PASS: " + name); }
    private static void Reject(Action action, string name)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or CryptographicException or JsonException)
        { Check(true, name); return; }
        throw new Exception("FAILED: accepted " + name);
    }
    internal static void Run()
    {
        passed = 0;
        string root = Path.Combine(Environment.CurrentDirectory, "Folderlock-streams-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string prior = Vault.LocalRoot; Vault.LocalRoot = Path.Combine(root, "state");
        try
        {
            RoundTrip(root);
            foreach (string mode in new[] { "change", "add", "remove", "ciphertext" }) CleanupFailure(root, mode);
            BusyStream(root);
            ManifestSafety(root);
            VersionBoundary(root);
            VersionTwo(root);
            Console.WriteLine("Passed " + passed + " alternate-stream checks.");
        }
        finally { Vault.LocalRoot = prior; Vault.DeleteManaged(root, Environment.CurrentDirectory); }
    }
    private static void RoundTrip(string root)
    {
        string source = Path.Combine(root, "PDFs"); Directory.CreateDirectory(source);
        string pdf = Path.Combine(source, "V4.pdf"); File.WriteAllText(pdf, "PDF body - synthetic");
        byte[] zone = Encoding.UTF8.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=https://example.invalid/test.pdf\r\n");
        byte[] large = RandomNumberGenerator.GetBytes(Blob.Chunk + 39);
        File.WriteAllBytes(pdf + ":Zone.Identifier", zone);
        File.WriteAllBytes(pdf + ":metadata Ω", large);
        File.WriteAllBytes(pdf + ":empty", Array.Empty<byte>());
        string copy = Path.Combine(root, "imported.pdf");
        AlternateStreams.CopyFile(pdf, copy, true);
        Check(File.ReadAllBytes(copy + ":Zone.Identifier").SequenceEqual(zone) && File.ReadAllBytes(copy + ":metadata Ω").SequenceEqual(large), "import preserves download marker and multi-chunk Unicode stream");
        Reject(() => AlternateStreams.CopyFile(pdf, Path.Combine(root, "old-import.pdf"), false), "old-format import refuses streams before copying");
        Check(!File.Exists(Path.Combine(root, "old-import.pdf")), "old-format import leaves no lossy destination");
        var folder = ProtectedFolder.Prepare(source, Password);
        using (folder.Vault)
        {
            Check(folder.Vault.Header.Version == 3, "stream-aware vault uses explicitly incompatible version 3");
            byte[] key = folder.Vault.PasswordKey(Password);
            try
            {
                folder.Lock(key);
                Check(!Directory.Exists(source) && !folder.Vault.HasWorkspace, "stream-bearing original removed only after verified locking");
                var entry = folder.Vault.ReadManifest(key).Entries.Single(e => !e.Directory);
                Check(entry.Streams.Count == 3 && entry.Streams.All(s => Guid.TryParseExact(s.Object, "N", out _)), "encrypted manifest maps each named stream to its own object");
                folder.Unlock(key);
                Check(File.ReadAllText(pdf) == "PDF body - synthetic", "file body survives stream-aware restoration");
                Check(File.ReadAllBytes(pdf + ":Zone.Identifier").SequenceEqual(zone), "Windows download-origin marker restored byte for byte");
                Check(File.ReadAllBytes(pdf + ":metadata Ω").SequenceEqual(large), "large binary Unicode stream restored byte for byte");
                Check(File.ReadAllBytes(pdf + ":empty").Length == 0 && AlternateStreams.Names(pdf).Length == 3, "empty named stream remains present");
                File.WriteAllText(pdf + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=4\r\n");
                folder.Lock(key); folder.Unlock(key);
                Check(File.ReadAllText(pdf + ":Zone.Identifier").Contains("ZoneId=4", StringComparison.Ordinal), "edits to streams survive relock and restore");
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        string directory = Path.Combine(root, "directory-stream"); Directory.CreateDirectory(directory);
        File.WriteAllText(directory + ":extra", "directory metadata");
        Reject(() => ProtectedFolder.ValidateSource(directory), "directory streams rejected before conversion");
        Check(File.ReadAllText(directory + ":extra") == "directory metadata", "rejected directory metadata remains intact");
        File.Delete(directory + ":extra"); // Isolated fixture; production never strips streams.
    }
    private static void CleanupFailure(string root, string mode)
    {
        using var vault = Vault.Create(Path.Combine(root, mode + ".folderlock"), Password);
        byte[] key = vault.PasswordKey(Password);
        try
        {
            vault.Unlock(key);
            string file = Path.Combine(vault.Workspace, "file.txt"); File.WriteAllText(file, "retained body"); File.WriteAllText(file + ":Zone.Identifier", "original marker");
            string? recovery = null;
            vault.CleanupCheckpoint = path =>
            {
                recovery = path; string moved = Path.Combine(path, "file.txt");
                if (mode == "change") File.WriteAllText(moved + ":Zone.Identifier", "new marker");
                if (mode == "add") File.WriteAllText(moved + ":late", "late data");
                if (mode == "remove") File.Delete(moved + ":Zone.Identifier");
                if (mode == "ciphertext")
                {
                    string snapshot = File.ReadAllText(Path.Combine(vault.Root, "current"));
                    var stream = vault.ReadManifest(key).Entries.Single().Streams.Single();
                    string blob = Path.Combine(vault.Root, snapshot, stream.Object);
                    byte[] damaged = File.ReadAllBytes(blob); damaged[^1] ^= 1; File.WriteAllBytes(blob, damaged);
                }
            };
            Reject(() => vault.Lock(key), "stream " + mode + " blocks plaintext cleanup");
            Check(recovery != null && File.ReadAllText(Path.Combine(recovery, "file.txt")) == "retained body", "stream " + mode + " preserves plaintext base file");
            if (mode == "change") Check(File.ReadAllText(Path.Combine(recovery!, "file.txt") + ":Zone.Identifier") == "new marker", "newer recovery marker is preserved");
            if (mode == "add") Check(File.ReadAllText(Path.Combine(recovery!, "file.txt") + ":late") == "late data", "late added stream is preserved");
            vault.CleanupCheckpoint = null;
            Reject(() => vault.Lock(key), "retry cannot silently consume stream " + mode + " recovery");
            if (mode == "ciphertext")
            {
                Reject(() => vault.Unlock(key), "corrupted stream ciphertext rejects restoration");
                Check(!vault.HasWorkspace && File.Exists(Path.Combine(recovery!, "file.txt")), "corrupt stream restore never publishes incomplete workspace or consumes recovery");
            }
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void BusyStream(string root)
    {
        using var vault = Vault.Create(Path.Combine(root, "busy.folderlock"), Password);
        byte[] key = vault.PasswordKey(Password);
        try
        {
            vault.Unlock(key); string file = Path.Combine(vault.Workspace, "held.pdf"); File.WriteAllText(file, "body"); File.WriteAllText(file + ":metadata", "preserve");
            using (var held = new FileStream(file + ":metadata", FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                Reject(() => vault.Lock(key), "active alternate-stream writer blocks locking");
            Check(File.ReadAllText(file + ":metadata") == "preserve", "busy stream leaves accessible original data intact");
            vault.Lock(key); vault.Unlock(key);
            Check(File.ReadAllText(file + ":metadata") == "preserve", "stream locking succeeds after writer closes");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void ManifestSafety(string root)
    {
        using var vault = Vault.Create(Path.Combine(root, "manifest.folderlock"), Password);
        byte[] key = vault.PasswordKey(Password);
        try
        {
            vault.Unlock(key); string file = Path.Combine(vault.Workspace, "sample"); File.WriteAllText(file, "file"); File.WriteAllText(file + ":extra", "stream"); vault.Lock(key);
            string snapshot = File.ReadAllText(Path.Combine(vault.Root, "current")); string manifestPath = Path.Combine(vault.Root, snapshot, "manifest"); byte[] good = File.ReadAllBytes(manifestPath);
            foreach (string name in new[] { "../escape", "extra:other", "..", "bad\\name", "", "x\0y" })
            {
                var manifest = vault.ReadManifest(key); manifest.Entries[0].Streams[0].Name = name;
                File.WriteAllBytes(manifestPath, Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(manifest), key, vault.Context("manifest", snapshot)));
                Reject(() => vault.ReadManifest(key), "unsafe stream name rejected: " + name.Replace('\0', '?'));
                File.WriteAllBytes(manifestPath, good);
            }
            var duplicate = vault.ReadManifest(key); duplicate.Entries[0].Streams.Add(duplicate.Entries[0].Streams[0]);
            File.WriteAllBytes(manifestPath, Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(duplicate), key, vault.Context("manifest", snapshot)));
            Reject(() => vault.ReadManifest(key), "duplicate stream names and objects rejected"); File.WriteAllBytes(manifestPath, good);
            var item = vault.ReadManifest(key).Entries.Single(); string blob = Path.Combine(vault.Root, snapshot, item.Streams.Single().Object);
            File.Copy(Path.Combine(vault.Root, snapshot, item.Object), blob, true);
            Reject(() => vault.Unlock(key), "file ciphertext cannot replace a named stream object");
            Check(!vault.HasWorkspace, "stream role substitution never publishes a restored workspace");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void VersionBoundary(string root)
    {
        string path = Path.Combine(root, "version-boundary.folderlock");
        using (var vault = Vault.Create(path, Password)) { }
        string headerPath = Path.Combine(path, "vault.json"); byte[] original = File.ReadAllBytes(headerPath);
        var header = JsonSerializer.Deserialize<VaultHeader>(original)!; header.Version = 2;
        File.WriteAllBytes(headerPath, JsonSerializer.SerializeToUtf8Bytes(header));
        Reject(() => { using var downgraded = Vault.Load(path); byte[] secret = downgraded.PasswordKey(Password); CryptographicOperations.ZeroMemory(secret); },
            "version-3 header cannot downgrade to version 2 by editing its version field");
        File.WriteAllBytes(headerPath, original);
        using var restored = Vault.Load(path); byte[] key = restored.PasswordKey(Password);
        try { Check(restored.SupportsStreams, "original version-3 header remains usable after rejected downgrade"); }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void VersionTwo(string root)
    {
        string path = Path.Combine(root, "v2.folderlock"); Directory.CreateDirectory(path);
        var header = new VaultHeader { Version = 2 }; byte[] key = RandomNumberGenerator.GetBytes(32);
        byte[] wrapping = Rfc2898DeriveBytes.Pbkdf2(Password, header.Salt, header.Iterations, HashAlgorithmName.SHA256, 32);
        try
        {
            byte[] context = JsonSerializer.SerializeToUtf8Bytes(new { Domain = "Folderlock/v2/key-wrap", header.Version, header.Id, header.ExistingFolder, Kdf = "PBKDF2-HMAC-SHA256", header.Iterations, Salt = Convert.ToBase64String(header.Salt) });
            header.WrappedKey = Blob.Seal(key, wrapping, context); File.WriteAllBytes(Path.Combine(path, "vault.json"), JsonSerializer.SerializeToUtf8Bytes(header));
            string id = Guid.NewGuid().ToString("N"); Directory.CreateDirectory(Path.Combine(path, id));
            context = JsonSerializer.SerializeToUtf8Bytes(new { Domain = "Folderlock/v2", header.Version, header.Id, header.ExistingFolder, Role = "manifest", Snapshot = id, Object = "" });
            File.WriteAllBytes(Path.Combine(path, id, "manifest"), Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(new Manifest { VaultId = header.Id }), key, context));
            File.WriteAllText(Path.Combine(path, "current"), id);
            using var vault = Vault.Load(path); byte[] recovered = vault.PasswordKey(Password);
            try
            {
                Check(recovered.SequenceEqual(key) && !vault.SupportsStreams, "version-2 fixture remains readable with original cryptographic contexts");
                vault.Unlock(recovered); string file = Path.Combine(vault.Workspace, "v2.txt"); File.WriteAllText(file, "old file"); vault.Lock(recovered); vault.Unlock(recovered);
                Check(File.ReadAllText(file) == "old file", "version-2 fixture still relocks and restores ordinary files");
                File.WriteAllText(file + ":Zone.Identifier", "keep marker");
                Reject(() => vault.Lock(recovered), "version-2 vault refuses unsupported streams without silent upgrade");
                Check(File.ReadAllText(file + ":Zone.Identifier") == "keep marker", "version-2 failure preserves unsupported stream");
            }
            finally { CryptographicOperations.ZeroMemory(recovered); }
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(wrapping); }
    }
}
