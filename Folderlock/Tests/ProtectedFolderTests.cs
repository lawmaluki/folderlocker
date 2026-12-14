using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Folderlock.Tests;

public static class ProtectedFolderTests
{
    private static int passed;
    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception("FAILED: " + name);
        passed++; Console.WriteLine("PASS: " + name);
    }
    private static void Reject(Action action, string name)
    {
        try { action(); } catch { Check(true, name); return; }
        throw new Exception("FAILED: accepted " + name);
    }

    public static void Run()
    {
        // Deliberately outside AppData: production protection rejects all app-data folders.
        string parent = Path.Combine(Environment.CurrentDirectory, "Folderlock-integration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        string priorLocalRoot = Vault.LocalRoot;
        Vault.LocalRoot = Path.Combine(parent, "state");
        try
        {
            foreach (string secret in new[] { "test-only passphrase!" })
            {
                string source = Path.Combine(parent, "Documents-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.Combine(source, "nested", "empty"));
                File.WriteAllText(Path.Combine(source, "nested", "hello.txt"), "Hello Nairobi 🌍");
                File.WriteAllBytes(Path.Combine(source, "empty.bin"), Array.Empty<byte>());
                byte[] large = RandomNumberGenerator.GetBytes(Blob.Chunk + 17);
                File.WriteAllBytes(Path.Combine(source, "large.bin"), large);
                var folder = ProtectedFolder.Prepare(source, secret);
                string root = folder.Vault.Root;
                byte[] key = folder.Vault.PasswordKey(secret);
                try
                {
                    Check(Directory.Exists(source), "preparation leaves original intact");
                    folder.Lock(key);
                    Check(!Directory.Exists(source) && !folder.Vault.HasWorkspace && folder.Vault.PendingCleanup.Length == 0, "lock removes original and staging");
                    folder.Lock(key);
                    Check(!Directory.Exists(source), "retry after completed commit is safe");
                    Reject(() => folder.Vault.PasswordKey("incorrect credential"), "wrong password rejected");
                    Check(!Directory.Exists(source), "wrong credential does not restore original");
                }
                finally { CryptographicOperations.ZeroMemory(key); folder.Vault.Dispose(); }

                using var vault = Vault.Load(root);
                folder = new ProtectedFolder(vault);
                key = vault.PasswordKey(secret);
                try
                {
                    Directory.CreateDirectory(source);
                    File.WriteAllText(Path.Combine(source, "other.txt"), "keep this");
                    Reject(() => folder.Unlock(key), "restore conflict rejected");
                    Check(File.ReadAllText(Path.Combine(source, "other.txt")) == "keep this", "restore conflict preserved");
                    Directory.Move(source, source + "-conflict");
                    folder.Unlock(key);
                    Check(File.ReadAllText(Path.Combine(source, "nested", "hello.txt")) == "Hello Nairobi 🌍", "original path restored after reload");
                    Check(File.ReadAllBytes(Path.Combine(source, "large.bin")).SequenceEqual(large), "large file restored exactly");
                    Check(new FileInfo(Path.Combine(source, "empty.bin")).Length == 0 && Directory.Exists(Path.Combine(source, "nested", "empty")), "empty files and directories restored");
                    File.WriteAllText(Path.Combine(source, "edit.txt"), "new edits");
                    using (var held = new FileStream(Path.Combine(source, "edit.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        Reject(() => folder.Lock(key), "busy file blocks protection");
                    Check(File.ReadAllText(Path.Combine(source, "edit.txt")) == "new edits", "failed lock preserves edits");
                    string saved = source + "-saved";
                    Directory.Move(source, saved); Directory.CreateDirectory(source);
                    File.WriteAllText(Path.Combine(source, "replacement.txt"), "unrelated");
                    Reject(() => folder.Lock(key), "replaced original directory rejected");
                    Check(File.ReadAllText(Path.Combine(source, "replacement.txt")) == "unrelated", "replacement directory preserved");
                    Directory.Move(source, source + "-replacement"); Directory.Move(saved, source);
                    // Simulate interruption between moving the source and committing its snapshot.
                    SimulateInterruptedMove(source, vault.Workspace);
                    folder.Unlock(key);
                    Check(File.ReadAllText(Path.Combine(source, "edit.txt")) == "new edits", "interrupted rename recovers original edits");
                    folder.Lock(key); folder.Unlock(key);
                    Check(File.ReadAllText(Path.Combine(source, "edit.txt")) == "new edits", "relock persists edits");
                    // Simulate a crash after snapshot commit, before the binding is marked locked,
                    // with a partial plaintext cleanup directory left behind.
                    SimulateInterruptedMove(source, vault.Workspace); vault.Lock(key);
                    string leftover = vault.Workspace + ".cleanup-" + Guid.NewGuid().ToString("N");
                    Directory.CreateDirectory(leftover); File.WriteAllText(Path.Combine(leftover, "edit.txt"), "new edits");
                    Reject(() => vault.Lock(RandomNumberGenerator.GetBytes(32)), "invalid key cannot delete cleanup remnants");
                    Check(File.Exists(Path.Combine(leftover, "edit.txt")), "unauthenticated cleanup preserves files");
                    folder.Unlock(key);
                    Check(File.ReadAllText(Path.Combine(source, "edit.txt")) == "new edits", "post-commit crash restores complete snapshot");
                    new ProtectedFolder(vault).Unlock(key);
                    Check(File.ReadAllText(Path.Combine(source, "edit.txt")) == "new edits", "recovery can reopen with committed cleanup remnants");
                    folder.Lock(key);
                    Check(!Directory.Exists(leftover), "successful retry clears committed cleanup remnants");
                    folder.Unlock(key);
                    folder.Lock(key);
                    string binding = Path.Combine(root, "folder.binding");
                    byte[] good = File.ReadAllBytes(binding), bad = (byte[])good.Clone(); bad[^1] ^= 1; File.WriteAllBytes(binding, bad);
                    Reject(() => folder.Unlock(key), "tampered folder binding rejected");
                    Check(!Directory.Exists(source), "tampered binding does not expose files");
                    File.WriteAllBytes(binding, good);
                    var entry = vault.ReadManifest(key).Entries.First(e => !e.Directory);
                    string snapshot = File.ReadAllText(Path.Combine(root, "current"));
                    string blob = Path.Combine(root, snapshot, entry.Object);
                    byte[] damaged = File.ReadAllBytes(blob); damaged[^1] ^= 1; File.WriteAllBytes(blob, damaged);
                    Reject(() => folder.Unlock(key), "corrupted snapshot rejected");
                    Check(!Directory.Exists(source) && !vault.HasWorkspace, "corruption never publishes partial original folder");
                }
                finally { CryptographicOperations.ZeroMemory(key); }
            }

            string damagedSource = Path.Combine(parent, "missing-metadata"); Directory.CreateDirectory(damagedSource);
            File.WriteAllText(Path.Combine(damagedSource, "keep.txt"), "original files must survive failed locking");
            var incomplete = ProtectedFolder.Prepare(damagedSource, "first test password!");
            using (incomplete.Vault)
            {
                byte[] oldKey = incomplete.Vault.PasswordKey("first test password!");
                try
                {
                    // Reproduce the observed failure: an open app whose current pointer is missing.
                    File.Delete(Path.Combine(incomplete.Vault.Root, "current"));
                    Reject(() => incomplete.Lock(oldKey), "missing current pointer fails without moving original");
                    Check(File.ReadAllText(Path.Combine(damagedSource, "keep.txt")) == "original files must survive failed locking", "metadata failure preserves readable originals");
                    Reject(() => ProtectedFolder.Prepare(damagedSource, "replacement password!"), "existing vault requires explicit preservation choice");
                    byte[] oldHeader = File.ReadAllBytes(Path.Combine(incomplete.Vault.Root, "vault.json"));
                    byte[] oldBinding = File.ReadAllBytes(Path.Combine(incomplete.Vault.Root, "folder.binding"));
                    var replacement = ProtectedFolder.Prepare(damagedSource, "replacement password!", preserveExisting: true);
                    using (replacement.Vault)
                    {
                        byte[] newKey = replacement.Vault.PasswordKey("replacement password!");
                        try
                        {
                            replacement.Lock(newKey);
                            Check(!Directory.Exists(damagedSource), "restarted protection removes original only after verification");
                            Check(replacement.Vault.Root != incomplete.Vault.Root && Directory.Exists(incomplete.Vault.Root), "restart uses a separate encrypted sibling");
                            Check(File.ReadAllBytes(Path.Combine(incomplete.Vault.Root, "vault.json")).SequenceEqual(oldHeader) && File.ReadAllBytes(Path.Combine(incomplete.Vault.Root, "folder.binding")).SequenceEqual(oldBinding), "restart preserves old encrypted metadata exactly");
                            replacement.Unlock(newKey);
                            Check(File.ReadAllText(Path.Combine(damagedSource, "keep.txt")) == "original files must survive failed locking", "replacement restores original bytes and path");
                            replacement.Lock(newKey);
                        }
                        finally { CryptographicOperations.ZeroMemory(newKey); }
                    }
                }
                finally { CryptographicOperations.ZeroMemory(oldKey); }
            }

            string invalid = Path.Combine(parent, "invalid"); Directory.CreateDirectory(invalid);
            Reject(() => ProtectedFolder.Prepare(invalid, "1234"), "numeric PIN rejected");
            Reject(() => ProtectedFolder.Prepare(invalid, "1234567890123456"), "numeric-only password rejected");
            Reject(() => ProtectedFolder.Prepare(invalid, "short"), "short password rejected");
            Check(!Directory.Exists(invalid + ".folderlock"), "invalid credentials leave no vault");
            string file = Path.Combine(invalid, "file.txt"); File.WriteAllText(file, "preserve");
            File.SetAttributes(file, FileAttributes.ReadOnly);
            try { Reject(() => ProtectedFolder.Prepare(invalid, "valid test passphrase for files"), "read-only file rejected before conversion"); }
            finally { File.SetAttributes(file, FileAttributes.Normal); }
            File.WriteAllText(file + ":extra", "alternate stream");
            ProtectedFolder.ValidateSource(invalid);
            Check(!Directory.Exists(invalid + ".folderlock"), "alternate data streams pass preflight without creating a vault");
            Check(File.ReadAllText(file + ":extra") == "alternate stream", "alternate data stream preserved");
            Reject(() => ProtectedFolder.ValidateLocation(Path.GetPathRoot(parent)!), "drive root rejected");
            Reject(() => ProtectedFolder.ValidateLocation(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), "Windows folder rejected");
            Reject(() => ProtectedFolder.ValidateLocation(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), "user profile root rejected");
            Reject(() => ProtectedFolder.ValidateLocation(AppContext.BaseDirectory), "running application folder rejected");
            Reject(() => ProtectedFolder.ValidateLocation(Vault.LocalRoot), "app working folders rejected");
            Console.WriteLine("Passed " + passed + " existing-folder checks.");
        }
        finally
        {
            Vault.LocalRoot = priorLocalRoot;
            Vault.DeleteManaged(parent, Environment.CurrentDirectory);
        }
    }

    private static void SimulateInterruptedMove(string source, string destination)
    {
        // Fixture setup only: Windows filter drivers can briefly retain a just-renamed
        // directory. Production lock operations still fail immediately and preserve data.
        for (int attempt = 0; ; attempt++)
        {
            try { Directory.Move(source, destination); return; }
            catch (IOException error) when (attempt < 9 && (error.HResult & 0xffff) is 5 or 32)
            { System.Threading.Thread.Sleep(40); }
        }
    }
}
