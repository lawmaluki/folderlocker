using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    private async Task RemoveProtection()
    {
        if (vault == null) return;
        string? destination = null;
        if (protectedFolder == null)
        {
            using var output = new SaveFileDialog { Title = "Choose a NEW ordinary folder for the restored files", Filter = "Folder name|*.*", AddExtension = false, FileName = "Restored files", OverwritePrompt = true };
            if (output.ShowDialog(Form.ActiveForm ?? this) != DialogResult.OK) return;
            destination = output.FileName;
        }
        if (MessageBox.Show(Form.ActiveForm ?? this,
            "Remove protection and leave these files accessible?\n\n"
            + (protectedFolder != null ? "The original folder will be restored or kept in place." : "Files will be restored into this new folder:\n" + destination)
            + "\n\nClose editors first. Folderlock will save and verify a final encrypted backup, then end this session. Files and their supported streams will remain readable without a password. Future edits will not be backed up automatically."
            + "\n\nThe entire encrypted vault will be retained at:\n" + vault.Root,
            "Remove protection", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        byte[]? candidate = null;
        try
        {
            PublishExplorerIndicator(FolderStatus.Working);
            if (key != null) candidate = (byte[])key.Clone();
            else
            {
                string secret = password.Text; password.Clear();
                try { candidate = await Task.Run(() => vault.PasswordKey(secret)); }
                finally { secret = string.Empty; }
            }
            string backup = vault.Root;
            string path = await Task.Run(() => protectedFolder != null
                ? protectedFolder.RemoveProtection(candidate)
                : vault.RemoveProtection(destination!, candidate));
            FinishRemoval(path, backup);
            MessageBox.Show(Form.ActiveForm ?? this, "Protection removed. This folder stays accessible when Folderlock closes:\n\n" + path
                + "\n\nFinal encrypted backup retained at:\n" + backup, "Protection removed", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally { if (candidate != null) CryptographicOperations.ZeroMemory(candidate); }
    }

    private void FinishRemoval(string path, string backup)
    {
        // Called only after verified removal. A failed operation keeps the
        // managed session and its recovery information available.
        if (key != null) CryptographicOperations.ZeroMemory(key);
        key = null;
        PublishExplorerIndicator(FolderStatus.Removed);
        vault!.Dispose(); vault = null; protectedFolder = null;
        password.Clear(); lockVerified = false; lastError = null;
        releasedPath = path; retainedVaultPath = backup;
    }
}
