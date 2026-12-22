using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Folderlock;

internal static class ExplorerIndicator
{
    internal const string Owner = "; Folderlock status indicator v1\r\n";
    internal const string ShortcutOwner = "Folden folder status. ";
    internal const string LegacyShortcutOwner = "Folderlock folder status. ";

    internal static string IconPath(string executable, FolderStatus state)
    {
        string icon = Path.Combine(Path.GetDirectoryName(LaunchRequest.NormalizePath(executable))!, FolderStatusDisplay.IconFile(state));
        if (!File.Exists(icon)) throw new FileNotFoundException("Folder status icons are missing. Rebuild or reinstall this version of Folden.", icon);
        return icon;
    }

    // Only customize the encrypted directory. Never add marker files, change
    // attributes, or replace desktop.ini in the user's restored original.
    internal static void UpdateFolder(string vaultPath, string executable, FolderStatus state)
    {
        vaultPath = LaunchRequest.NormalizePath(vaultPath);
        if (!Directory.Exists(vaultPath) || !File.Exists(Path.Combine(vaultPath, "vault.json")))
            throw new DirectoryNotFoundException("The encrypted folder is missing.");
        CheckParents(vaultPath);
        string icon = IconPath(executable, state);
        string path = Path.Combine(vaultPath, "desktop.ini");
        string content = Owner + "[.ShellClassInfo]\r\nIconFile=" + icon + "\r\nIconIndex=0\r\nInfoTip="
            + FolderStatusDisplay.Description(state) + " This is a last-recorded indicator, not a live security check.\r\n";
        if (Directory.Exists(path)) throw new IOException("A folder occupies desktop.ini; its contents were preserved.");
        bool exists = File.Exists(path);
        if (exists)
        {
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0)
                throw new IOException("The existing desktop.ini is linked or read-only; it was preserved.");
            byte[] bytes = Vault.ReadBounded(path, 16384);
            string existing = Encoding.Unicode.GetString(bytes).TrimStart('\uFEFF');
            if (!existing.StartsWith(Owner, StringComparison.Ordinal))
                throw new IOException("Existing Explorer folder customization was preserved. The shortcut still shows the last recorded status.");
            if (existing == content)
            {
                ApplyAttributes(vaultPath, path);
                return;
            }
        }
        string temporary = Path.Combine(vaultPath, ".Folderlock-status-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var writer = new StreamWriter(new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None), Encoding.Unicode))
                writer.Write(content);
            File.Move(temporary, path, overwrite: exists);
            ApplyAttributes(vaultPath, path);
            Notify(vaultPath);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static void ApplyAttributes(string root, string path)
    {
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden | FileAttributes.System);
        File.SetAttributes(root, File.GetAttributes(root) | FileAttributes.ReadOnly);
    }

    internal static void CheckParents(string path)
    {
        for (var directory = new DirectoryInfo(path); directory != null; directory = directory.Parent)
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Cannot update an indicator through a linked folder.");
    }

    internal static void Notify(string path)
    {
        // SHCNE_UPDATEITEM | SHCNE_ATTRIBUTES; SHCNF_PATHW | SHCNF_FLUSHNOWAIT.
        // Notify only this item, without rebuilding Explorer's global icon cache.
        SHChangeNotify(0x00002000 | 0x00000800, 0x0005 | 0x2000, path, IntPtr.Zero);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int events, uint flags, string path, IntPtr second);
}
