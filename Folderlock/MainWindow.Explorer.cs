using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    private InstanceRequests? requestServer;
    private int pendingRequest;

    private bool TryPostRequest(LaunchRequest request)
    {
        if (IsDisposed || !IsHandleCreated || Interlocked.CompareExchange(ref pendingRequest, 1, 0) != 0) return false;
        try
        {
            BeginInvoke(new Action(async () =>
            {
                try { await HandleRequest(request); }
                finally { Interlocked.Exchange(ref pendingRequest, 0); }
            }));
            return true;
        }
        catch (InvalidOperationException) { Interlocked.Exchange(ref pendingRequest, 0); return false; }
    }

    private async Task HandleRequest(LaunchRequest request)
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        if (request.Action == "show") return;
        // Shell requests are untrusted navigation. Never interrupt a modal or change an open vault.
        if (busy || !Enabled)
        {
            MessageBox.Show(this, "Finish the current dialog or operation, then try the Explorer command again.", "Folden is busy");
            return;
        }
        bool ready = false;
        await Run(async () =>
        {
            string path = LaunchRequest.NormalizePath(request.Path!);
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("This folder is missing. If the vault was moved, use Open vault to select its new location and create a new shortcut.");
            bool current = vault != null && (SamePath(path, vault.Root) || (protectedFolder?.FolderPath is string original && SamePath(path, original)));
            if (key != null && !current) throw new InvalidOperationException("Lock the currently open folder before opening or protecting another one.");
            if (current) { ready = true; return; }
            ExplorerSelection selection = ExplorerSelection.Resolve(request);
            if (selection.VaultPath != null) { ready = LoadSelectedVault(selection.VaultPath); return; }
            await ProtectSelectedFolder(selection.SourcePath!, selection.IncompleteSibling);
            ready = vault != null && protectedFolder?.FolderPath is string prepared && SamePath(path, prepared);
        }, "Open from Explorer");
        if (!ready || vault == null) return;
        using var dialog = new QuickVaultDialog(
            CurrentQuickState,
            async secret =>
            {
                password.Text = secret;
                await Run(UnlockPassword, "Unlock from Explorer");
                return key != null && HasOpenFiles && lastError == null;
            },
            () => Run(LockVault, "Lock from Explorer"),
            () => Process.Start(new ProcessStartInfo(OpenPath) { UseShellExecute = true }),
            () => OfferShortcut(showSuccess: true),
            async secret =>
            {
                password.Text = secret;
                try { await Run(RemoveProtection, "Remove protection"); }
                finally { password.Clear(); }
                return vault == null && releasedPath != null;
            },
            async () =>
            {
                bool success = false;
                await Run(async () => { success = await UnlockWithHello(); }, "Unlock with Windows Hello");
                return success && key != null && HasOpenFiles && lastError == null;
            },
            () => Run(ManageWindowsHello, "Windows Hello setup"),
            () => Run(PasswordRecovery, "Password recovery"));
        dialog.ShowDialog(this);
        RefreshState();
    }
    private static bool SamePath(string left, string right) => string.Equals(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);

    private void OfferShortcut(bool showSuccess = false)
    {
        if (vault == null) return;
        try
        {
            PublishExplorerIndicator(CurrentFolderStatus(includeBusy: false), force: true);
            if (indicatorWarning != null) throw new IOException(indicatorWarning);
            string link = VaultShortcut.Create(vault.Root, Environment.ProcessPath!);
            if (showSuccess) MessageBox.Show(Form.ActiveForm ?? this, "Shortcut ready:\n" + link + "\n\nKeep the entire encrypted directory. The shortcut contains no files or password.", "Folden shortcut");
        }
        catch (Exception error)
        {
            // A navigation failure must not invalidate a completed cryptographic operation.
            MessageBox.Show(Form.ActiveForm ?? this, "The vault operation is unchanged, but its shortcut could not be created. Use Open vault to select:\n\n"
                + vault.Root + "\n\n" + error.Message, "Shortcut unavailable", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
