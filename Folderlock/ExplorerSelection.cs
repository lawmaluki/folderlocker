using System;
using System.IO;

namespace Folderlock;

internal sealed record ExplorerSelection(string? VaultPath, string? SourcePath, bool IncompleteSibling)
{
    // Metadata presence is only a routing hint. Vault.Load and authenticated unlock
    // still validate the actual vault; names and marker files never establish ownership.
    internal static ExplorerSelection Resolve(LaunchRequest request)
    {
        string path = LaunchRequest.NormalizePath(request.Path!);
        if (!Directory.Exists(path)) throw new DirectoryNotFoundException("This folder is missing. If the vault was moved, use Open folderlock to select its new location and create a new shortcut.");
        if (request.Action == "open" || path.EndsWith(".folderlock", StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.Combine(path, "vault.json"))) return new(path, null, false);
        string sibling = path + ".folderlock";
        if (!Directory.Exists(sibling)) return new(null, path, false);
        return HasOpeningMetadata(sibling) ? new(sibling, null, false) : new(null, path, true);
    }
    internal static bool HasOpeningMetadata(string root) => File.Exists(Path.Combine(root, "vault.json")) && File.Exists(Path.Combine(root, "current"));
    internal static string MissingMetadataMessage(string root) =>
        "This encrypted directory is incomplete: vault.json or current is missing.\n\n" + root
        + "\n\nKeep this directory and any recovery files. Missing metadata cannot be recreated from a new password."
        + " If your original folder is still accessible and contains the files you need, choose Lock existing folder on that original"
        + " to create separate protection while preserving this directory. If the original is missing, preserve everything and restore the complete vault from an independent backup.";
}
