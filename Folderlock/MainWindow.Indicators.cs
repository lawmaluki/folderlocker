using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    private readonly System.Windows.Forms.Timer indicatorTimer = new() { Interval = 2000 };
    private string? indicatorVault, indicatorWarning;
    private FolderStatus? publishedIndicator;

    private FolderStatus CurrentFolderStatus(bool includeBusy = true)
    {
        try
        {
            bool accessible = HasOpenFiles || protectedFolder?.FolderPath is string original
                && (Directory.Exists(original) || File.Exists(original));
            bool recovery = vault != null && (vault.HasWorkspace && key == null || vault.PendingCleanup.Length > 0);
            return FolderStatusDisplay.Resolve(vault != null, includeBusy && busy, key != null, accessible, lockVerified,
                recovery, releasedPath != null, lastError != null, vault == null || ExplorerSelection.HasOpeningMetadata(vault.Root));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { return FolderStatus.Attention; }
    }

    private void ApplyFolderStatus()
    {
        FolderStatus state = CurrentFolderStatus();
        statusBadge.State = state;
        statusBadge.Visible = state != FolderStatus.None;
        Text = state == FolderStatus.None ? "Folden" : "Folden — " + FolderStatusDisplay.Label(state);
        string kind = protectedFolder != null ? "Folder" : "Vault";
        status.Text = state switch
        {
            FolderStatus.Working => protectedFolder == null ? "Working…" : operation + "…",
            FolderStatus.Open => kind + " unlocked / files accessible",
            FolderStatus.Locked => kind + " locked / verified",
            FolderStatus.Unknown => kind + " selected / status not checked",
            FolderStatus.Removed => "Protection removed / files accessible",
            FolderStatus.Attention when lastError != null => "Action failed — protection not confirmed",
            FolderStatus.Attention => "Check folder / protection not confirmed",
            _ => "Your files. Your space."
        };
        if (state == FolderStatus.Attention) lockVerified = false;
        Color accent = state switch
        {
            FolderStatus.Locked => Design.Success,
            FolderStatus.Attention when lastError != null => Design.Error,
            FolderStatus.Open or FolderStatus.Removed or FolderStatus.Attention => Design.Amber,
            _ => Design.Blue
        };
        status.ForeColor = state == FolderStatus.Attention ? accent : Design.Ink;
        status.AccentColor = accent;
        protectionCard.StateGlyph = state switch
        {
            FolderStatus.Locked => AppGlyph.Lock, FolderStatus.Open or FolderStatus.Removed => AppGlyph.Unlock,
            FolderStatus.Attention => AppGlyph.Warning, FolderStatus.Working => AppGlyph.Refresh,
            FolderStatus.Unknown => AppGlyph.Info, _ => AppGlyph.Shield
        };
        protectionCard.StateColor = accent;
        protectionCard.Invalidate();
        PublishExplorerIndicator(state);
        hints.SetToolTip(statusBadge, FolderStatusDisplay.Description(state) + (indicatorWarning == null ? "" : "\n" + indicatorWarning));
    }

    private QuickVaultState CurrentQuickState()
    {
        if (vault == null) return new QuickVaultState(releasedPath!, false, false, false, null, false, true);
        FolderStatus state = CurrentFolderStatus(includeBusy: false);
        return new QuickVaultState(vault.Root, key != null, key != null && HasOpenFiles, lockVerified, lastError,
            state == FolderStatus.Attention, Indicator: state, HelloEnrolled: HelloEnrolled,
            HelloAvailable: helloAvailability.Available, HelloSetupAllowed: vault.Header.Version == 3);
    }

    private void PublishExplorerIndicator(FolderStatus state, bool force = false)
    {
        if (vault == null || !force && indicatorVault == vault.Root && publishedIndicator == state) return;
        indicatorVault = vault.Root; publishedIndicator = state; indicatorWarning = null;
        // Presentation failure must never change a cryptographic success or fail
        // an unlock. The UI explicitly reports that Explorer may be out of date.
        try { ExplorerIndicator.UpdateFolder(vault.Root, Environment.ProcessPath!, state); }
        catch (Exception error)
        { indicatorWarning = error.Message; }
        try
        {
            VaultShortcut.Create(vault.Root, Environment.ProcessPath!, ExplorerIndicator.IconPath(Environment.ProcessPath!, state),
                ExplorerIndicator.ShortcutOwner + FolderStatusDisplay.Description(state));
        }
        catch (Exception error)
        { indicatorWarning = (indicatorWarning == null ? "" : indicatorWarning + " ") + error.Message; }
    }
}
