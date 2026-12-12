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
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainWindow());
    }
}

public sealed partial class MainWindow : Form
{
    private Vault? vault;
    private ProtectedFolder? protectedFolder;
    private string OpenPath => protectedFolder?.FolderPath ?? vault!.Workspace;
    private bool HasOpenFiles => vault != null && Directory.Exists(OpenPath);
    private byte[]? key;
    private bool busy, closing;
    private bool lockVerified;
    private string? lastError;
    private string operation = "";
    public MainWindow()
    {
        InitializeDesign();
        FormClosing += OnClosing;
        Shown += async (_, _) =>
        {
            await RefreshState();
            string root = Path.Combine(Vault.LocalRoot, "Open");
            if (Directory.Exists(root) && Directory.GetDirectories(root).Length > 0)
                MessageBox.Show(this, "An earlier session left accessible files on this computer. Open the matching vault and unlock it to recover your work, then lock it.\n\nLocation: " + root, "Recovery needed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                ? "The password/PIN is incorrect, or the encrypted data could not be verified."
                : ex.Message;
            lockVerified = false;
            // Leave the result visible in the main window; a dismissed dialog must not hide failure.
            try
            {
                string log = Path.Combine(Vault.LocalRoot, "Diagnostics"); Directory.CreateDirectory(log);
                File.AppendAllText(Path.Combine(log, "errors.log"), DateTimeOffset.Now.ToString("O") + " " + actionName + "\n" + ex + "\n\n");
            }
            catch { /* Logging must not replace the operation's error. */ }
            MessageBox.Show(this, lastError + "\n\nThis action did not finish. Files may still be accessible. The error will remain in the main window.", "Folderlock — action failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        open.Enabled = loaded && unlocked && HasOpenFiles && !busy;
        add.Enabled = open.Enabled && protectedFolder == null;
        lockButton.Enabled = hello.Enabled = loaded && unlocked && !busy;
        lockButton.Text = vault != null && protectedFolder == null ? "Lock vault" : "Lock folder";
        helloUnlock.Enabled = loaded && !unlocked && !busy && HelloService.Enrolled(vault!);
        hello.Text = loaded && HelloService.Enrolled(vault!) ? "Disable Hello" : "Enable Hello";
        status.Text = busy ? "Working…" : unlocked ? "Vault open" : leftovers ? "Recovery needed • files accessible" : loaded ? "Vault locked" : "Your files. Your space.";
        status.ForeColor = Design.Ink;
        status.AccentColor = leftovers || unlocked ? Design.Amber : Color.FromArgb(106, 222, 193);
        detail.Text = loaded ? vault!.Root : "Lock an existing folder or create a private vault to get started.";
        notice.Text = "HOW IT WORKS\n\n" + (unlocked
            ? "Work on files inside the app's opened folder. Close editors before locking. Lock vault saves an encrypted snapshot, verifies it, then removes the working copy.\n\nImported originals remain in their original location. Remove those separately only after checking your vault and backup."
            : "Unlock with your vault password. Windows Hello can optionally use your device PIN, fingerprint or face when configured in Windows.\n\nThis is a development build. Keep backups and use test files first. A forgotten password cannot be reset to recover encrypted data.");
        if (!loaded)
            notice.Text = "A PRIVATE SPACE FOR YOUR FILES\n\nLock existing folder protects files in their current location. Create vault makes a separate encrypted space. Open folderlock returns to a vault you already have.\n\nUse test files and keep an independent backup. A forgotten password or folder PIN cannot be reset.";
        if (protectedFolder != null)
        {
            status.Text = busy ? operation + "…" : unlocked ? "Folder open / files accessible" : lockVerified ? "Folder locked / verified" : "Folder selected / unlock to inspect";
            detail.Text = unlocked ? protectedFolder.FolderPath ?? vault!.Root : vault!.Root;
            notice.Text = "EXISTING FOLDER PROTECTION\n\n" + (unlocked
                ? "Open files uses the original folder location. Close all programs using these files, then Lock folder to save and verify an encrypted snapshot and remove the accessible folder. If a lock fails, keep both locations and retry."
                : "Enter the password or folder PIN to restore the original folder beside this .folderlock. An interrupted session may have left accessible files; authenticate to recover, then lock again.")
                + "\n\nKeep the entire .folderlock directory. Use disposable files and an independent backup while testing. A forgotten password or PIN cannot be reset.";
        }
        if (!busy && lastError != null)
        {
            status.Text = "Action failed — protection not confirmed";
            status.ForeColor = Color.FromArgb(255, 170, 130);
            notice.Text = "LAST ACTION: " + operation + "\n\n" + lastError
                + "\n\nFiles may still be accessible. If the encrypted metadata is missing and the original folder is intact, use Restart folder protection to preserve the old vault and protect the original with a new credential.";
        }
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
        bool preserveExisting = Directory.Exists(selectedPath + ".folderlock") || File.Exists(selectedPath + ".folderlock");
        if (preserveExisting && MessageBox.Show(this,
            "An encrypted sibling already exists.\n\nCreate new protection for the accessible original folder?\n\nThe existing .folderlock will be preserved. A new encrypted sibling with a unique name will use the credential you choose next. Old encrypted contents are not repaired or merged. Continue only if the original folder contains the files you want to protect.",
            "Preserve existing vault", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        using var credentials = new PasswordDialog(allowPin: true);
        if (credentials.ShowDialog(this) != DialogResult.OK) return;
        if (MessageBox.Show(this,
            "Lock this folder?\n\n" + selectedPath + "\n\nThe app will encrypt and verify its contents, then remove the accessible folder. Keep the sibling .folderlock directory; unlocking restores your folder here.\n\nClose all programs using these files. Keep an independent backup. File permissions, timestamps and other filesystem metadata are not preserved. A numeric PIN is easier to guess than a strong password. Use test files first.",
            "Encrypt existing folder", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        string secret = credentials.Secret;
        var prepared = await Task.Run(() => ProtectedFolder.Prepare(selectedPath, secret, preserveExisting));
        byte[] candidate;
        try { candidate = await Task.Run(() => prepared.Vault.PasswordKey(secret)); }
        catch { prepared.Vault.Dispose(); throw; }
        if (key != null) CryptographicOperations.ZeroMemory(key);
        vault?.Dispose(); vault = prepared.Vault; protectedFolder = prepared;
        key = candidate; lockVerified = false;
        await LockVault();
        MessageBox.Show(this, "Folder locked. To restore it, enter your password or PIN and choose Unlock.\n\nEncrypted folder:\n" + vault.Root, "Folder locked");
    }
    private async Task CreateVault()
    {
        using var dialog = new SaveFileDialog { Title = "Choose a new vault name and location", Filter = "Folderlock vault folder|*.folderlock", AddExtension = true, FileName = "Private.folderlock" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var credentials = new PasswordDialog();
        if (credentials.ShowDialog(this) != DialogResult.OK) return;
        string destination = dialog.FileName, secret = credentials.Secret;
        var newVault = await Task.Run(() => Vault.Create(destination, secret));
        vault?.Dispose(); vault = newVault; protectedFolder = null; lockVerified = false; lastError = null;
    }
    private Task SelectVault()
    {
        using var dialog = new FolderBrowserDialog { Description = "Select your .folderlock vault folder", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            if (vault != null && Path.GetFullPath(dialog.SelectedPath).Equals(vault.Root, StringComparison.OrdinalIgnoreCase)) return Task.CompletedTask;
            var selected = Vault.Load(dialog.SelectedPath); vault?.Dispose(); vault = selected;
            protectedFolder = selected.Header.ExistingFolder ? new ProtectedFolder(selected) : null;
            lockVerified = false;
            lastError = null;
        }
        password.Clear(); return Task.CompletedTask;
    }
    private async Task UnlockPassword()
    {
        string value = password.Text; password.Clear();
        byte[] candidate = key != null ? (byte[])key.Clone() : await Task.Run(() => vault!.PasswordKey(value));
        await FinishUnlock(candidate);
    }
    private async Task UnlockHello() => await FinishUnlock(await HelloService.Unlock(vault!, Handle));
    private async Task FinishUnlock(byte[] candidate)
    {
        try
        {
            await Task.Run(() => { if (protectedFolder != null) protectedFolder.Unlock(candidate); else vault!.Unlock(candidate); });
            if (key != null) CryptographicOperations.ZeroMemory(key);
            key = candidate;
            lockVerified = false;
            lastError = null;
        }
        catch { CryptographicOperations.ZeroMemory(candidate); throw; }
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
            Vault.SafeTree(source); Vault.SafeTree(workspace); Directory.CreateDirectory(destination);
            foreach (string item in Vault.Walk(source))
            {
                string relative = Path.GetRelativePath(source, item); Vault.ValidateRelative(relative);
                string target = Path.Combine(destination, relative);
                if (Directory.Exists(item)) Directory.CreateDirectory(target);
                else { Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(item, target, false); }
            }
        });
        MessageBox.Show(this, "Copied into the opened vault. Click Lock vault to encrypt your changes.\n\nThe original folder remains accessible at:\n" + source, "Folder imported");
    }
    private async Task LockVault()
    {
        await Task.Run(() => { if (protectedFolder != null) protectedFolder.Lock(key!); else vault!.Lock(key!); });
        CryptographicOperations.ZeroMemory(key!); key = null;
        lockVerified = true;
        lastError = null;
    }
    private async Task ToggleHello()
    {
        if (HelloService.Enrolled(vault!)) { HelloService.Disable(vault!); return; }
        if (!await HelloService.Available()) throw new InvalidOperationException("Set up Windows Hello in Windows Settings → Accounts → Sign-in options first. Your password still works without biometric hardware.");
        if (MessageBox.Show(this, "Windows Hello is a convenience option on this Windows account. It stores an account-protected copy of the vault key.\n\nSoftware already running as your Windows user could access that key without the Hello prompt. Keep this disabled if you need password-only protection from other software on your account.\n\nEnable Windows Hello?", "Enable device unlock", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
        await HelloService.Enroll(vault!, key!, Handle);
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
    public string Secret => first.Text;
    public PasswordDialog(bool allowPin = false)
    {
        Text = allowPin ? "Protect your folder" : "Protect your vault";
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520, 442); FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        BackColor = Color.FromArgb(14, 19, 35); ForeColor = Design.Ink; Font = Design.Font(15);
        var heading = new Label { Text = "Make it yours. Keep it private.", Bounds = new Rectangle(28, 26, 464, 34), Font = Design.Font(23, true) };
        var guidance = new Label
        {
            Text = allowPin ? "Use a password with 12+ characters or a PIN with 8+ digits.\nA strong password is harder to guess."
                : "Choose a password or passphrase with 12+ characters.\nKeep it safe: a forgotten password cannot be reset.",
            Bounds = new Rectangle(28, 70, 464, 48), ForeColor = Design.Muted
        };
        var firstLabel = new Label { Text = allowPin ? "Password or folder PIN" : "Password", Bounds = new Rectangle(28, 132, 464, 22), ForeColor = Design.Muted };
        var secondLabel = new Label { Text = "Confirm your credential", Bounds = new Rectangle(28, 218, 464, 22), ForeColor = Design.Muted };
        first.UseSystemPasswordChar = second.UseSystemPasswordChar = true;
        first.PlaceholderText = allowPin ? "Enter password or folder PIN" : "Enter password";
        second.PlaceholderText = "Enter it again";
        first.AccessibleName = firstLabel.Text; second.AccessibleName = secondLabel.Text;
        var firstPanel = new PasswordPanel(first) { Bounds = new Rectangle(28, 160, 464, 46), TabIndex = 0 };
        var secondPanel = new PasswordPanel(second) { Bounds = new Rectangle(28, 246, 464, 46), TabIndex = 1 };
        var validation = new Label { Bounds = new Rectangle(28, 304, 464, 44), ForeColor = Color.FromArgb(255, 170, 130), AccessibleName = "Credential validation", AutoEllipsis = true };
        var cancel = new DesignButton { Text = "Cancel", Bounds = new Rectangle(200, 366, 116, 44), TabIndex = 2, DialogResult = DialogResult.Cancel };
        var submit = new DesignButton { Text = allowPin ? "Continue" : "Create vault", Glyph = AppGlyph.Lock, Primary = true, Bounds = new Rectangle(328, 366, 164, 44), TabIndex = 3 };
        submit.Click += (_, _) =>
        {
            if (first.Text != second.Text) { validation.Text = "The entries do not match. Please try again."; second.Focus(); second.SelectAll(); return; }
            try { Vault.ValidateSecret(first.Text, allowPin); }
            catch (ArgumentException error) { validation.Text = error.Message; first.Focus(); return; }
            DialogResult = DialogResult.OK; Close();
        };
        first.TextChanged += (_, _) => validation.Text = "";
        second.TextChanged += (_, _) => validation.Text = "";
        Controls.AddRange(new Control[] { heading, guidance, firstLabel, firstPanel, secondLabel, secondPanel, validation, cancel, submit });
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
