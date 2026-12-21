using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

internal sealed record QuickVaultState(string Path, bool Authenticated, bool Open, bool Verified, string? Error, bool Recovery, bool Removed = false, FolderStatus? Indicator = null);

internal sealed class QuickVaultDialog : Form
{
    private readonly TextBox password = new() { UseSystemPasswordChar = true, MaxLength = 1024, PlaceholderText = "Enter vault password", AccessibleName = "Vault password" };
    private readonly Label status = new(), guidance = new();
    private readonly DesignButton unlock = new() { Text = "Unlock and open", Glyph = AppGlyph.Unlock, Primary = true };
    private readonly DesignButton open = new() { Text = "Open files", Glyph = AppGlyph.Folder };
    private readonly DesignButton lockAgain = new() { Text = "Lock again", Glyph = AppGlyph.Lock };
    private readonly DesignButton remove = new() { Text = "Remove protection", Glyph = AppGlyph.Unlock };
    private readonly Func<QuickVaultState> state;
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 2000 };
    private bool running;
    internal QuickVaultDialog(Func<QuickVaultState> state, Func<string, Task<bool>> doUnlock, Func<Task> doLock, Action doOpen, Action shortcut, Func<string, Task<bool>> doRemove)
    {
        this.state = state;
        Text = "Folderlock"; Font = Design.Font(14); BackColor = Design.Background; ForeColor = Design.Ink;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, 436); FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        status.SetBounds(24, 20, 512, 32); status.Font = Design.Font(21, true);
        var path = new TextBox { Text = state().Path, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Design.Background,
            ForeColor = Design.Muted, Bounds = new Rectangle(24, 60, 512, 40), Multiline = true, ScrollBars = ScrollBars.Vertical, AccessibleName = "Encrypted vault location", TabStop = false };
        guidance.SetBounds(24, 112, 512, 62); guidance.ForeColor = Design.Muted;
        var panel = new PasswordPanel(password) { Bounds = new Rectangle(24, 190, 512, 40), TabIndex = 0 };
        unlock.SetBounds(24, 246, 180, 40); unlock.TabIndex = 1;
        open.SetBounds(216, 246, 150, 40); open.TabIndex = 2;
        lockAgain.SetBounds(378, 246, 158, 40); lockAgain.TabIndex = 3;
        remove.SetBounds(24, 302, 190, 36); remove.TabIndex = 4;
        var link = new DesignButton { Text = "Create shortcut", Bounds = new Rectangle(24, 372, 164, 36), TabIndex = 5 };
        var dashboard = new DesignButton { Text = "Back to dashboard", Bounds = new Rectangle(350, 372, 186, 36), TabIndex = 6, DialogResult = DialogResult.Cancel };
        Controls.AddRange(new Control[] { status, path, guidance, panel, unlock, open, lockAgain, remove, link, dashboard });
        CancelButton = dashboard; AcceptButton = unlock;
        async Task Execute(Func<Task> action)
        {
            if (running) return;
            running = true; RefreshState(); link.Enabled = dashboard.Enabled = false;
            try { await action(); }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Folderlock", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { running = false; link.Enabled = dashboard.Enabled = true; RefreshState(); }
        }
        unlock.Click += async (_, _) => await Execute(async () =>
        {
            string secret = password.Text; password.Clear();
            bool success;
            try { success = await doUnlock(secret); } finally { secret = string.Empty; }
            if (success) doOpen();
        });
        open.Click += async (_, _) => await Execute(() => { doOpen(); return Task.CompletedTask; });
        lockAgain.Click += async (_, _) =>
        {
            if (MessageBox.Show(this, "Close editors using these files. Lock now to encrypt and verify changes, then remove the accessible copy?", "Lock again",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK) await Execute(doLock);
        };
        link.Click += (_, _) => shortcut();
        remove.Click += async (_, _) =>
        {
            bool completed = false;
            await Execute(async () =>
            {
                string secret = password.Text; password.Clear();
                try { completed = await doRemove(secret); } finally { secret = string.Empty; }
            });
            if (completed) { DialogResult = DialogResult.OK; Close(); }
        };
        FormClosing += (_, e) => { if (running) e.Cancel = true; password.Clear(); };
        refreshTimer.Tick += (_, _) => { if (!running && !IsDisposed) RefreshState(); };
        Shown += (_, _) => { RefreshState(); refreshTimer.Start(); if (password.Enabled) password.Focus(); };
    }
    private void RefreshState()
    {
        QuickVaultState current = state();
        if (current.Removed)
        {
            status.Text = "Protection removed"; guidance.Text = "Files remain accessible. The managed session has ended.";
            password.Enabled = unlock.Enabled = open.Enabled = lockAgain.Enabled = remove.Enabled = false;
            return;
        }
        FolderStatus visible = running ? FolderStatus.Working : current.Indicator ?? FolderStatusDisplay.Resolve(true, false, current.Authenticated, current.Open, current.Verified,
            current.Recovery && !current.Open, false, current.Error != null);
        status.Text = visible == FolderStatus.Working ? "Working…" : visible == FolderStatus.Open ? "UNLOCKED / files accessible"
            : visible == FolderStatus.Locked ? "LOCKED / verified" : visible == FolderStatus.Attention ? "CHECK FOLDER / not confirmed" : "NOT CHECKED / enter password";
        status.ForeColor = visible == FolderStatus.Locked ? Design.Success : visible == FolderStatus.Attention ? Design.Error
            : visible == FolderStatus.Open ? Design.Amber : Design.Ink;
        guidance.Text = current.Error != null ? "The action did not finish. Files may still be accessible. The dashboard retains the full error and recovery guidance."
            : current.Authenticated ? "Open files are readable by programs running as your Windows user. Lock again when you finish. Returning to the dashboard leaves this session open."
            : "Enter your password to restore or recover files. An interrupted session may have left accessible copies. Keep the entire encrypted directory.";
        password.Enabled = !running && !current.Authenticated;
        unlock.Enabled = !running && (!current.Authenticated || !current.Open);
        unlock.Text = current.Authenticated ? "Recover and open" : "Unlock and open";
        open.Enabled = !running && current.Open;
        lockAgain.Enabled = !running && current.Authenticated;
        remove.Enabled = !running;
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
    protected override void Dispose(bool disposing) { if (disposing) refreshTimer.Dispose(); base.Dispose(disposing); }
}
