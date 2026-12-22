using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Folderlock.Tests;

internal static class RecoveryTests
{
    private const string Original = "test-only-original-vault-password";
    private const string Replacement = "test-only-replacement-vault-password";
    private static int passed;

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAILED: " + description);
        Console.WriteLine("PASS: " + description);
        passed++;
    }

    private static void Reject<T>(Action action, string description) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, description); return; }
        throw new Exception("Unexpected success: " + description);
    }

    internal static void Run()
    {
        passed = 0;
        string parent = Environment.CurrentDirectory;
        string root = Path.Combine(parent, "Folderlock-recovery-" + Guid.NewGuid().ToString("N"));
        string prior = Vault.LocalRoot;
        Directory.CreateDirectory(root);
        Vault.LocalRoot = Path.Combine(root, "state");
        try { CodeRecovery(root); HelloRecovery(root); }
        finally { Vault.LocalRoot = prior; Vault.DeleteManaged(root, parent); }
        Console.WriteLine($"Passed {passed} password recovery checks.");
    }

    private static void CodeRecovery(string root)
    {
        string source = Path.Combine(root, "Original");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "note.txt"), "keep this file");
        var folder = ProtectedFolder.Prepare(source, Original);
        string path = folder.Vault.Root;
        string header = Path.Combine(path, "vault.json"), record = Path.Combine(path, "recovery.key");
        string code;
        using (var vault = folder.Vault)
        using (var generated = new RecoveryCode())
        using (var other = new RecoveryCode())
        {
            code = generated.Display;
            Check(generated.Matches(code.ToLowerInvariant().Replace("-", " ")) && !generated.Matches(other.Display),
                "Confirmation accepts formatting changes but requires the saved code");
            Check(!vault.HasRecoveryCode, "Existing vaults have no default code");
            byte[] key = vault.PasswordKey(Original);
            try
            {
                Reject<CryptographicException>(() => vault.SaveRecoveryRecord(new byte[32], generated), "Setup requires the correct vault key");
                byte[] before = File.ReadAllBytes(header);
                vault.SaveRecoveryRecord(key, generated);
                Check(vault.HasRecoveryCode && File.ReadAllBytes(header).SequenceEqual(before), "Enrollment leaves the password header unchanged");
                Reject<IOException>(() => vault.SaveRecoveryRecord(key, other), "Enrollment never overwrites an existing recovery record");
                folder.Lock(key);
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        using (var vault = Vault.Load(path))
        {
            byte[] before = File.ReadAllBytes(header), saved = File.ReadAllBytes(record);
            byte[] binding = File.ReadAllBytes(Path.Combine(path, "folder.binding"));
            string snapshot = File.ReadAllText(Path.Combine(path, "current"));
            Reject<FormatException>(() => vault.RecoveryKey("1234"), "A partial code cannot recover a vault");
            using var wrong = new RecoveryCode();
            Reject<CryptographicException>(() => vault.RecoveryKey(wrong.Display), "A different code cannot authenticate");
            File.WriteAllBytes(record, new byte[1025]);
            Reject<InvalidDataException>(() => vault.RecoveryKey(code), "Oversized recovery information is refused");
            File.WriteAllBytes(record, saved);
            using (var other = Vault.Create(Path.Combine(root, "Other.folderlock"), Original))
            {
                File.Copy(record, Path.Combine(other.Root, "recovery.key"));
                Reject<CryptographicException>(() => other.RecoveryKey(code), "A copied record does not work in a different vault");
            }
            Reject<CryptographicException>(() => vault.ResetPassword(new byte[32], Replacement), "An unrelated key cannot reset a password");
            byte[] proof = vault.RecoveryKey(code.Replace("-", "").ToLowerInvariant());
            try
            {
                Reject<ArgumentException>(() => vault.ResetPassword(proof, "weak"), "New passwords must pass normal validation");
                File.AppendAllText(header, " ");
                Reject<IOException>(() => vault.ResetPassword(proof, Replacement), "A changed header is never overwritten");
                File.WriteAllBytes(header, before);
                using (File.OpenRead(header))
                {
                    bool blocked = false;
                    try { vault.ResetPassword(proof, Replacement); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { blocked = true; }
                    Check(blocked, "A blocked header replacement reports failure");
                }
                Check(File.ReadAllBytes(header).SequenceEqual(before) && !Directory.Exists(source), "Failed resets preserve the original header and locked files");
                CryptographicOperations.ZeroMemory(vault.PasswordKey(Original));
                vault.ResetPassword(proof, Replacement);
                Check(!File.ReadAllBytes(header).SequenceEqual(before) && saved.SequenceEqual(File.ReadAllBytes(record)),
                    "The password wrapper changes and the saved recovery record stays valid");
                Check(!Directory.Exists(source) && !vault.HasWorkspace && File.ReadAllText(Path.Combine(path, "current")) == snapshot
                    && binding.SequenceEqual(File.ReadAllBytes(Path.Combine(path, "folder.binding"))), "Reset leaves the locked folder, binding and snapshot alone");
                Reject<CryptographicException>(() => vault.PasswordKey(Original), "Original password no longer opens the current vault");
            }
            finally { CryptographicOperations.ZeroMemory(proof); }
        }
        using var reopened = Vault.Load(path);
        byte[] result = reopened.PasswordKey(Replacement);
        try
        {
            byte[] recovered = reopened.RecoveryKey(code);
            try { Check(recovered.SequenceEqual(result), "The saved code still works after reopening"); }
            finally { CryptographicOperations.ZeroMemory(recovered); }
            var restored = new ProtectedFolder(reopened);
            restored.Unlock(result);
            Check(File.ReadAllText(Path.Combine(source, "note.txt")) == "keep this file", "Reset preserves original files through a full reopen");
            restored.Lock(result);
        }
        finally { CryptographicOperations.ZeroMemory(result); }
    }

    private static void HelloRecovery(string root)
    {
        using var vault = Vault.Create(Path.Combine(root, "Separate.folderlock"), Original);
        var fake = new HelloTests.FakeHello();
        var store = new HelloKeyStore(fake);
        store.Enroll(vault, Original, IntPtr.Zero).GetAwaiter().GetResult();
        fake.Cancel = true;
        Reject<OperationCanceledException>(() => store.UnlockKey(vault, IntPtr.Zero).GetAwaiter().GetResult(), "Canceled Hello provides no reset credential");
        fake.Cancel = false;
        byte[] proof = store.UnlockKey(vault, IntPtr.Zero).GetAwaiter().GetResult();
        try
        {
            vault.Unlock(proof);
            string file = Path.Combine(vault.Workspace, "draft.txt");
            File.WriteAllText(file, "unsaved edit");
            vault.ResetPassword(proof, Replacement);
            Check(!HelloKeyStore.IsEnrolled(vault) && !vault.HasRecoveryCode, "Reset retires the current Hello association and creates no implicit code");
            Check(File.ReadAllText(file) == "unsaved edit", "Reset preserves the open session");
            vault.Lock(proof);
            CryptographicOperations.ZeroMemory(vault.PasswordKey(Replacement));
            Check(!vault.HasWorkspace, "A separate vault still locks normally after a Hello reset");
        }
        finally { CryptographicOperations.ZeroMemory(proof); }
    }
}
