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

public sealed class MainWindow : Form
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
    private readonly Label title = new(), status = new(), detail = new(), notice = new();
    private readonly Button protect = new(), create = new(), select = new(), unlock = new(), helloUnlock = new(), open = new(), add = new(), lockButton = new(), hello = new();
    private readonly TextBox password = new();
    private readonly Color ink = Color.FromArgb(224, 233, 242), muted = Color.FromArgb(151, 169, 187), panel = Color.FromArgb(24, 37, 53);

    public MainWindow()
    {
        Text = "Folderlock • Folder protection"; MinimumSize = new Size(950, 690); Size = new Size(1080, 750);
        StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(13, 23, 36); ForeColor = ink;
        Font = new Font("Segoe UI", 10);
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(32), ColumnCount = 1, RowCount = 6 };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 52)); shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 80)); shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 110)); shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); Controls.Add(shell);
        title.Text = "Folderlock"; title.Font = new Font("Segoe UI", 26, FontStyle.Bold); title.Dock = DockStyle.Fill; shell.Controls.Add(title);
        var top = new FlowLayoutPanel { Dock = DockStyle.Fill };
        Setup(protect, "Lock existing folder", ProtectFolder); Setup(create, "Create vault", () => CreateVault()); Setup(select, "Open .folderlock", () => SelectVault()); top.Controls.AddRange(new Control[] { protect, create, select }); shell.Controls.Add(top);
        var heading = new Panel { Dock = DockStyle.Fill };
        status.Text = "Your files. Your space."; status.Font = new Font("Segoe UI", 20, FontStyle.Bold); status.SetBounds(0, 8, 900, 36);
        detail.Text = "Create an encrypted vault to get started."; detail.ForeColor = muted; detail.SetBounds(0, 49, 900, 28); detail.AutoEllipsis = true;
        heading.Controls.AddRange(new Control[] { status, detail }); shell.Controls.Add(heading);
        var auth = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = panel, Padding = new Padding(20), WrapContents = true };
        var label = new Label { Text = "PASSWORD / FOLDER PIN", ForeColor = muted, Width = 850, Height = 24 }; auth.Controls.Add(label);
        password.Width = 310; password.UseSystemPasswordChar = true; password.Font = new Font("Segoe UI", 13); password.PlaceholderText = "Enter password or folder PIN";
        password.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter && unlock.Enabled) { e.SuppressKeyPress = true; await Run(UnlockPassword); } };
        Setup(unlock, "Unlock", UnlockPassword); Setup(helloUnlock, "Use Windows Hello", UnlockHello);
        auth.Controls.AddRange(new Control[] { password, unlock, helloUnlock }); shell.Controls.Add(auth);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 22, 0, 0) };
        Setup(open, "Open files", () => { Process.Start(new ProcessStartInfo(OpenPath) { UseShellExecute = true }); return Task.CompletedTask; });
        Setup(add, "Import folder", ImportFolder); Setup(lockButton, "Lock vault", LockVault); Setup(hello, "Windows Hello", ToggleHello);
        actions.Controls.AddRange(new Control[] { open, add, lockButton, hello }); shell.Controls.Add(actions);
        notice.Dock = DockStyle.Fill; notice.ForeColor = muted; notice.Padding = new Padding(18); notice.BackColor = panel; shell.Controls.Add(notice);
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
        button.Text = text; button.AutoSize = true; button.Height = 38; button.Padding = new Padding(12, 5, 12, 5); button.Margin = new Padding(0, 0, 12, 8);
        button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderColor = Color.FromArgb(65, 89, 111); button.BackColor = panel; button.ForeColor = ink;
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
        protect.Text = canRestart ? "Restart folder protection" : "Lock existing folder";
        create.Enabled = select.Enabled = !busy && !unlocked;
        password.Enabled = loaded && !unlocked && !busy;
        unlock.Enabled = loaded && !busy && (!unlocked || (protectedFolder != null && !HasOpenFiles));
        unlock.Text = unlocked ? "Recover files" : "Unlock";
        open.Enabled = loaded && unlocked && HasOpenFiles && !busy;
        add.Enabled = open.Enabled && protectedFolder == null;
        lockButton.Enabled = hello.Enabled = loaded && unlocked && !busy;
        lockButton.Text = protectedFolder == null ? "Lock vault" : "Lock folder";
        helloUnlock.Enabled = loaded && !unlocked && !busy && HelloService.Enrolled(vault!);
        hello.Text = loaded && HelloService.Enrolled(vault!) ? "Disable Hello" : "Enable Hello";
        status.Text = busy ? "Working…" : unlocked ? "Vault open" : leftovers ? "Recovery needed • files accessible" : loaded ? "Vault locked" : "Your files. Your space.";
        status.ForeColor = leftovers || unlocked ? Color.FromArgb(255, 205, 130) : Color.FromArgb(106, 222, 193);
        detail.Text = loaded ? vault!.Root : "Create an encrypted vault to get started.";
        notice.Text = "HOW IT WORKS\n\n" + (unlocked
            ? "Work on files inside the app's opened folder. Close editors before locking. Lock vault saves an encrypted snapshot, verifies it, then removes the working copy.\n\nImported originals remain in their original location. Remove those separately only after checking your vault and backup."
            : "Unlock with your vault password. Windows Hello can optionally use your device PIN, fingerprint or face when configured in Windows.\n\nThis is a development build. Keep backups and use test files first. A forgotten password cannot be reset to recover encrypted data.");
        if (protectedFolder != null)
        {
            status.Text = busy ? operation + "…" : unlocked ? "Folder unlocked — files accessible" : lockVerified ? "Folder locked — verified" : "Folder selected — unlock to inspect";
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
        Text = allowPin ? "Protect your folder" : "Protect your vault"; ClientSize = new Size(430, 300); FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent; MaximizeBox = MinimizeBox = false; Font = new Font("Segoe UI", 10);
        var label = new Label { Text = allowPin ? "Password: 12+ characters. Numeric PIN: 8+ digits.\nPINs are easier to guess. Prefer a strong password." : "Choose a password or passphrase (12+ characters).\nKeep it safe: it is your recovery method.", Left = 22, Top = 18, Width = 390, Height = 48 }; Controls.Add(label);
        first.SetBounds(22, 78, 380, 30); first.UseSystemPasswordChar = true; first.PlaceholderText = "Password";
        second.SetBounds(22, 120, 380, 30); second.UseSystemPasswordChar = true; second.PlaceholderText = "Confirm password";
        var submit = new Button { Text = allowPin ? "Continue" : "Create vault", Left = 270, Top = 185, Width = 132, Height = 38 };
        submit.Click += (_, _) =>
        {
            if (first.Text != second.Text) { MessageBox.Show(this, "The entries do not match."); return; }
            try { Vault.ValidateSecret(first.Text, allowPin); }
            catch (ArgumentException error) { MessageBox.Show(this, error.Message); return; }
            DialogResult = DialogResult.OK; Close();
        };
        Controls.AddRange(new Control[] { first, second, submit }); AcceptButton = submit;
    }
}
