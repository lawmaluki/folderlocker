using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    private async Task PasswordRecovery()
    {
        if (vault == null) return;
        Form owner = Form.ActiveForm ?? this;
        password.Clear();
        if (vault.Header.Version != 3)
        {
            MessageBox.Show(owner, "This older vault requires its original password. Check your password manager or a separate backup of the files. Keep the complete encrypted folder.",
                "Password recovery", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool hasCode = vault.HasRecoveryCode;
        bool enrolled = HelloEnrolled;
        using var prompt = new RecoveryDialog(Path.GetFileName(Path.TrimEndingDirectorySeparator(vault.Root)),
            hasCode, enrolled && helloAvailability.Available, enrolled);
        if (prompt.ShowDialog(owner) != DialogResult.OK) return;
        string input = prompt.TakeInput();
        byte[]? proof = null;
        try
        {
            if (!prompt.UseHello && !hasCode)
            {
                // Don't ask someone to write down an unusable code after a wrong password.
                proof = await Task.Run(() => vault.PasswordKey(input));
                input = string.Empty;
                using var code = RecoveryCodeDialog.Create(owner);
                if (code == null) return;
                await Task.Run(() => vault.SaveRecoveryRecord(proof, code));
                MessageBox.Show(owner, "Recovery is ready. Keep the code separate from this vault. Back up the entire .folderlock folder again so your backup includes recovery information.",
                    "Recovery code set up", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            proof = prompt.UseHello
                ? await new HelloKeyStore(helloAuthenticator).UnlockKey(vault, owner.Handle)
                : await Task.Run(() => vault.RecoveryKey(input));
            input = string.Empty;
            using var reset = new PasswordDialog(existingFolder: false, resetting: true);
            if (reset.ShowDialog(owner) != DialogResult.OK) return;
            string replacement = reset.TakeSecret();
            try { await Task.Run(() => vault.ResetPassword(proof, replacement)); }
            finally { replacement = string.Empty; }
            if (key == null) lastError = null;
            MessageBox.Show(owner, (key == null ? "Use your new password to unlock this vault." : "Your files are still open. Use the new password next time you unlock.")
                + "\n\nBack up the entire vault again. If you use Windows Hello, set it up again on each PC. Older backups still use their original passwords.",
                "Password reset", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(owner, "Folden could not read or save the recovery information. Keep the whole vault. Close other programs using it and try again.\n\n" + error.Message,
                "Recovery did not finish", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception error) when (error is CryptographicException or FormatException or InvalidDataException or EndOfStreamException)
        {
            string message = error is FormatException ? error.Message
                : prompt.UseHello ? "Windows Hello could not verify this vault."
                : hasCode ? "Check the recovery code and make sure you selected the right vault. The recovery information may also be damaged."
                : "Check the current vault password. The encrypted data could not be verified.";
            MessageBox.Show(owner, message + "\n\nThe password was not changed. Keep the entire encrypted folder.",
                "Recovery did not finish", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            input = string.Empty;
            if (proof != null) CryptographicOperations.ZeroMemory(proof);
        }
    }
}

internal abstract class RecoveryForm : Form
{
    protected readonly TextBox input = new() { UseSystemPasswordChar = true, MaxLength = 1024 };

    protected RecoveryForm(string title, string heading)
    {
        Text = title;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(556, 410); FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        BackColor = Design.Background; ForeColor = Design.Ink; Font = Design.Font(14);
        Line(heading, 22, 36).Font = Design.Font(23, true);
        var cancel = ActionButton("Cancel", 260, 112, 2);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        Shown += (_, _) => input.Focus();
    }

    protected Label Line(string text, int y, int height)
    {
        var label = new Label { Text = text, Bounds = new Rectangle(26, y, 504, height), UseMnemonic = false };
        Controls.Add(label);
        return label;
    }

    protected void InputBox(string name, int y)
    {
        input.AccessibleName = name;
        Controls.Add(new PasswordPanel(input) { Bounds = new Rectangle(26, y, 504, 40), TabIndex = 0 });
    }

    protected DesignButton ActionButton(string text, int x, int width, int index)
    {
        var button = new DesignButton { Text = text, Bounds = new Rectangle(x, 346, width, 40), TabIndex = index };
        Controls.Add(button);
        return button;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        foreach (Control control in Controls)
        {
            if (control is PasswordPanel panel) { panel.ScaleFactor = DeviceDpi / 96f; panel.PerformLayout(); }
            if (control is DesignButton button) button.ScaleFactor = DeviceDpi / 96f;
        }
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Design.ApplyTitleBar(this); }
    protected override void Dispose(bool disposing) { if (disposing) input.Clear(); base.Dispose(disposing); }
}

internal sealed class RecoveryDialog : RecoveryForm
{
    internal bool UseHello { get; private set; }
    internal string TakeInput() { string value = input.Text; input.Clear(); return value; }

    internal RecoveryDialog(string name, bool hasCode, bool helloReady, bool enrolled)
        : base("Password recovery", "Forgot your password?")
    {
        Line(name, 64, 24).AutoEllipsis = true;
        Line(hasCode
            ? "Enter the recovery code you saved for this vault. After verification, you can set a new password without opening your files."
            : "There is no recovery code in this copy of the vault. If you still know the password, enter it below to set up a code for next time.", 98, 60);
        string label = hasCode ? "Recovery code" : "Current vault password";
        Line(label, 164, 24).ForeColor = Design.Muted;
        input.PlaceholderText = hasCode ? "Eight groups of eight characters" : "Enter password to set up a code";
        InputBox(label, 190);
        string guidance = helloReady ? "You can also verify with Windows Hello to reset your password."
            : enrolled ? "Windows Hello is unavailable. Try the PC where you set it up."
            : "If you set up Windows Hello on another PC, try that PC.";
        Line(guidance + "\nWithout a working sign-in method, check your password manager or a separate copy of your files. Keep the whole .folderlock folder.", 248, 90).ForeColor = Design.Muted;
        if (helloReady)
        {
            var hello = ActionButton("Use Windows Hello", 26, 200, 1);
            hello.Glyph = AppGlyph.Fingerprint;
            hello.Click += (_, _) => { UseHello = true; input.Clear(); DialogResult = DialogResult.OK; };
        }
        var submit = ActionButton(hasCode ? "Verify code" : "Set up code", 384, 146, 3);
        submit.Primary = true; submit.Enabled = false; submit.DialogResult = DialogResult.OK;
        input.TextChanged += (_, _) => submit.Enabled = input.TextLength > 0;
        AcceptButton = submit;
    }
}

internal sealed class RecoveryCodeDialog : RecoveryForm
{
    private readonly TextBox display = new() { ReadOnly = true, Multiline = true, WordWrap = true, TabStop = true,
        AccessibleName = "Private recovery code", BackColor = Design.Input, ForeColor = Design.Ink, BorderStyle = BorderStyle.FixedSingle };

    internal static RecoveryCode? Create(Form owner)
    {
        var code = new RecoveryCode();
        try
        {
            using var dialog = new RecoveryCodeDialog(code);
            if (dialog.ShowDialog(owner) == DialogResult.OK) return code;
        }
        catch { code.Dispose(); throw; }
        code.Dispose();
        return null;
    }

    internal RecoveryCodeDialog(RecoveryCode code) : base("Set up recovery", "Save your recovery code")
    {
        Line("Anyone with this code and the vault can reset your password. Write it down or save it in a password manager, away from the folder. Folden will only show it now.", 66, 68);
        display.Font = new Font("Consolas", 20, FontStyle.Bold, GraphicsUnit.Pixel);
        display.SetBounds(26, 138, 504, 56);
        display.Text = code.Display;
        Controls.Add(display);
        Line("Enter the full code from your saved copy to confirm it.", 212, 26);
        InputBox("Confirm recovery code", 242);
        var feedback = Line("Spaces and dashes are optional.", 290, 46);
        feedback.ForeColor = Design.Muted;
        var next = ActionButton("Continue", 384, 146, 3);
        next.Primary = true;
        next.Click += (_, _) =>
        {
            if (!code.Matches(input.Text))
            {
                feedback.Text = "The codes do not match. Check all eight groups and try again.";
                feedback.ForeColor = Design.Error;
                input.Focus(); input.SelectAll();
                return;
            }
            input.Clear(); display.Clear(); DialogResult = DialogResult.OK;
        };
        AcceptButton = next;
    }
    protected override void Dispose(bool disposing) { if (disposing) display.Clear(); base.Dispose(disposing); }
}
