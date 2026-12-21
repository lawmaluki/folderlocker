namespace Folderlock;

// Presentation only. Never use a displayed state or Explorer metadata to
// authenticate a vault, restore files, or authorize cleanup.
internal enum FolderStatus { None, Unknown, Working, Locked, Open, Attention, Removed }

internal static class FolderStatusDisplay
{
    internal static FolderStatus Resolve(bool loaded, bool working, bool authenticated, bool accessible,
        bool verified, bool recovery, bool removed, bool failed, bool metadataPresent = true)
    {
        if (working) return FolderStatus.Working;
        if (failed) return FolderStatus.Attention;
        if (!loaded) return removed ? FolderStatus.Removed : FolderStatus.None;
        if (!metadataPresent || recovery || !authenticated && accessible) return FolderStatus.Attention;
        if (authenticated) return accessible ? FolderStatus.Open : FolderStatus.Attention;
        return verified ? FolderStatus.Locked : FolderStatus.Unknown;
    }

    internal static string Label(FolderStatus state) => state switch
    {
        FolderStatus.Locked => "LOCKED",
        FolderStatus.Open => "UNLOCKED",
        FolderStatus.Working => "WORKING",
        FolderStatus.Attention => "CHECK FOLDER",
        FolderStatus.Removed => "UNPROTECTED",
        FolderStatus.Unknown => "NOT CHECKED",
        _ => "NO FOLDER SELECTED"
    };

    internal static string Description(FolderStatus state) => state switch
    {
        FolderStatus.Locked => "Last confirmed: locked and verified. Open Folderlock to check the current state.",
        FolderStatus.Open => "Last confirmed: unlocked; files are accessible. Close editors and lock again when finished.",
        FolderStatus.Working => "Operation in progress or interrupted. Open Folderlock to check; files may be accessible.",
        FolderStatus.Attention => "Protection is not confirmed. Files may be accessible. Open Folderlock to check or recover.",
        FolderStatus.Removed => "Protection removed; ordinary files remain accessible. This vault is a retained encrypted backup.",
        _ => "Current protection has not been checked in this session. Open Folderlock and authenticate to inspect."
    };

    internal static string IconFile(FolderStatus state) => "Folderlock-" + (state switch
    {
        FolderStatus.Locked => "Locked",
        FolderStatus.Open => "Open",
        FolderStatus.Working or FolderStatus.Attention => "Attention",
        FolderStatus.Removed => "Removed",
        _ => "Unknown"
    }) + ".ico";
}
