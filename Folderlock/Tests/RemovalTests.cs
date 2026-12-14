using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Folderlock.Tests;

internal static class RemovalTests
{
    private const string Password = "test removal passphrase for files!";
    private static int passed;
    private static void Check(bool value, string name)
    { if (!value) throw new Exception("FAILED: " + name); passed++; Console.WriteLine("PASS: " + name); }
    private static void Reject(Action action, string name)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or CryptographicException or UnauthorizedAccessException)
        { Check(true, name); return; }
        throw new Exception("FAILED: accepted " + name);
    }
    internal static void Run()
    {
        passed = 0;
        string root = Path.Combine(Environment.CurrentDirectory, "Folderlock-removal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string prior = Vault.LocalRoot; Vault.LocalRoot = Path.Combine(root, "state");
        try
        {
            ExistingFolder(root);
            LiveEditsAndFailures(root);
            PendingRecovery(root);
            SeparateVault(root);
            CorruptRestore(root);
            Console.WriteLine("Passed " + passed + " protection-removal checks.");
        }
        finally { Vault.LocalRoot = prior; Vault.DeleteManaged(root, Environment.CurrentDirectory); }
    }
    private static void ExistingFolder(string root)
    {
        string source = Path.Combine(root, "original"); Directory.CreateDirectory(Path.Combine(source, "empty"));
        string file = Path.Combine(source, "V4.pdf"); File.WriteAllText(file, "original body"); File.WriteAllText(file + ":Zone.Identifier", "download marker");
        var prepared = ProtectedFolder.Prepare(source, Password); string backup = prepared.Vault.Root;
        byte[] key = prepared.Vault.PasswordKey(Password);
        try
        {
            using (prepared.Vault) prepared.Lock(key);
            using (var vault = Vault.Load(backup))
            {
                var folder = new ProtectedFolder(vault);
                Reject(() => folder.RemoveProtection(RandomNumberGenerator.GetBytes(32)), "wrong key cannot remove protection or restore files");
                Check(!Directory.Exists(source), "failed authentication leaves original locked");
                Directory.CreateDirectory(source); File.WriteAllText(Path.Combine(source, "unrelated"), "keep");
                Reject(() => folder.RemoveProtection(key), "removal refuses an unrelated folder at original path");
                Check(File.ReadAllText(Path.Combine(source, "unrelated")) == "keep", "conflicting original remains untouched");
                File.Delete(Path.Combine(source, "unrelated")); Directory.Delete(source);
                Check(folder.RemoveProtection(key) == source, "removal restores a closed original to its authenticated path");
                Check(File.ReadAllText(file) == "original body" && File.ReadAllText(file + ":Zone.Identifier") == "download marker", "removal retains ordinary contents and download marker");
                Check(Directory.Exists(Path.Combine(source, "empty")) && !vault.HasWorkspace, "removal retains empty directories without staging leftovers");
                Check(vault.ReadManifest(key).Entries.Any(e => e.Path == "V4.pdf"), "final encrypted backup remains authenticated and readable");
                Reject(() => folder.Lock(key), "retained backup cannot silently relock released original");
                Reject(() => folder.Unlock(key), "retained backup cannot silently adopt released original as a session");
            }
            Check(File.Exists(file), "released original survives vault disposal and app-style session closure");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void LiveEditsAndFailures(string root)
    {
        string source = Path.Combine(root, "edited"); Directory.CreateDirectory(source);
        string file = Path.Combine(source, "notes.txt"); File.WriteAllText(file, "before");
        var folder = ProtectedFolder.Prepare(source, Password); string backup = folder.Vault.Root;
        byte[] key = folder.Vault.PasswordKey(Password);
        try
        {
            using (folder.Vault)
            {
                folder.Lock(key); folder.Unlock(key);
                File.WriteAllText(file, "latest edit"); File.WriteAllText(file + ":custom", "latest stream"); File.WriteAllText(Path.Combine(source, "new.txt"), "new file");
                using (var busy = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Reject(() => folder.RemoveProtection(key), "busy editor prevents successful removal");
                Check(File.ReadAllText(file) == "latest edit", "failed removal preserves live edits in place");
                string pointer = Path.Combine(backup, "current"); string previous = File.ReadAllText(pointer);
                File.SetAttributes(pointer, FileAttributes.ReadOnly);
                try { Reject(() => folder.RemoveProtection(key), "failed backup commit prevents detaching protection"); }
                finally { File.SetAttributes(pointer, FileAttributes.Normal); }
                Check(File.ReadAllText(pointer) == previous && File.ReadAllText(file + ":custom") == "latest stream", "failed commit retains previous backup and all current stream bytes");
                folder.RemoveProtection(key);
                Check(File.ReadAllText(file) == "latest edit" && File.ReadAllText(Path.Combine(source, "new.txt")) == "new file", "successful retry leaves latest edits and additions accessible");
            }
            // Move only the isolated fixture's retained backup to another parent. The
            // released original stays in place while backup recovery is verified separately.
            string recovery = Path.Combine(root, "backup-recovery"); Directory.CreateDirectory(recovery);
            string moved = Path.Combine(recovery, Path.GetFileName(backup)); Directory.Move(backup, moved);
            using var restored = Vault.Load(moved); new ProtectedFolder(restored).Unlock(key);
            string recovered = Path.Combine(recovery, "edited", "notes.txt");
            Check(File.ReadAllText(recovered) == "latest edit" && File.ReadAllText(recovered + ":custom") == "latest stream", "retained final backup restores current edits and streams in a separate location");
            Check(File.ReadAllText(file) == "latest edit", "backup recovery leaves released original independent");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void PendingRecovery(string root)
    {
        string source = Path.Combine(root, "pending"); Directory.CreateDirectory(source); File.WriteAllText(Path.Combine(source, "file"), "data");
        var folder = ProtectedFolder.Prepare(source, Password);
        using (folder.Vault)
        {
            byte[] key = folder.Vault.PasswordKey(Password);
            try
            {
                folder.Lock(key);
                string pending = folder.Vault.Workspace + ".cleanup-" + Guid.NewGuid().ToString("N"); Directory.CreateDirectory(pending); File.WriteAllText(Path.Combine(pending, "keep"), "newer recovery");
                Reject(() => folder.RemoveProtection(key), "unresolved recovery blocks removal before restoration");
                Check(!Directory.Exists(source) && File.ReadAllText(Path.Combine(pending, "keep")) == "newer recovery", "blocked removal preserves recovery without claiming a complete ordinary folder");
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
    }
    private static void SeparateVault(string root)
    {
        string path = Path.Combine(root, "separate.folderlock"), output = Path.Combine(root, "ordinary export");
        byte[] key;
        using (var vault = Vault.Create(path, Password))
        {
            key = vault.PasswordKey(Password);
            vault.Unlock(key); Directory.CreateDirectory(Path.Combine(vault.Workspace, "empty"));
            string file = Path.Combine(vault.Workspace, "PDF.pdf"); File.WriteAllText(file, "latest body"); File.WriteAllText(file + ":Zone.Identifier", "keep marker");
            Reject(() => vault.RemoveProtection(output, RandomNumberGenerator.GetBytes(32)), "wrong key cannot export or clear a separate vault workspace");
            Check(!Directory.Exists(output) && File.Exists(file), "failed export authentication preserves managed files");
            Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "keep"), "unrelated output");
            Reject(() => vault.RemoveProtection(output, key), "export rejects an existing destination");
            Check(File.ReadAllText(Path.Combine(output, "keep")) == "unrelated output", "export never overwrites existing destination data");
            File.Delete(Path.Combine(output, "keep")); Directory.Delete(output);
            Check(vault.RemoveProtection(output, key) == output && !vault.HasWorkspace, "separate vault releases files into a new ordinary folder and clears verified workspace");
            Check(File.ReadAllText(Path.Combine(output, "PDF.pdf") + ":Zone.Identifier") == "keep marker" && Directory.Exists(Path.Combine(output, "empty")), "ordinary export preserves streams and empty directories");
        }
        try
        {
            Check(File.ReadAllText(Path.Combine(output, "PDF.pdf")) == "latest body", "ordinary export survives vault/session disposal");
            using var backup = Vault.Load(path); backup.Unlock(key);
            Check(File.ReadAllText(Path.Combine(backup.Workspace, "PDF.pdf")) == "latest body", "retained separate-vault backup restores the final contents");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void CorruptRestore(string root)
    {
        string source = Path.Combine(root, "corrupt"); Directory.CreateDirectory(source); File.WriteAllText(Path.Combine(source, "file"), "data");
        var folder = ProtectedFolder.Prepare(source, Password);
        using (folder.Vault)
        {
            byte[] key = folder.Vault.PasswordKey(Password);
            try
            {
                folder.Lock(key);
                string snapshot = File.ReadAllText(Path.Combine(folder.Vault.Root, "current")); string id = folder.Vault.ReadManifest(key).Entries.Single().Object;
                string blob = Path.Combine(folder.Vault.Root, snapshot, id); byte[] bytes = File.ReadAllBytes(blob); bytes[^1] ^= 1; File.WriteAllBytes(blob, bytes);
                Reject(() => folder.RemoveProtection(key), "corrupted encrypted file blocks removal");
                Check(!Directory.Exists(source), "failed removal never publishes a partial original");
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
    }
}
