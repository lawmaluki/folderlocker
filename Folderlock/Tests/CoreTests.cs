using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Folderlock.Tests;

public static class CoreTests
{
    private static int passed;
    private static void Check(bool value, string name) { if (!value) throw new Exception("FAILED: " + name); passed++; Console.WriteLine("PASS: " + name); }
    private static void Reject(Action action, string name)
    {
        try { action(); } catch { passed++; Console.WriteLine("PASS: " + name); return; }
        throw new Exception("FAILED: accepted " + name);
    }
    private static void Accept(Action action, string name)
    {
        try { action(); }
        catch { throw new Exception("FAILED: rejected " + name); }
        passed++; Console.WriteLine("PASS: " + name);
    }
    public static int Run()
    {
        passed = 0;
        byte[] key = RandomNumberGenerator.GetBytes(32);
        foreach (int count in new[] { 0, 1, Blob.Chunk - 1, Blob.Chunk, Blob.Chunk + 1, 3 * Blob.Chunk + 13 })
        {
            byte[] data = RandomNumberGenerator.GetBytes(count), sealedData = Blob.Seal(data, key);
            Check(Blob.Open(sealedData, key).SequenceEqual(data), "round trip " + count);
            Reject(() => Blob.Open(sealedData, RandomNumberGenerator.GetBytes(32)), "wrong key " + count);
            Reject(() => Blob.Open(sealedData[..^1], key), "truncation " + count);
            byte[] tampered = (byte[])sealedData.Clone(); tampered[40] ^= 1;
            Reject(() => Blob.Open(tampered, key), "tampering " + count);
            Reject(() => Blob.Open(sealedData.Concat(new byte[] { 0 }).ToArray(), key), "appended data " + count);
        }
        byte[] sample = Blob.Seal(new byte[] { 1, 2, 3 }, key);
        sample[4] ^= 1; Reject(() => Blob.Open(sample, key), "header binding");
        foreach (string path in new[] { "../escape", "C:\\escape", "a/../../b", "file:secret", "CON", "a/NUL.txt", "a//b", "trailing.", "trailing " })
            Reject(() => Vault.ValidateRelative(path), "unsafe path " + path);
        string parent = Path.Combine(Path.GetTempPath(), "Folderlock-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        Vault.LocalRoot = Path.Combine(parent, "AppData");
        string vaultPath = Path.Combine(parent, "test.folderlock");
        try
        {
            Reject(() => Vault.ValidateSecret(new string('a', 15)), "15-character password rejected");
            Reject(() => Vault.ValidateSecret("1234567890123456"), "numeric-only password rejected");
            Accept(() => Vault.ValidateSecret(new string('a', 16)), "16-character password accepted");
            Accept(() => Vault.ValidateSecret("correct horse battery staple!"), "long passphrase accepted");
            string helloRoot = Path.Combine(Vault.LocalRoot, "Hello");
            Directory.CreateDirectory(helloRoot);
            string legacyHelloPath = Path.Combine(helloRoot, Guid.NewGuid().ToString("N") + ".key");
            string unrelatedPath = Path.Combine(helloRoot, "not-a-vault.key");
            File.WriteAllBytes(legacyHelloPath, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(unrelatedPath, new byte[] { 4, 5, 6 });
            Check(LegacyHelloKeyStore.RemoveAll() == 1 && !File.Exists(legacyHelloPath) && File.Exists(unrelatedPath), "legacy Hello cleanup removes only vault key files");

            using var vault = Vault.Create(vaultPath, "test-only passphrase 123!");
            Check(vault.Header.Iterations == VaultHeader.CurrentIterations, "new vault uses strengthened password KDF work factor");
            Reject(() => Vault.Load(vaultPath), "exclusive vault access");
            string clone = Path.Combine(parent, "clone.folderlock"); Directory.CreateDirectory(clone);
            File.Copy(Path.Combine(vaultPath, "vault.json"), Path.Combine(clone, "vault.json"));
            Reject(() => Vault.Load(clone), "copied vault cannot share an active workspace");
            Reject(() => vault.PasswordKey("incorrect password"), "wrong password");
            byte[] master = vault.PasswordKey("test-only passphrase 123!");
            try
            {
                vault.Unlock(master);
                Check(vault.HasWorkspace, "empty vault unlock");
                Directory.CreateDirectory(Path.Combine(vault.Workspace, "nested", "empty"));
                File.WriteAllText(Path.Combine(vault.Workspace, "nested", "hello.txt"), "Hello from Nairobi 🌍");
                byte[] large = RandomNumberGenerator.GetBytes(Blob.Chunk + 83);
                File.WriteAllBytes(Path.Combine(vault.Workspace, "large.bin"), large);
                vault.Lock(master);
                Check(!vault.HasWorkspace && vault.PendingCleanup.Length == 0, "lock removes working copy");
                vault.Unlock(master);
                Check(File.ReadAllText(Path.Combine(vault.Workspace, "nested", "hello.txt")) == "Hello from Nairobi 🌍", "unicode content");
                Check(Directory.Exists(Path.Combine(vault.Workspace, "nested", "empty")), "empty directories");
                Check(File.ReadAllBytes(Path.Combine(vault.Workspace, "large.bin")).SequenceEqual(large), "large file persistence");
                File.WriteAllText(Path.Combine(vault.Workspace, "recovery.txt"), "unsaved edits");
                vault.Unlock(master);
                Check(File.ReadAllText(Path.Combine(vault.Workspace, "recovery.txt")) == "unsaved edits", "interrupted session preserves edits");
                string pointer = File.ReadAllText(Path.Combine(vaultPath, "current"));
                using (var hold = new FileStream(Path.Combine(vault.Workspace, "large.bin"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Reject(() => vault.Lock(master), "busy file rejects lock");
                Check(vault.HasWorkspace && File.ReadAllText(Path.Combine(vaultPath, "current")) == pointer, "failed lock preserves prior snapshot and working copy");
                vault.Lock(master);
                vault.Unlock(master);
                Check(File.ReadAllText(Path.Combine(vault.Workspace, "recovery.txt")) == "unsaved edits", "retry persists edits");
                vault.Lock(master);
                string snapshot = File.ReadAllText(Path.Combine(vaultPath, "current"));
                var manifest = vault.ReadManifest(master);
                string blob = Path.Combine(vaultPath, snapshot, manifest.Entries.First(e => !e.Directory).Object);
                byte[] broken = File.ReadAllBytes(blob); broken[^1] ^= 1; File.WriteAllBytes(blob, broken);
                Reject(() => vault.Unlock(master), "damaged vault rejects unlock");
                Check(!vault.HasWorkspace && vault.PendingCleanup.Length > 0, "failed restore preserves recovery plaintext when ciphertext is damaged");
                Reject(() => Vault.DeleteManaged(parent, Path.Combine(parent, "child")), "deletion containment");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(master);
                if (vault.HasWorkspace) Vault.DeleteManaged(vault.Workspace, Path.Combine(Vault.LocalRoot, "Open"));
            }

            string legacyPath = Path.Combine(parent, "legacy.folderlock");
            const string legacyPassword = "legacy test password 2024!";
            Directory.CreateDirectory(legacyPath);
            var legacyHeader = new VaultHeader { Iterations = VaultHeader.LegacyIterations };
            byte[] legacyDataKey = RandomNumberGenerator.GetBytes(32);
            byte[] legacyWrappingKey = Rfc2898DeriveBytes.Pbkdf2(legacyPassword, legacyHeader.Salt, legacyHeader.Iterations, HashAlgorithmName.SHA256, 32);
            try
            {
                legacyHeader.WrappedKey = Blob.Seal(legacyDataKey, legacyWrappingKey);
                File.WriteAllBytes(Path.Combine(legacyPath, "vault.json"), JsonSerializer.SerializeToUtf8Bytes(legacyHeader));
                string snapshot = Guid.NewGuid().ToString("N");
                string snapshotPath = Path.Combine(legacyPath, snapshot);
                Directory.CreateDirectory(snapshotPath);
                File.WriteAllBytes(Path.Combine(snapshotPath, "manifest"), Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(new Manifest { VaultId = legacyHeader.Id }), legacyDataKey));
                File.WriteAllText(Path.Combine(legacyPath, "current"), snapshot);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(legacyDataKey);
                CryptographicOperations.ZeroMemory(legacyWrappingKey);
            }
            using (var legacyVault = Vault.Load(legacyPath))
            {
                byte[] legacyKey = legacyVault.PasswordKey(legacyPassword);
                try { Check(legacyVault.Header.Iterations == VaultHeader.LegacyIterations, "legacy vault KDF remains readable"); }
                finally { CryptographicOperations.ZeroMemory(legacyKey); }
            }
        }
        finally { Vault.DeleteManaged(parent, Path.GetTempPath()); CryptographicOperations.ZeroMemory(key); }
        Console.WriteLine("Passed " + passed + " checks."); return passed;
    }
}
