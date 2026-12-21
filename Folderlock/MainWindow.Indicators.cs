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
        Text = state == FolderStatus.None ? "Folderlock" : "Folderlock — " + FolderStatusDisplay.Label(state);
        if (!busy && lastError == null)
        {
            string kind = protectedFolder != null ? "Folder" : "Vault";
            if (state == FolderStatus.Open) status.Text = kind + " unlocked / files accessible";
            else if (state == FolderStatus.Locked) status.Text = kind + " locked / verified";
            else if (state == FolderStatus.Unknown) status.Text = kind + " selected / status not checked";
            else if (state == FolderStatus.Attention) status.Text = "Check folder / protection not confirmed";
            if (state == FolderStatus.Attention)
            {
                lockVerified = false;
            }
        }
        Color accent = state == FolderStatus.Locked ? Design.Success : state is FolderStatus.Open or FolderStatus.Removed
            ? Design.Amber : state == FolderStatus.Attention ? lastError == null ? Design.Amber : Design.Error : Design.Blue;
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
