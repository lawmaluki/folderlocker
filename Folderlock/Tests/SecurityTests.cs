using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Folderlock.Tests;

public static class SecurityTests
{
    private static int passed;
    private const string Password = "test-only security passphrase!";
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAILED: " + name);
        passed++; Console.WriteLine("PASS: " + name);
    }
    private static void Reject<T>(Action action, string name) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, name); return; }
        throw new Exception("FAILED: accepted " + name);
    }

    public static void Run()
    {
        passed = 0;
        string root = Path.Combine(Environment.CurrentDirectory, "Folderlock-security-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string prior = Vault.LocalRoot; Vault.LocalRoot = Path.Combine(root, "state");
        try
        {
            CleanupLegacy();
            BuffersAndContexts();
            HeaderIntegrity(root);
            MetadataSubstitution(root);
            LateCleanup(root);
            CorruptedCommit(root);
            PrivatePermissions(root);
            LegacyRecovery(root, existingFolder: false);
            LegacyRecovery(root, existingFolder: true);
            Reject<ArgumentException>(() => Vault.ValidateSecret("١٢٣٤٥٦٧٨٩٠١٢٣٤٥٦"), "Unicode numeric credential rejected");
            Reject<ArgumentException>(() => Vault.ValidateSecret(string.Concat(Enumerable.Repeat("😀", 8))), "eight surrogate pairs do not count as sixteen characters");
            Vault.ValidateSecret(string.Concat(Enumerable.Repeat("😀", 16)));
            Check(true, "sixteen Unicode scalar characters accepted without normalization");
            string generated = Vault.GeneratePassword(); Vault.ValidateSecret(generated);
            Check(generated.Length == 24, "generated credential meets password policy");
            string suffix = "-test-" + Guid.NewGuid().ToString("N");
            using (var instance = AppInstance.TryAcquire(suffix))
            {
                Check(instance != null, "first cooperative instance obtains mutex");
                Check(Task.Run(() => { using var duplicate = AppInstance.TryAcquire(suffix); return duplicate == null; }).Result,
                    "second thread cannot acquire held instance mutex");
            }
            using (var reopened = AppInstance.TryAcquire(suffix)) Check(reopened != null, "mutex released on instance disposal");
            Console.WriteLine("Passed " + passed + " security regression checks.");
        }
        finally { Vault.LocalRoot = prior; Vault.DeleteManaged(root, Environment.CurrentDirectory); }
    }

    private static void CleanupLegacy()
    {
        string directory = Path.Combine(Vault.LocalRoot, "Hello"); Directory.CreateDirectory(directory);
        string id = Guid.NewGuid().ToString("N");
        string completed = Path.Combine(directory, id + ".key"), temp = completed + ".tmp-" + Guid.NewGuid().ToString("N");
        string unrelated = completed + ".tmp-not-a-guid";
        foreach (string path in new[] { completed, temp, unrelated }) File.WriteAllText(path, "synthetic cache");
        Check(LegacyHelloKeyStore.RemoveAll() == 2, "completed and interrupted legacy cache writes removed");
        Check(!File.Exists(completed) && !File.Exists(temp) && File.Exists(unrelated), "cleanup preserves unrelated filenames");
        File.WriteAllText(completed, "synthetic cache");
        using (var held = new FileStream(completed, FileMode.Open, FileAccess.Read, FileShare.None))
            Reject<IOException>(() => LegacyHelloKeyStore.RemoveAll(), "blocked legacy cleanup reports failure");
        Check(File.Exists(completed), "blocked cache remains available for explicit retry");
        Check(LegacyHelloKeyStore.RemoveAll() == 1, "legacy cache cleanup retries after handle closes");
    }

    private static void BuffersAndContexts()
    {
        byte[] key = RandomNumberGenerator.GetBytes(32), context = "file/context"u8.ToArray();
        try
        {
            byte[] cipher = Blob.Seal("synthetic data"u8.ToArray(), key, context);
            Check(Encoding.UTF8.GetString(Blob.Open(cipher, key, context)) == "synthetic data", "version-2 contextual blob round trip");
            Reject<CryptographicException>(() => Blob.Open(cipher, key, "manifest/context"u8.ToArray()), "different object role rejected");
            Reject<InvalidDataException>(() => Blob.Open(cipher, key), "contextual blob cannot downgrade to version 1");
            Reject<InvalidDataException>(() => Blob.Open(Blob.Seal(new byte[0], key), key, context), "legacy blob cannot be inserted into version 2");
            foreach (int size in new[] { 0, 31, 33 })
                Reject<CryptographicException>(() => Blob.OpenKey(Blob.Seal(new byte[size], key, context), key, context), "invalid wrapped key length " + size);
            byte[] expected = RandomNumberGenerator.GetBytes(32);
            byte[] actual = Blob.OpenKey(Blob.Seal(expected, key, context), key, context);
            try { Check(actual.SequenceEqual(expected), "fixed-size data key unwrap"); }
            finally { CryptographicOperations.ZeroMemory(actual); CryptographicOperations.ZeroMemory(expected); }
            byte[] retained;
            using (var buffer = new WipingBuffer(64))
            {
                buffer.Write(key); retained = buffer.GetBuffer();
                Reject<InvalidDataException>(() => buffer.Write(new byte[65]), "plaintext buffer cannot grow and abandon a secret copy");
            }
            Check(retained.All(b => b == 0), "plaintext buffer wiped on disposal");
            retained = Array.Empty<byte>();
            try
            {
                using var buffer = new WipingBuffer(64); buffer.Write(key); retained = buffer.GetBuffer();
                throw new IOException("synthetic failure");
            }
            catch (IOException) { }
            Check(retained.All(b => b == 0), "plaintext buffer wiped during exception unwinding");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    private static void HeaderIntegrity(string root)
    {
        string path = Path.Combine(root, "header.folderlock");
        using (var created = Vault.Create(path, Password, existingFolder: true)) Check(created.Header.Version == 3, "new vault uses version 3");
        string headerPath = Path.Combine(path, "vault.json"); byte[] good = File.ReadAllBytes(headerPath);
        foreach (string field in new[] { "mode", "id", "iterations", "salt" })
        {
            var header = JsonSerializer.Deserialize<VaultHeader>(good)!;
            switch (field)
            {
                case "mode": header.ExistingFolder = false; break;
                case "id": header.Id = Guid.NewGuid().ToString("N"); break;
                case "iterations": header.Iterations = VaultHeader.LegacyIterations; break;
                case "salt": header.Salt[0] ^= 1; break;
            }
            File.WriteAllBytes(headerPath, JsonSerializer.SerializeToUtf8Bytes(header));
            Reject<CryptographicException>(() => Authenticate(path, Password), "tampered header " + field + " rejected");
        }
        var downgrade = JsonSerializer.Deserialize<VaultHeader>(good)!; downgrade.Version = 1;
        File.WriteAllBytes(headerPath, JsonSerializer.SerializeToUtf8Bytes(downgrade));
        Reject<InvalidDataException>(() => Authenticate(path, Password), "header version downgrade rejected");
        File.WriteAllBytes(headerPath, good); Authenticate(path, Password);
        Check(true, "original header remains recoverable after rejected modifications");
    }

    private static void Authenticate(string path, string password)
    {
        using var vault = Vault.Load(path); byte[] key = vault.PasswordKey(password); CryptographicOperations.ZeroMemory(key);
    }

    private static void MetadataSubstitution(string root)
    {
        using var vault = Vault.Create(Path.Combine(root, "roles.folderlock"), Password);
        byte[] key = vault.PasswordKey(Password);
        try
        {
            vault.Unlock(key);
            File.WriteAllBytes(Path.Combine(vault.Workspace, "document.json"), JsonSerializer.SerializeToUtf8Bytes(new Manifest { VaultId = vault.Header.Id }));
            File.WriteAllText(Path.Combine(vault.Workspace, "keep.txt"), "keep my data");
            vault.Lock(key);
            string snapshot = Path.Combine(vault.Root, File.ReadAllText(Path.Combine(vault.Root, "current")));
            var original = vault.ReadManifest(key);
            string manifestPath = Path.Combine(snapshot, "manifest"); byte[] good = File.ReadAllBytes(manifestPath);
            File.Copy(Path.Combine(snapshot, original.Entries.Single(e => e.Path == "document.json").Object), manifestPath, true);
            Reject<CryptographicException>(() => vault.ReadManifest(key), "encrypted document cannot replace manifest");
            Check(!vault.HasWorkspace, "rejected manifest does not publish plaintext");
            File.WriteAllBytes(manifestPath, good); vault.Unlock(key);
            Check(File.ReadAllText(Path.Combine(vault.Workspace, "keep.txt")) == "keep my data", "original data survives rejected manifest substitution");
            vault.Lock(key);
            string next = Path.Combine(vault.Root, File.ReadAllText(Path.Combine(vault.Root, "current")), "manifest");
            File.Copy(manifestPath, next, true);
            Reject<CryptographicException>(() => vault.ReadManifest(key), "manifest cannot be transplanted to a different snapshot");
        }
        finally { CryptographicOperations.ZeroMemory(key); }

        string source = Path.Combine(root, "binding-source"); Directory.CreateDirectory(source); File.WriteAllText(Path.Combine(source, "keep.txt"), "protected");
        var protectedFolder = ProtectedFolder.Prepare(source, Password);
        using (protectedFolder.Vault)
        {
            byte[] folderKey = protectedFolder.Vault.PasswordKey(Password);
            try
            {
                File.WriteAllText(Path.Combine(source, "binding.json"), JsonSerializer.Serialize(new { VaultId = protectedFolder.Vault.Header.Id, Name = "redirected", Open = false, DirectoryId = "" }));
                protectedFolder.Lock(folderKey);
                string snapshot = Path.Combine(protectedFolder.Vault.Root, File.ReadAllText(Path.Combine(protectedFolder.Vault.Root, "current")));
                var document = protectedFolder.Vault.ReadManifest(folderKey).Entries.Single(e => e.Path == "binding.json");
                File.Copy(Path.Combine(snapshot, document.Object), Path.Combine(protectedFolder.Vault.Root, "folder.binding"), true);
                Reject<CryptographicException>(() => protectedFolder.Unlock(folderKey), "encrypted document cannot replace folder binding");
                Check(!Directory.Exists(source) && !Directory.Exists(Path.Combine(root, "redirected")), "rejected binding cannot redirect restoration");
            }
            finally { CryptographicOperations.ZeroMemory(folderKey); }
        }
    }

    private static void LateCleanup(string root)
    {
        foreach (bool addition in new[] { false, true })
        {
            using var vault = Vault.Create(Path.Combine(root, "late-" + addition + ".folderlock"), Password);
            byte[] key = vault.PasswordKey(Password);
            try
            {
                vault.Unlock(key); File.WriteAllText(Path.Combine(vault.Workspace, "keep.txt"), "committed contents");
                vault.CleanupCheckpoint = cleanup => File.WriteAllText(Path.Combine(cleanup, addition ? "new.txt" : "keep.txt"), "late changes must survive");
                Reject<IOException>(() => vault.Lock(key), "late " + (addition ? "addition" : "edit") + " prevents successful cleanup");
                vault.CleanupCheckpoint = null;
                string pending = vault.PendingCleanup.Single(), changed = Path.Combine(pending, addition ? "new.txt" : "keep.txt");
                Check(File.ReadAllText(changed) == "late changes must survive", "late plaintext is preserved");
                Reject<IOException>(() => vault.Lock(key), "retry does not silently delete changed cleanup remnants");
                vault.Unlock(key);
                Check(File.ReadAllText(Path.Combine(vault.Workspace, "keep.txt")) == "committed contents", "committed snapshot still restores after cleanup failure");
                Check(File.ReadAllText(changed) == "late changes must survive", "restoration preserves newer recovery copy");
                // Explicitly merge the synthetic recovery data, then remove only this fixture's remainder.
                File.Copy(changed, Path.Combine(vault.Workspace, Path.GetFileName(changed)), true);
                Vault.DeleteManaged(pending, Path.GetDirectoryName(vault.Workspace)!);
                vault.Lock(key);
                Check(!vault.HasWorkspace && vault.PendingCleanup.Length == 0, "lock succeeds after explicit recovery merge");
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
    }

    private static void PrivatePermissions(string root)
    {
        string shared = Path.Combine(root, "shared"); Directory.CreateDirectory(shared);
        var inherited = new DirectoryInfo(shared).GetAccessControl();
        inherited.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(shared).SetAccessControl(inherited);
        using var vault = Vault.Create(Path.Combine(shared, "private.folderlock"), Password, existingFolder: true);
        byte[] key = vault.PasswordKey(Password);
        try
        {
            vault.Unlock(key);
            var acl = new DirectoryInfo(vault.Workspace).GetAccessControl();
            using var user = WindowsIdentity.GetCurrent();
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            Check(acl.AreAccessRulesProtected, "restored staging blocks broad parent permission inheritance");
            Check(acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().All(r =>
                r.AccessControlType != AccessControlType.Allow || r.IdentityReference.Equals(user.User) || r.IdentityReference.Equals(system)), "private staging grants only owner and SYSTEM");
            File.WriteAllText(Path.Combine(vault.Workspace, "private.txt"), "synthetic");
            var fileAcl = new FileInfo(Path.Combine(vault.Workspace, "private.txt")).GetAccessControl();
            Check(!fileAcl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Any(r =>
                r.AccessControlType == AccessControlType.Allow && r.IdentityReference.Equals(new SecurityIdentifier(WellKnownSidType.WorldSid, null))), "restored files do not inherit Everyone access");
            vault.Lock(key);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    private static void CorruptedCommit(string root)
    {
        using var vault = Vault.Create(Path.Combine(root, "corrupt-commit.folderlock"), Password);
        byte[] key = vault.PasswordKey(Password);
        try
        {
            vault.Unlock(key); File.WriteAllText(Path.Combine(vault.Workspace, "keep.txt"), "only recoverable plaintext");
            vault.CleanupCheckpoint = _ =>
            {
                string snapshot = Path.Combine(vault.Root, File.ReadAllText(Path.Combine(vault.Root, "current")));
                string file = Path.Combine(snapshot, vault.ReadManifest(key).Entries.Single().Object);
                byte[] damaged = File.ReadAllBytes(file); damaged[^1] ^= 1; File.WriteAllBytes(file, damaged);
            };
            Reject<CryptographicException>(() => vault.Lock(key), "corrupted committed object blocks deletion of recovery plaintext");
            vault.CleanupCheckpoint = null;
            string pending = vault.PendingCleanup.Single();
            Check(File.ReadAllText(Path.Combine(pending, "keep.txt")) == "only recoverable plaintext", "damaged snapshot preserves the last plaintext copy");
            Reject<CryptographicException>(() => vault.Lock(key), "cleanup retry re-verifies encrypted objects");
            Check(File.Exists(Path.Combine(pending, "keep.txt")), "failed encrypted verification never removes recovery file");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    private static void LegacyRecovery(string root, bool existingFolder)
    {
        string path = Path.Combine(root, "legacy-" + existingFolder + ".folderlock"); Directory.CreateDirectory(path);
        var header = new VaultHeader { Version = 1, Iterations = VaultHeader.LegacyIterations, ExistingFolder = existingFolder };
        byte[] key = RandomNumberGenerator.GetBytes(32), wrapping = Rfc2898DeriveBytes.Pbkdf2("12345678", header.Salt, header.Iterations, HashAlgorithmName.SHA256, 32);
        try
        {
            header.WrappedKey = Blob.Seal(key, wrapping);
            File.WriteAllBytes(Path.Combine(path, "vault.json"), JsonSerializer.SerializeToUtf8Bytes(header));
            string snapshot = Guid.NewGuid().ToString("N"), objectId = Guid.NewGuid().ToString("N");
            string folder = Path.Combine(path, snapshot); Directory.CreateDirectory(folder);
            byte[] content = "legacy content survives"u8.ToArray();
            var manifest = new Manifest { VaultId = header.Id };
            manifest.Entries.Add(new Entry { Path = "legacy.txt", Object = objectId, Length = content.Length, Sha256 = Convert.ToHexString(SHA256.HashData(content)) });
            File.WriteAllBytes(Path.Combine(folder, objectId), Blob.Seal(content, key));
            File.WriteAllBytes(Path.Combine(folder, "manifest"), Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(manifest), key));
            File.WriteAllText(Path.Combine(path, "current"), snapshot);
            if (existingFolder) File.WriteAllBytes(Path.Combine(path, "folder.binding"), Blob.Seal(JsonSerializer.SerializeToUtf8Bytes(new
                { VaultId = header.Id, Name = "restored-legacy", Open = false, DirectoryId = "" }), key));
            using var vault = Vault.Load(path); byte[] recovered = vault.PasswordKey("12345678");
            try
            {
                Check(vault.IsLegacy && recovered.SequenceEqual(key), "legacy PIN vault remains recoverable: existing folder=" + existingFolder);
                var protection = existingFolder ? new ProtectedFolder(vault) : null;
                if (protection != null) protection.Unlock(recovered); else vault.Unlock(recovered);
                string workspace = protection?.FolderPath ?? vault.Workspace;
                Check(File.ReadAllText(Path.Combine(workspace!, "legacy.txt")) == "legacy content survives", "legacy file bytes and original path recovered");
                if (protection != null) protection.Lock(recovered); else vault.Lock(recovered);
                Check(!Directory.Exists(workspace), "legacy session can relock safely before migration");
                using var fresh = Vault.Create(Path.Combine(root, "fresh-" + existingFolder + ".folderlock"), Password);
                byte[] freshKey = fresh.PasswordKey(Password);
                try { Check(!freshKey.SequenceEqual(recovered) && fresh.Header.Version == 3, "fresh protection generates a new independent data key"); }
                finally { CryptographicOperations.ZeroMemory(freshKey); }
            }
            finally { CryptographicOperations.ZeroMemory(recovered); }
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(wrapping); }
    }
}
