using System;
using System.Drawing;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    private readonly IHelloAuthenticator helloAuthenticator = new WindowsHelloAuthenticator();
    private HelloAvailability helloAvailability = new(false, "Select a vault to set up Windows Hello.");
    private bool HelloEnrolled => vault != null && HelloKeyStore.IsEnrolled(vault);

    private void RefreshHelloControls()
    {
        helloAvailability = vault == null ? new(false, "Select a vault to set up Windows Hello.") : helloAuthenticator.Availability;
        bool enrolled = HelloEnrolled;
        helloUnlock.Enabled = vault != null && key == null && !busy && enrolled && helloAvailability.Available;
        helloManage.Enabled = vault != null && !busy && (enrolled || vault.Header.Version == 3 && helloAvailability.Available);
        helloManage.Text = enrolled ? "Forget Windows Hello" : "Set up Windows Hello";
        hints.SetToolTip(helloUnlock, (enrolled ? helloAvailability.Message : "Unlock with your password or set up Windows Hello for this vault on this PC.") + "\nCtrl+Shift+H");
        hints.SetToolTip(helloManage, vault?.Header.Version != 3 ? "Windows Hello setup requires a version-3 vault." : helloAvailability.Message);
    }

    private async Task<bool> UnlockWithHello()
    {
        if (vault == null || key != null) return false;
        password.Clear();
        try
        {
            byte[] candidate = await new HelloKeyStore(helloAuthenticator).UnlockKey(vault, (Form.ActiveForm ?? this).Handle);
            await FinishUnlock(candidate);
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (CryptographicException)
        { throw new InvalidOperationException("Windows Hello could not verify this vault. Use its password and set up Windows Hello again if needed."); }
    }

    private async Task ManageWindowsHello()
    {
        if (vault == null) return;
        Form owner = Form.ActiveForm ?? this;
        if (HelloEnrolled)
        {
            using var confirmation = new HelloSetupDialog(forgetting: true);
            if (confirmation.ShowDialog(owner) != DialogResult.OK) return;
            string value = confirmation.TakePassword();
            Task forget = HelloKeyStore.Forget(vault, value);
            value = string.Empty;
            await forget;
            return;
        }
        using var setup = new HelloSetupDialog();
        if (setup.ShowDialog(owner) != DialogResult.OK) return;
        string secret = setup.TakePassword();
        Task enrollment = new HelloKeyStore(helloAuthenticator).Enroll(vault, secret, owner.Handle);
        secret = string.Empty;
        try { await enrollment; }
        catch (OperationCanceledException) { return; }
        finally { secret = string.Empty; }
        lastError = null;
        MessageBox.Show(owner, "Windows Hello is enabled for this vault on this PC.\n\nAfter locking, choose Unlock with Windows Hello. Windows handles your fingerprint, face or Windows PIN. Keep the vault password for another PC, a Windows Hello reset, or unavailable hardware.",
            "Windows Hello ready", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}

internal sealed class HelloSetupDialog : Form
{
    private readonly TextBox password = new() { UseSystemPasswordChar = true, MaxLength = 1024, PlaceholderText = "Enter this vault's password", AccessibleName = "Vault password for Windows Hello setup" };
    internal HelloSetupDialog(bool forgetting = false)
    {
        Text = forgetting ? "Forget Windows Hello" : "Set up Windows Hello"; StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(530, 328); BackColor = Design.Background; ForeColor = Design.Ink; Font = Design.Font(14);
        var title = new Label { Text = forgetting ? "Forget Windows Hello" : "Enable Windows Hello", Font = Design.Font(23, true), Bounds = new Rectangle(24, 24, 482, 34) };
        var info = new Label { Text = forgetting
            ? "Confirm the vault password to remove this PC's enrollment.\nYour files are unchanged. Windows may retain its passkey;\ncopied or archived records are not revoked by this action."
            : "Confirm the vault password, then approve Windows Hello setup.\nWindows may ask for verification twice. Your Windows PIN,\nface or fingerprint stays managed by Windows.", Bounds = new Rectangle(24, 72, 482, 66) };
        var panel = new PasswordPanel(password) { Bounds = new Rectangle(24, 150, 482, 40), TabIndex = 0 };
        var note = new Label { Text = "This PC only. Keep your vault password as the fallback.", ForeColor = Design.Muted, Bounds = new Rectangle(24, 208, 482, 30) };
        var cancel = new DesignButton { Text = "Cancel", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(242, 264, 116, 40), TabIndex = 1 };
        var enable = new DesignButton { Text = forgetting ? "Forget" : "Continue", Primary = true, Bounds = new Rectangle(370, 264, 136, 40), TabIndex = 2 };
        enable.Click += (_, _) => { if (password.Text.Length > 0) { DialogResult = DialogResult.OK; Close(); } else password.Focus(); };
        Controls.AddRange(new Control[] { title, info, panel, note, cancel, enable });
        AcceptButton = enable; CancelButton = cancel; Shown += (_, _) => password.Focus();
    }
    internal string TakePassword() { string secret = password.Text; password.Clear(); return secret; }
    protected override void Dispose(bool disposing) { if (disposing) password.Clear(); base.Dispose(disposing); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Design.ApplyTitleBar(this); }
}
