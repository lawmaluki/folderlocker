using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.System);
        if (args.Length == 1 && args[0] == "--installation-check")
        {
            // Exercise the bundled runtime and desktop controls without showing a
            // window, acquiring a vault, cleaning caches, or touching user data.
            using var check = new MainWindow();
            _ = check.Handle;
            return;
        }
        // Setup and Uninstall check this mutex so updates never terminate an open session.
        using var installerGuard = new System.Threading.Mutex(false, @"Local\Folderlock.InstallerGuard");
        LaunchRequest request;
        try { request = LaunchRequest.Parse(args); }
        catch (ArgumentException error) { MessageBox.Show(error.Message, "Folderlock request", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        using var instance = AppInstance.TryAcquire();
        if (instance == null)
        {
            if (!InstanceRequests.Send(request).GetAwaiter().GetResult())
                MessageBox.Show("Folderlock could not accept this request. Finish the current dialog or operation and retry. If an older build is running, close it normally and start this version.", "Folderlock already open", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        bool anotherInstance = false;
        foreach (Process process in Process.GetProcessesByName("Folderlock"))
        {
            using (process)
                if (process.Id != Environment.ProcessId)
                {
                    try { if (!string.Equals(process.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) anotherInstance = true; }
                    catch { anotherInstance = true; }
                }
        }
        if (anotherInstance)
        {
            MessageBox.Show("Another Folderlock process is still running. Close every Folderlock window and start this version again. The security update will not run alongside an older process.",
                "Close older Folderlock process", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        int removedHelloKeys;
        try { removedHelloKeys = LegacyHelloKeyStore.RemoveAll(); }
        catch (Exception error)
        {
            MessageBox.Show("Folderlock could not remove old Windows Hello key caches, so it will not start. Resolve the file access problem and try again.\n\n" + error.Message,
                "Folderlock security check failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (removedHelloKeys > 0)
            MessageBox.Show(
                "Windows Hello key caches from an older Folderlock version were removed because other programs running as your Windows user could bypass its prompt.\n\nUse your vault password. Removing these files cannot revoke copies made earlier or guarantee secure erasure. If an old vault used Hello, create a fresh vault with a new password, verify it, and retire the old vault and its backups.",
                "Legacy Windows Hello keys removed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.Run(new MainWindow(request));
    }
}

public sealed partial class MainWindow : Form
{
    private Vault? vault;
    private ProtectedFolder? protectedFolder;
    private string OpenPath => protectedFolder?.FolderPath ?? vault?.Workspace ?? releasedPath!;
    private string? releasedPath, retainedVaultPath;
    private bool HasOpenFiles => vault != null && Directory.Exists(OpenPath);
    private byte[]? key;
    private bool busy, closing;
    private bool lockVerified;
    private string? lastError;
    private string operation = "";
    public MainWindow() : this(new LaunchRequest("show", null)) { }
    internal MainWindow(LaunchRequest initialRequest)
    {
        InitializeDesign();
        FormClosing += OnClosing;
        Shown += async (_, _) =>
        {
            try { requestServer = new InstanceRequests(TryPostRequest); }
            catch (Exception error) { MessageBox.Show(this, "Explorer request forwarding could not start.\n\n" + error.Message, "Folderlock integration"); }
            await RefreshState();
            string root = Path.Combine(Vault.LocalRoot, "Open");
            if (Directory.Exists(root) && Directory.GetDirectories(root).Length > 0)
                MessageBox.Show(this, "An earlier session left accessible files on this computer. Open the matching vault and unlock it to recover your work, then lock it.\n\nLocation: " + root, "Recovery needed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (initialRequest.Action != "show") await HandleRequest(initialRequest);
        };
    }

    private void Setup(Button button, string text, Func<Task> action)
    {
        button.Text = text;
        button.Click += async (_, _) => await Run(action, button.Text);
    }
    private async Task Run(Func<Task> action, string actionName = "Unlock")
    {
        if (busy) return; busy = true; operation = actionName;
        try { await RefreshState(); UseWaitCursor = true; await action(); }
        catch (Exception ex)
        {
            lastError = ex is CryptographicException
                ? "The password is incorrect, or the encrypted data could not be verified."
                : ex.Message;
            lockVerified = false;
            // Leave the result visible in the main window; a dismissed dialog must not hide failure.
            try
            {
                string log = Path.Combine(Vault.LocalRoot, "Diagnostics"); Directory.CreateDirectory(log);
                File.AppendAllText(Path.Combine(log, "errors.log"), DateTimeOffset.Now.ToString("O") + " " + actionName + "\n" + ex + "\n\n");
            }
            catch { /* Logging must not replace the operation's error. */ }
            MessageBox.Show(Form.ActiveForm ?? this, lastError + "\n\nThis action did not finish. Files may still be accessible. The error will remain in the main window.", "Folderlock — action failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { UseWaitCursor = false; busy = false; await RefreshState(); }
    }
    private async Task RefreshState()
    {
        bool loaded = vault != null, unlocked = key != null, leftovers = loaded && (vault!.HasWorkspace || vault.PendingCleanup.Length > 0);
        bool canRestart = protectedFolder != null && unlocked && HasOpenFiles && lastError != null;
        protect.Enabled = !busy && (!unlocked || canRestart);
        protect.Text = canRestart ? "Restart protection" : "Lock existing folder";
        create.Enabled = select.Enabled = !busy && !unlocked;
        password.Enabled = loaded && !unlocked && !busy;
        unlock.Enabled = loaded && !busy && (!unlocked || (protectedFolder != null && !HasOpenFiles));
        unlock.Text = unlocked ? "Recover files" : "Unlock";
        unlock.Glyph = unlocked ? AppGlyph.Refresh : AppGlyph.Unlock;
        open.Enabled = !busy && (loaded && unlocked && HasOpenFiles || !loaded && releasedPath != null && Directory.Exists(releasedPath));
        add.Enabled = loaded && open.Enabled && protectedFolder == null;
        removeProtection.Enabled = loaded && !busy;
        lockButton.Enabled = loaded && unlocked && !busy;
        lockButton.Text = vault != null && protectedFolder == null ? "Lock vault" : "Lock folder";
        status.Text = busy ? "Working…" : unlocked ? "Vault open" : leftovers ? "Recovery needed • files accessible" : loaded ? "Vault locked" : "Your files. Your space.";
        status.ForeColor = Design.Ink;
        status.AccentColor = leftovers || unlocked ? Design.Amber : lockVerified ? Design.Success : Design.Blue;
        detail.Text = loaded ? vault!.Root : "Lock an existing folder or create a private vault to get started.";
        notice.Text = "HOW IT WORKS\n\n" + (unlocked
            ? "Files are ordinary plaintext while open and can be read by programs running as your Windows user. Close editors before locking. Lock vault saves an encrypted snapshot, verifies it, then removes the working copy.\n\nImported originals remain in their original location. Remove those separately only after checking your vault and backup."
            : "Unlock with your vault password.\n\nThis is a development build. Keep backups and use test files first. A forgotten password cannot be reset to recover encrypted data.");
        if (!loaded)
            notice.Text = "A PRIVATE SPACE FOR YOUR FILES\n\nYour files are encrypted while locked. When opened, they are ordinary plaintext accessible to programs running as your Windows user. Lock existing folder protects a folder in place; Create vault makes a separate encrypted space.\n\nUse test files and keep an independent backup. A forgotten password cannot be reset.";
        if (!loaded && releasedPath != null)
        {
            status.Text = busy ? "Working…" : "Protection removed / files accessible";
            status.AccentColor = Design.Amber;
            detail.Text = releasedPath;
            notice.Text = "PROTECTION REMOVED\n\nThis is now an ordinary folder. Closing Folderlock will leave it accessible. The app has ended its managed session."
                + "\n\nFinal encrypted backup: " + retainedVaultPath + ". Keep the entire vault. Future edits to the ordinary folder are not added to this backup.";
        }
        if (protectedFolder != null)
        {
            status.Text = busy ? operation + "…" : unlocked ? "Folder open / files accessible" : leftovers ? "Recovery needed / files accessible" : lockVerified ? "Folder locked / verified" : "Folder selected / unlock to inspect";
            detail.Text = unlocked ? protectedFolder.FolderPath ?? vault!.Root : vault!.Root;
            notice.Text = "EXISTING FOLDER PROTECTION\n\n" + (unlocked
                ? "Files are ordinary plaintext while open and can be read by programs running as your Windows user. Close all programs using them, then Lock folder to save and verify an encrypted snapshot and remove the accessible folder. If a lock fails, keep both locations and retry."
                : "Enter the password to restore the original folder beside this .folderlock. An interrupted session may have left accessible files; authenticate to recover, then lock again.")
                + "\n\nKeep the entire .folderlock directory. Use disposable files and an independent backup while testing. A forgotten password cannot be reset.";
        }
        if (!busy && lastError != null)
        {
            status.Text = "Action failed — protection not confirmed";
            status.ForeColor = Design.Error;
            notice.Text = "LAST ACTION: " + operation + "\n\n" + lastError
                + "\n\nFiles may still be accessible. If the encrypted metadata is missing and the original folder is intact, use Restart protection to preserve the old vault and protect the original with a new credential.";
        }
        if (loaded && vault!.IsLegacy)
        {
            detail.Text = "LEGACY FORMAT — " + detail.Text;
            notice.Text += "\nLegacy vault: create fresh version-3 protection to receive current metadata and stream support with a new data key.";
        }
        else if (loaded && !vault!.SupportsStreams)
            notice.Text += "\nThis version-2 vault supports ordinary files only. Create fresh version-3 protection to preserve download markers and other file streams. Existing vaults are not upgraded in place.";
        protectionCard.StateGlyph = busy ? AppGlyph.Refresh : lastError != null ? AppGlyph.Warning
            : !loaded ? releasedPath != null ? AppGlyph.Unlock : AppGlyph.Shield : unlocked || leftovers ? AppGlyph.Unlock : AppGlyph.Lock;
        protectionCard.StateColor = busy ? Design.Blue : lastError != null ? Design.Error
            : unlocked || leftovers || !loaded && releasedPath != null ? Design.Amber : lockVerified ? Design.Success : Design.Blue;
        protectionCard.Invalidate();
        RefreshHelloControls();
        if (HelloEnrolled) notice.Text += "\n\nWindows Hello is configured for this vault on this PC. The vault password remains the fallback.";
        ApplyFolderStatus();
        if (indicatorWarning != null)
            notice.Text += "\n\nEXPLORER INDICATOR: " + indicatorWarning + " The icon may be out of date; use this window's result. Choose Create shortcut in the compact dialog to retry.";
        await Task.CompletedTask;
    }
    private async Task ProtectFolder()
    {
        string selectedPath;
        if (key != null && protectedFolder?.FolderPath != null && HasOpenFiles)
            selectedPath = protectedFolder.FolderPath;
        else
        {
            using var dialog = new FolderBrowserDialog { Description = "Select an existing local folder to encrypt", UseDescriptionForTitle = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            selectedPath = dialog.SelectedPath;
        }
        await ProtectSelectedFolder(selectedPath);
    }
    private async Task ProtectSelectedFolder(string selectedPath, bool incompleteSibling = false)
    {
        // Surface unsupported/busy files before the user chooses a password. Prepare
        // repeats this check immediately before creating anything to catch later edits.
        await Task.Run(() => ProtectedFolder.ValidateSource(selectedPath));
        bool preserveExisting = Directory.Exists(selectedPath + ".folderlock") || File.Exists(selectedPath + ".folderlock");
        if (preserveExisting && MessageBox.Show(this,
            (incompleteSibling
                ? "The existing encrypted sibling is incomplete: vault.json or current is missing. It cannot be opened as a complete vault.\n\n"
                : "An encrypted sibling already exists.\n\n")
            + "Create new protection for this accessible original folder?\n\n" + selectedPath
            + "\n\nThe existing .folderlock will be preserved. A new encrypted sibling with a unique name will use the password you choose next. Old encrypted contents are not repaired or merged. Continue only after checking that the original folder contains the files you need and keeping an independent backup.",
            "Preserve existing vault", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        using var credentials = new PasswordDialog(existingFolder: true);
        if (credentials.ShowDialog(this) != DialogResult.OK) return;
        if (MessageBox.Show(this,
            "Lock this folder?\n\n" + selectedPath + "\n\nThe app will encrypt and verify its contents, then remove the accessible folder. Keep the sibling .folderlock directory; unlocking restores your folder here.\n\nClose all programs using these files. Keep an independent backup. File permissions, timestamps and other filesystem metadata are not preserved. Use a long, unique password. Use test files first.",
            "Encrypt existing folder", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        string secret = credentials.TakeSecret();
        ProtectedFolder prepared;
        byte[] candidate;
        try
        {
            prepared = await Task.Run(() => ProtectedFolder.Prepare(selectedPath, secret, preserveExisting));
            try { candidate = await Task.Run(() => prepared.Vault.PasswordKey(secret)); }
            catch { prepared.Vault.Dispose(); throw; }
        }
        finally { secret = string.Empty; }
        if (key != null) CryptographicOperations.ZeroMemory(key);
        vault?.Dispose(); vault = prepared.Vault; protectedFolder = prepared;
        key = candidate; lockVerified = false;
        await LockVault();
        OfferShortcut();
        MessageBox.Show(this, "Folder locked. To restore it, enter your password and choose Unlock.\n\nEncrypted folder:\n" + vault.Root, "Folder locked");
    }
    private async Task CreateVault()
    {
        using var dialog = new SaveFileDialog { Title = "Choose a new vault name and location", Filter = "Folderlock vault folder|*.folderlock", AddExtension = true, FileName = "Private.folderlock" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var credentials = new PasswordDialog();
        if (credentials.ShowDialog(this) != DialogResult.OK) return;
        string destination = dialog.FileName, secret = credentials.TakeSecret();
        Vault newVault;
        try { newVault = await Task.Run(() => Vault.Create(destination, secret)); }
        finally { secret = string.Empty; }
        vault?.Dispose(); vault = newVault; protectedFolder = null; lockVerified = false; lastError = null;
        OfferShortcut();
    }
    private Task SelectVault()
    {
        using var dialog = new FolderBrowserDialog { Description = "Select your .folderlock vault folder", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            LoadSelectedVault(dialog.SelectedPath);
        password.Clear(); return Task.CompletedTask;
    }
    private bool LoadSelectedVault(string path)
    {
            if (!ExplorerSelection.HasOpeningMetadata(path)) throw new IOException(ExplorerSelection.MissingMetadataMessage(path));
            if (vault != null && Path.GetFullPath(path).Equals(vault.Root, StringComparison.OrdinalIgnoreCase)) return true;
            var selected = Vault.Load(path);
            if (selected.Header.ExistingFolder && !File.Exists(Path.Combine(selected.Root, "folder.binding")))
            {
                selected.Dispose();
                throw new IOException("This existing-folder vault is missing folder.binding. Keep the entire encrypted directory and recovery files. If the original folder is accessible, choose Lock existing folder on it to create separate protection while preserving this vault. Otherwise restore a complete vault backup.");
            }
            if (selected.IsLegacy && MessageBox.Show(this,
                "This vault uses the legacy format. It remains available for recovery, but its metadata is not protected by the new version-2 context checks.\n\nRecover and verify your files, then protect them in a fresh vault with a new password and data key. Existing vaults are not upgraded in place. Old copies and previously leaked keys cannot be revoked.\n\nOpen this legacy vault?",
                "Legacy vault — migration recommended", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
            { selected.Dispose(); return false; }
            vault?.Dispose(); vault = selected;
            protectedFolder = selected.Header.ExistingFolder ? new ProtectedFolder(selected) : null;
            lockVerified = false;
            lastError = null;
            password.Clear(); return true;
    }
    private async Task UnlockPassword()
    {
        string value = password.Text; password.Clear();
        byte[] candidate;
        try { candidate = key != null ? (byte[])key.Clone() : await Task.Run(() => vault!.PasswordKey(value)); }
        finally { value = string.Empty; }
        await FinishUnlock(candidate);
    }
    private async Task FinishUnlock(byte[] candidate)
    {
        PublishExplorerIndicator(FolderStatus.Working);
        try
        {
            await Task.Run(() => { if (protectedFolder != null) protectedFolder.Unlock(candidate); else vault!.Unlock(candidate); });
            if (key != null) CryptographicOperations.ZeroMemory(key);
            key = candidate;
            lockVerified = false;
            lastError = null;
            PublishExplorerIndicator(FolderStatus.Open);
        }
        catch { PublishExplorerIndicator(FolderStatus.Attention); CryptographicOperations.ZeroMemory(candidate); throw; }
    }
    private async Task ImportFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Select a folder to COPY into the vault. Its original will remain accessible.", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string source = Path.GetFullPath(dialog.SelectedPath), workspace = vault!.Workspace, destination = Path.Combine(workspace, new DirectoryInfo(source).Name);
        static bool Within(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase) || a.StartsWith(b.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (Within(source, vault.Root) || Within(vault.Root, source) || Within(source, Vault.LocalRoot) || Within(Vault.LocalRoot, source))
            throw new IOException("Choose a folder outside the vault and Folderlock's working folders.");
        if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("A folder with that name is already in your vault.");
        await Task.Run(() =>
        {
            Vault.SafeTree(source); Vault.SafeTree(workspace); AlternateStreams.ValidateSource(source, vault.SupportsStreams); Directory.CreateDirectory(destination);
            foreach (string item in Vault.Walk(source))
            {
                string relative = Path.GetRelativePath(source, item); Vault.ValidateRelative(relative);
                string target = Path.Combine(destination, relative);
                AlternateStreams.ValidateSource(item, vault.SupportsStreams);
                if (Directory.Exists(item)) Directory.CreateDirectory(target);
                else { Directory.CreateDirectory(Path.GetDirectoryName(target)!); AlternateStreams.CopyFile(item, target, vault.SupportsStreams); }
            }
        });
        MessageBox.Show(this, "Copied into the opened vault. Click Lock vault to encrypt your changes.\n\nThe original folder remains accessible at:\n" + source, "Folder imported");
    }
    private async Task LockVault()
    {
        PublishExplorerIndicator(FolderStatus.Working);
        try { await Task.Run(() => { if (protectedFolder != null) protectedFolder.Lock(key!); else vault!.Lock(key!); }); }
        catch { PublishExplorerIndicator(FolderStatus.Attention); throw; }
        CryptographicOperations.ZeroMemory(key!); key = null;
        lockVerified = true;
        lastError = null;
        PublishExplorerIndicator(FolderStatus.Locked);
    }
    private async void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (closing) return;
        if (busy) { e.Cancel = true; return; }
        if (key != null)
        {
            e.Cancel = true;
            if (MessageBox.Show(this, "Close editors using vault files, then choose OK to encrypt your changes and close Folderlock.", "Lock before closing", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            await Run(LockVault, "Lock before closing");
            if (key != null)
            {
                if (MessageBox.Show(this, "Locking failed. Close without locking?\n\nYour files may remain accessible. Keep the original and encrypted folders. You can reopen the app to recover or restart protection.", "Folder remains accessible", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                CryptographicOperations.ZeroMemory(key); key = null;
            }
            closing = true; vault?.Dispose(); Close();
        }
        else vault?.Dispose();
    }
}

internal sealed class PasswordDialog : Form
{
    private readonly TextBox first = new(), second = new();
    public string TakeSecret() { string secret = first.Text; first.Clear(); second.Clear(); return secret; }
    public PasswordDialog(bool existingFolder = false)
    {
        Text = existingFolder ? "Protect your folder" : "Protect your vault";
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520, 426); FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        BackColor = Design.Background; ForeColor = Design.Ink; Font = Design.Font(14);
        var heading = new Label { Text = "Set your password", Bounds = new Rectangle(28, 26, 464, 34), Font = Design.Font(24, true) };
        var guidance = new Label
        {
            Text = "Use a unique password or passphrase with at least 16 characters.\nPrefer a generated password or several randomly chosen words.",
            Bounds = new Rectangle(28, 70, 464, 48), ForeColor = Design.Muted
        };
        var firstLabel = new Label { Text = "Password", Bounds = new Rectangle(28, 132, 464, 22), ForeColor = Design.Muted };
        var secondLabel = new Label { Text = "Confirm password", Bounds = new Rectangle(28, 210, 464, 22), ForeColor = Design.Muted };
        first.UseSystemPasswordChar = second.UseSystemPasswordChar = true;
        first.MaxLength = second.MaxLength = 1024;
        first.PlaceholderText = "Enter password";
        second.PlaceholderText = "Enter it again";
        first.AccessibleName = firstLabel.Text; second.AccessibleName = secondLabel.Text;
        var firstPanel = new PasswordPanel(first) { Bounds = new Rectangle(28, 160, 464, 40), TabIndex = 0 };
        var secondPanel = new PasswordPanel(second) { Bounds = new Rectangle(28, 238, 464, 40), TabIndex = 1 };
        var validation = new Label { Bounds = new Rectangle(28, 290, 464, 48), ForeColor = Design.Error, AccessibleName = "Credential validation" };
        var cancel = new DesignButton { Text = "Cancel", Bounds = new Rectangle(200, 358, 116, 40), TabIndex = 2, DialogResult = DialogResult.Cancel };
        var submit = new DesignButton { Text = existingFolder ? "Protect folder" : "Create vault", Glyph = AppGlyph.Lock, Primary = true, Bounds = new Rectangle(328, 358, 164, 40), TabIndex = 3 };
        var generate = new DesignButton { Text = "Generate password", Bounds = new Rectangle(28, 358, 160, 40), TabIndex = 2 };
        cancel.TabIndex = 3; submit.TabIndex = 4;
        generate.Click += (_, _) =>
        {
            first.Text = second.Text = Vault.GeneratePassword();
            validation.ForeColor = Design.Muted;
            validation.Text = "Generated and filled. Use the eye button to view it and save it somewhere safe.";
            first.Focus();
        };
        submit.Click += (_, _) =>
        {
            validation.ForeColor = Design.Error;
            if (first.Text != second.Text) { validation.Text = "The entries do not match. Please try again."; second.Focus(); second.SelectAll(); return; }
            try { Vault.ValidateSecret(first.Text); }
            catch (ArgumentException error) { validation.Text = error.Message; first.Focus(); return; }
            DialogResult = DialogResult.OK; Close();
        };
        first.TextChanged += (_, _) => validation.Text = "";
        second.TextChanged += (_, _) => validation.Text = "";
        Controls.AddRange(new Control[] { heading, guidance, firstLabel, firstPanel, secondLabel, secondPanel, validation, generate, cancel, submit });
        AcceptButton = submit; CancelButton = cancel;
        Shown += (_, _) => first.Focus();
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        foreach (Control control in Controls)
        {
            if (control is PasswordPanel panel) { panel.ScaleFactor = scale; panel.PerformLayout(); }
            if (control is DesignButton button) button.ScaleFactor = scale;
        }
        base.OnLayout(e);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Design.ApplyTitleBar(this); }
}
