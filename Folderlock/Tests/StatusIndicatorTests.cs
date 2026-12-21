using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Folderlock.Tests;

internal static class StatusIndicatorTests
{
    private static int passed;
    private static void Check(bool value, string label)
    { if (!value) throw new Exception("FAILED: " + label); passed++; Console.WriteLine("PASS: " + label); }
    private static void Reject(Action action, string label)
    { try { action(); } catch (IOException) { Check(true, label); return; } throw new Exception("FAILED: accepted " + label); }
    internal static void Run()
    {
        passed = 0;
        Check(FolderStatusDisplay.Resolve(true, false, false, false, true, false, false, false) == FolderStatus.Locked, "verified lock displays LOCKED");
        Check(FolderStatusDisplay.Resolve(true, false, false, false, false, false, false, false) == FolderStatus.Unknown, "reopened unauthenticated vault never infers LOCKED from its icon");
        Check(FolderStatusDisplay.Resolve(true, false, true, true, false, false, false, false) == FolderStatus.Open, "authenticated accessible files display UNLOCKED");
        Check(FolderStatusDisplay.Resolve(true, false, false, true, true, false, false, false) == FolderStatus.Attention, "recreated original overrides a previous verified lock");
        Check(FolderStatusDisplay.Resolve(true, false, false, false, true, true, false, false) == FolderStatus.Attention, "recovery remnants prevent LOCKED status");
        Check(FolderStatusDisplay.Resolve(true, false, true, false, false, false, false, false) == FolderStatus.Attention, "missing open folder is not shown as unlocked or locked");
        Check(FolderStatusDisplay.Resolve(true, false, false, false, true, false, false, false, false) == FolderStatus.Attention, "missing metadata prevents verified lock presentation");
        Check(FolderStatusDisplay.Resolve(true, true, false, false, true, false, false, false) == FolderStatus.Working, "operation clears locked presentation before work starts");
        Check(FolderStatusDisplay.Resolve(true, false, false, false, true, false, false, true) == FolderStatus.Attention, "failed action overrides cached success");
        Check(FolderStatusDisplay.Resolve(false, false, false, true, false, false, true, false) == FolderStatus.Removed, "removed protection is visibly unprotected");

        string root = Path.Combine(Environment.CurrentDirectory, "Folderlock-indicators-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string prior = Vault.LocalRoot; Vault.LocalRoot = Path.Combine(root, "state");
        try { RoundTrip(root); }
        finally
        {
            Vault.LocalRoot = prior;
            // Explorer's read-only directory bit is cosmetic but Windows honors
            // it during recursive deletion. Normalize only this disposable fixture.
            foreach (string path in Vault.Walk(root))
                File.SetAttributes(path, File.GetAttributes(path) & ~(FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System));
            Vault.DeleteManaged(root, Environment.CurrentDirectory);
        }
        Console.WriteLine("Passed " + passed + " folder status checks.");
    }
    private static void RoundTrip(string root)
    {
        string source = Path.Combine(root, "Sample & Ω"); Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "note.txt"), "disposable original bytes");
        const string originalCustomization = "[.ShellClassInfo]\r\nInfoTip=Preserve my original customization.\r\n";
        File.WriteAllText(Path.Combine(source, "desktop.ini"), originalCustomization);
        var folder = ProtectedFolder.Prepare(source, "disposable status test passphrase!");
        using var vault = folder.Vault;
        byte[] key = vault.PasswordKey("disposable status test passphrase!");
        string executable = Environment.ProcessPath!;
        try
        {
            folder.Lock(key);
            byte[] header = File.ReadAllBytes(Path.Combine(vault.Root, "vault.json"));
            string snapshot = File.ReadAllText(Path.Combine(vault.Root, "current"));
            string ini = Path.Combine(vault.Root, "desktop.ini");
            string? link = null;
            foreach (FolderStatus state in new[] { FolderStatus.Locked, FolderStatus.Working, FolderStatus.Open, FolderStatus.Attention, FolderStatus.Removed, FolderStatus.Unknown })
            {
                ExplorerIndicator.UpdateFolder(vault.Root, executable, state);
                string content = File.ReadAllText(ini, Encoding.Unicode);
                string icon = ExplorerIndicator.IconPath(executable, state);
                link = VaultShortcut.Create(vault.Root, executable, icon, ExplorerIndicator.ShortcutOwner + FolderStatusDisplay.Description(state));
                var shortcut = ShellShortcut.Read(link);
                Check(content.Contains(FolderStatusDisplay.Description(state)) && content.Contains(icon)
                    && shortcut.Icon == icon && shortcut.Description.Contains(FolderStatusDisplay.Description(state)), "folder and shortcut metadata match " + state);
                Check(shortcut.Target.Equals(executable, StringComparison.OrdinalIgnoreCase)
                    && shortcut.Arguments == "--open \"" + vault.Root + "\"", "status update preserves navigation target for " + state);
            }
            Check((File.GetAttributes(ini) & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System)
                && (File.GetAttributes(vault.Root) & FileAttributes.ReadOnly) != 0, "Explorer customization has required folder and metadata attributes");
            DateTime write = File.GetLastWriteTimeUtc(ini), linkWrite = File.GetLastWriteTimeUtc(link!);
            ExplorerIndicator.UpdateFolder(vault.Root, executable, FolderStatus.Unknown);
            VaultShortcut.Create(vault.Root, executable, ExplorerIndicator.IconPath(executable, FolderStatus.Unknown), ExplorerIndicator.ShortcutOwner + FolderStatusDisplay.Description(FolderStatus.Unknown));
            Check(write == File.GetLastWriteTimeUtc(ini) && linkWrite == File.GetLastWriteTimeUtc(link!), "unchanged status does not rewrite metadata or shortcut");
            Check(header.SequenceEqual(File.ReadAllBytes(Path.Combine(vault.Root, "vault.json")))
                && snapshot == File.ReadAllText(Path.Combine(vault.Root, "current")), "status changes leave encrypted header and committed pointer untouched");
            folder.Unlock(key);
            Check(File.ReadAllText(Path.Combine(source, "desktop.ini")) == originalCustomization
                && File.ReadAllText(Path.Combine(source, "note.txt")) == "disposable original bytes", "Explorer decoration preserves original file contents and customization through unlock");
            File.AppendAllText(Path.Combine(source, "note.txt"), " plus edit");
            folder.Lock(key); folder.Unlock(key);
            Check(File.ReadAllText(Path.Combine(source, "note.txt")).EndsWith(" plus edit", StringComparison.Ordinal), "encrypted round trip still preserves edits with status metadata present");
            folder.RemoveProtection(key);
            ExplorerIndicator.UpdateFolder(vault.Root, executable, FolderStatus.Removed);
            Check(Directory.Exists(source) && File.ReadAllText(ini, Encoding.Unicode).Contains("retained encrypted backup"), "removal indicator distinguishes retained backup from accessible released files");

            File.SetAttributes(ini, FileAttributes.Normal);
            File.WriteAllText(ini, "[.ShellClassInfo]\r\nInfoTip=Unrelated customization\r\n");
            Reject(() => ExplorerIndicator.UpdateFolder(vault.Root, executable, FolderStatus.Locked), "unowned desktop.ini is preserved");
            Check(File.ReadAllText(ini).Contains("Unrelated customization"), "failed indicator update does not overwrite foreign metadata");
            File.Delete(ini); Directory.CreateDirectory(ini);
            Reject(() => ExplorerIndicator.UpdateFolder(vault.Root, executable, FolderStatus.Open), "directory occupying desktop.ini is preserved");
            Check(Directory.Exists(ini), "indicator failure leaves vault and occupying directory intact");

            File.Delete(link!); File.WriteAllText(link!, "unrelated shortcut-name occupant");
            string fallback = VaultShortcut.Create(vault.Root, executable, ExplorerIndicator.IconPath(executable, FolderStatus.Open), ExplorerIndicator.ShortcutOwner + "open");
            string repeated = VaultShortcut.Create(vault.Root, executable, ExplorerIndicator.IconPath(executable, FolderStatus.Locked), ExplorerIndicator.ShortcutOwner + "locked");
            Check(fallback != link && fallback == repeated && File.ReadAllText(link!) == "unrelated shortcut-name occupant", "status changes reuse a fallback while preserving an unrelated shortcut-name occupant");
            File.Delete(fallback); File.WriteAllText(fallback, "second unrelated occupant");
            Reject(() => VaultShortcut.Create(vault.Root, executable), "both occupied shortcut names are preserved");
            Check(File.ReadAllText(fallback) == "second unrelated occupant", "no new shortcut is repeatedly accumulated when both names are occupied");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
}
