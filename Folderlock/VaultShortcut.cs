using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Folderlock;

internal static class VaultShortcut
{
    // The link is a navigation aid, never a certificate of lock state or a source of keys.
    internal static string Create(string vaultPath, string executable, string? statusIcon = null, string? statusDescription = null)
    {
        vaultPath = LaunchRequest.NormalizePath(vaultPath);
        executable = LaunchRequest.NormalizePath(executable);
        if (!Directory.Exists(vaultPath) || !File.Exists(Path.Combine(vaultPath, "vault.json")))
            throw new DirectoryNotFoundException("The encrypted vault is missing. Keep its entire directory.");
        if (!File.Exists(executable)) throw new FileNotFoundException("Folden executable is missing.");
        string parent = Path.GetDirectoryName(vaultPath)!;
        for (var directory = new DirectoryInfo(parent); directory != null; directory = directory.Parent)
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Cannot create a shortcut through a linked folder.");
        string label = Path.GetFileName(vaultPath);
        if (label.EndsWith(".folderlock", StringComparison.OrdinalIgnoreCase)) label = label[..^11];
        string arguments = "--open \"" + vaultPath + "\"";
        string[] destinations = { Path.Combine(parent, label + " — Folden.lnk"), Path.Combine(parent, label + " — Folden status.lnk") };
        string temporary = Path.Combine(parent, ".Folderlock-link-" + Guid.NewGuid().ToString("N") + ".lnk");
        string icon = statusIcon ?? Path.Combine(Path.GetDirectoryName(executable)!, "Folderlock.ico");
        if (!File.Exists(icon)) icon = executable;
        string description = statusDescription ?? ShellShortcut.DisplayDescription;
        try
        {
            foreach (string destination in destinations)
            {
                if (File.Exists(destination) && (File.GetAttributes(destination) & FileAttributes.ReparsePoint) == 0)
                {
                    try
                    {
                        var existing = ShellShortcut.Read(destination);
                        if (string.Equals(existing.Target, executable, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(existing.Arguments, arguments, StringComparison.Ordinal))
                        {
                            if (statusIcon == null || existing.Icon == icon && existing.Description == description) return destination;
                            if (existing.Description == ShellShortcut.LegacyDescription
                                || existing.Description == ShellShortcut.DisplayDescription
                                || existing.Description.StartsWith(ExplorerIndicator.LegacyShortcutOwner, StringComparison.Ordinal)
                                || existing.Description.StartsWith(ExplorerIndicator.ShortcutOwner, StringComparison.Ordinal))
                            {
                                ShellShortcut.Write(temporary, executable, arguments, icon, description);
                                File.Move(temporary, destination, overwrite: true);
                                ExplorerIndicator.Notify(destination);
                                return destination;
                            }
                        }
                    }
                    catch (COMException) { /* Preserve unrelated or damaged shortcuts. */ }
                }
                // The fixed fallback avoids accumulating a new link on every status change.
                if (File.Exists(destination) || Directory.Exists(destination)) continue;
                ShellShortcut.Write(temporary, executable, arguments, icon, description);
                File.Move(temporary, destination); // Do not overwrite a concurrent new file.
                ExplorerIndicator.Notify(destination);
                return destination;
            }
            throw new IOException("Both shortcut names are occupied by unrelated items. They were preserved; move them before retrying Create shortcut.");
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
