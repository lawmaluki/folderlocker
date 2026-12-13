using System;
using System.IO;

namespace Folderlock;

internal static class LegacyHelloKeyStore
{
    public static int RemoveAll()
    {
        string root = Path.Combine(Vault.LocalRoot, "Hello");
        if (!Directory.Exists(root)) return 0;
        Vault.SafeTree(root);
        int removed = 0;
        foreach (string path in Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly))
        {
            string name = Path.GetFileName(path);
            if (!IsLegacyKeyName(name)) continue;
            File.Delete(path);
            removed++;
        }
        if (Directory.GetFileSystemEntries(root).Length == 0) Directory.Delete(root);
        return removed;
    }

    internal static bool IsLegacyKeyName(string name)
    {
        if (name.Length < 36 || !Guid.TryParseExact(name[..32], "N", out _) ||
            !name.AsSpan(32, 4).Equals(".key", StringComparison.OrdinalIgnoreCase)) return false;
        return name.Length == 36 || (name.Length == 73 &&
            name.AsSpan(36, 5).Equals(".tmp-", StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParseExact(name[41..], "N", out _));
    }
}
