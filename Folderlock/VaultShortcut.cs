using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Folderlock;

internal static class VaultShortcut
{
    // The link is a navigation aid, never a certificate of lock state or a source of keys.
    internal static string Create(string vaultPath, string executable)
    {
        vaultPath = LaunchRequest.NormalizePath(vaultPath);
        executable = LaunchRequest.NormalizePath(executable);
        if (!Directory.Exists(vaultPath) || !File.Exists(Path.Combine(vaultPath, "vault.json")))
            throw new DirectoryNotFoundException("The encrypted vault is missing. Keep its entire directory.");
        if (!File.Exists(executable)) throw new FileNotFoundException("Folderlock executable is missing.");
        string parent = Path.GetDirectoryName(vaultPath)!;
        for (var directory = new DirectoryInfo(parent); directory != null; directory = directory.Parent)
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Cannot create a shortcut through a linked folder.");
        string label = Path.GetFileName(vaultPath);
        if (label.EndsWith(".folderlock", StringComparison.OrdinalIgnoreCase)) label = label[..^11];
        string arguments = "--open \"" + vaultPath + "\"";
        string destination = Path.Combine(parent, label + " — Folderlock.lnk");
        string temporary = Path.Combine(parent, ".Folderlock-link-" + Guid.NewGuid().ToString("N") + ".lnk");
        try
        {
            if (File.Exists(destination) && (File.GetAttributes(destination) & FileAttributes.ReparsePoint) == 0)
            {
                try
                {
                    var existing = ShellShortcut.Read(destination);
                    if (string.Equals(existing.Target, executable, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(existing.Arguments, arguments, StringComparison.Ordinal)) return destination;
                }
                catch (COMException) { /* An unrelated or damaged .lnk is preserved below. */ }
            }
            // Never replace someone else's shortcut, directory or link.
            if (File.Exists(destination) || Directory.Exists(destination))
                destination = Path.Combine(parent, label + " — Folderlock-" + Guid.NewGuid().ToString("N")[..8] + ".lnk");
            string icon = Path.Combine(Path.GetDirectoryName(executable)!, "Folderlock.ico");
            ShellShortcut.Write(temporary, executable, arguments, File.Exists(icon) ? icon : executable);
            File.Move(temporary, destination); // No overwrite, even if the destination changes concurrently.
            return destination;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
