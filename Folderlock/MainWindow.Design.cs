using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    private readonly AccentLabel status = new();
    private readonly Label detail = new();
    private readonly InformationCard notice = new();
    private readonly DesignButton protect = new() { Glyph = AppGlyph.FolderLock, Primary = true };
    private readonly DesignButton create = new() { Glyph = AppGlyph.Plus };
    private readonly DesignButton select = new() { Glyph = AppGlyph.Folder };
    private readonly DesignButton unlock = new() { Glyph = AppGlyph.Unlock, Primary = true };
    private readonly DesignButton recovery = new();
    private readonly DesignButton helloUnlock = new() { Glyph = AppGlyph.Fingerprint };
    private readonly DesignButton helloManage = new() { Glyph = AppGlyph.Shield };
    private readonly DesignButton open = new() { Glyph = AppGlyph.FolderFilled, ActionTile = true, Description = "Browse unlocked files" };
    private readonly DesignButton add = new() { Glyph = AppGlyph.Upload, ActionTile = true, Description = "Copy files into this vault" };
    private readonly DesignButton lockButton = new() { Glyph = AppGlyph.Lock, ActionTile = true, Description = "Encrypt and lock files" };
    private readonly DesignButton removeProtection = new() { Glyph = AppGlyph.Unlock };
    private readonly DesignButton keyboardHelp = new() { Text = "Shortcuts (F1)", Glyph = AppGlyph.Info };
    private readonly TextBox password = new();
    private readonly AppCanvas canvas = new();
    private readonly Panel surface = new();
    private readonly BrandIcon brand = new();
    private readonly Label title = new() { Text = "Folden" };
    private readonly Label subtitle = new() { Text = "Your files, private while locked." };
    private readonly Label selectionLabel = new() { Text = "Selected folder" };
    private readonly FolderStatusBadge statusBadge = new();
    private readonly Label actionsLabel = new() { Text = "Folder actions" };
    private readonly Label passwordLabel = new() { Text = "Password" };
    private readonly ProtectionPanel protectionCard = new();
    private PasswordPanel passwordPanel = null!;
    private bool layingOut;
    private readonly Dictionary<Control, Font> designFonts = new();
    private readonly ToolTip hints = new() { InitialDelay = 500, ReshowDelay = 150, AutoPopDelay = 12000, ShowAlways = true };

    private void InitializeDesign()
    {
        SuspendLayout();
        Text = "Folden";
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true; BackColor = Design.Background; ForeColor = Design.Ink;
        Font = Design.Font(14);
        Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale = DeviceDpi / 96f;
        MinimumSize = new Size(Math.Min((int)(760 * scale), work.Width), Math.Min((int)(560 * scale), work.Height));
        ClientSize = new Size(Math.Min((int)(1040 * scale), work.Width - 48), Math.Min((int)(760 * scale), work.Height - 80));
        StartPosition = FormStartPosition.CenterScreen;
        canvas.Dock = DockStyle.Fill; Controls.Add(canvas); canvas.Controls.Add(surface);
        surface.BackColor = Design.Background;
        surface.Controls.AddRange(new Control[] { brand, title, subtitle, selectionLabel, statusBadge, actionsLabel, protect, create, select, protectionCard, open, add, lockButton, removeProtection, keyboardHelp, notice });
        foreach (var label in new Label[] { title, subtitle, selectionLabel, actionsLabel, passwordLabel, status, detail })
        {
            label.BackColor = Color.Transparent; label.ForeColor = Design.Ink; label.UseMnemonic = false;
            label.TextAlign = ContentAlignment.MiddleLeft;
        }
        subtitle.ForeColor = detail.ForeColor = Design.Muted;
        status.AutoEllipsis = detail.AutoEllipsis = true;
        status.Text = "Your files. Your space."; detail.Text = "Select a folder or create a vault to get started.";
        password.UseSystemPasswordChar = true; password.PlaceholderText = "Enter password";
        password.AccessibleName = "Password";
        passwordPanel = new PasswordPanel(password);
        protectionCard.Controls.AddRange(new Control[] { status, detail, passwordLabel, passwordPanel, unlock, helloUnlock, helloManage, recovery });
        Setup(protect, "Lock existing folder", ProtectFolder);
        Setup(create, "Create vault", CreateVault);
        Setup(select, "Open vault", SelectVault);
        Setup(unlock, "Unlock", UnlockPassword);
        Setup(recovery, "Forgot password?", PasswordRecovery);
        hints.SetToolTip(recovery, "Reset your password or set up a recovery code for this vault.");
        Setup(helloUnlock, "Unlock with Windows Hello", UnlockWithHello);
        Setup(helloManage, "Set up Windows Hello", ManageWindowsHello);
        Setup(open, "Open files", () => { Process.Start(new ProcessStartInfo(OpenPath) { UseShellExecute = true }); return Task.CompletedTask; });
        Setup(add, "Import folder", ImportFolder);
        Setup(lockButton, "Lock folder", LockVault);
        Setup(removeProtection, "Remove protection", RemoveProtection);
        keyboardHelp.Click += (_, _) =>
        {
            if (!busy && !closing) KeyboardShortcuts.ShowReference(this);
        };
        hints.SetToolTip(removeProtection, "Leave verified files accessible and end this session. Keep an encrypted backup.");
        hints.SetToolTip(protect, "Encrypt an existing folder and remove its accessible copy after verification.");
        hints.SetToolTip(create, "Create a separate encrypted vault for files you import.");
        hints.SetToolTip(select, "Select an existing .folderlock directory.");
        foreach (var item in new[] { (protect, "Ctrl+Shift+O"), (create, "Ctrl+N"), (select, "Ctrl+O"),
            (unlock, "Enter in the password field"), (open, "Ctrl+E"), (add, "Ctrl+I"),
            (lockButton, "Ctrl+Shift+L"), (helloUnlock, "Ctrl+Shift+H") })
            hints.SetToolTip(item.Item1, (hints.GetToolTip(item.Item1) + "\n" + item.Item2).Trim());
        hints.SetToolTip(password, "Ctrl+Shift+U to focus; enter the vault password, then press Enter.");
        foreach (var button in new[] { open, add, lockButton }) button.AccessibleDescription = button.Description;
        detail.TextChanged += (_, _) => hints.SetToolTip(detail, detail.Text);
        status.TextChanged += (_, _) => hints.SetToolTip(status, status.Text);
        protect.TabIndex = 0; create.TabIndex = 1; select.TabIndex = 2; protectionCard.TabIndex = 3;
        passwordPanel.TabIndex = 0; password.TabIndex = 0; unlock.TabIndex = 1;
        recovery.TabIndex = 2; helloUnlock.TabIndex = 3; helloManage.TabIndex = 4;
        open.TabIndex = 4; add.TabIndex = 5; lockButton.TabIndex = 6;
        removeProtection.TabIndex = 7;
        keyboardHelp.TabIndex = 8;
        password.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && unlock.Enabled) { e.SuppressKeyPress = true; await Run(UnlockPassword); }
        };
        canvas.Resize += (_, _) => LayoutDesign();
        notice.TextChanged += (_, _) => LayoutDesign();
        DpiChanged += (_, _) => LayoutDesign();
        using (var bitmap = new Bitmap(48, 48))
        {
            using var g = Graphics.FromImage(bitmap); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Design.AppMark(g, new RectangleF(2, 2, 44, 44));
            IntPtr handle = bitmap.GetHicon();
            try { using var borrowed = Icon.FromHandle(handle); Icon = (Icon)borrowed.Clone(); }
            finally { DestroyIcon(handle); }
        }
        indicatorTimer.Tick += (_, _) => { if (!busy && !closing && !IsDisposed) ApplyFolderStatus(); };
        indicatorTimer.Start();
        ResumeLayout(true); LayoutDesign();
    }

    private void LayoutDesign()
    {
        if (layingOut || passwordPanel == null || canvas.Width <= 0 || canvas.Height <= 0) return;
        layingOut = true;
        int viewportWidth = canvas.ClientSize.Width;
        try
        {
            // Scale with the monitor, not the window: small windows scroll instead of shrinking text.
            float s = DeviceDpi / 96f;
            static int Px(float value) => (int)Math.Round(value);
            float available = canvas.ClientSize.Width / s;
            float width = Math.Min(1040, Math.Max(320, available - 64));
            float left = Math.Max(24, (available - width) / 2);
            void Place(Control control, float x, float y, float w, float h) => control.SetBounds(Px(x * s), Px(y * s), Px(w * s), Px(h * s));
            void SetFont(Control control, float size, bool bold = false)
            {
                float pixels = size * s;
                if (designFonts.TryGetValue(control, out var old) && Math.Abs(old.Size - pixels) < .1f && old.Bold == bold) return;
                var font = Design.Font(pixels, bold); control.Font = font; designFonts[control] = font; old?.Dispose();
            }
            foreach (var button in new[] { protect, create, select, unlock, recovery, helloUnlock, helloManage, open, add, lockButton, removeProtection, keyboardHelp })
            {
                button.ScaleFactor = s; SetFont(button, 14, button.ActionTile); button.Invalidate();
            }
            SetFont(title, 28, true); SetFont(subtitle, 14);
            SetFont(selectionLabel, 14, true); SetFont(actionsLabel, 14, true); SetFont(passwordLabel, 14);
            Place(brand, left, 28, 40, 40); Place(title, left + 56, 20, width - 56, 38);
            Place(subtitle, left + 56, 60, width - 56, 24);
            Place(protect, left, 104, 202, 34); Place(create, left + 210, 104, 144, 34); Place(select, left + 362, 104, 168, 34);
            Place(selectionLabel, left, 158, width - 192, 20);
            statusBadge.ScaleFactor = s; SetFont(statusBadge, 11, true);
            Place(statusBadge, left + width - 184, 154, 184, 28);
            float cardHeight = width < 600 ? 276 : 234;
            protectionCard.ScaleFactor = s; Place(protectionCard, left, 190, width, cardHeight);
            SetFont(status, 18, true); Place(status, 80, 20, width - 104, 28);
            SetFont(detail, 13); Place(detail, 80, 50, width - 104, 24);
            Place(passwordLabel, 24, 104, width - 222, 20);
            Place(recovery, width - 190, 96, 166, 28);
            passwordPanel.ScaleFactor = s; SetFont(password, 14);
            Place(passwordPanel, 24, 132, width - 204, 40); passwordPanel.PerformLayout();
            Place(unlock, width - 168, 132, 144, 40);
            if (width < 600)
            {
                Place(helloUnlock, 24, 184, width - 48, 34);
                Place(helloManage, 24, 226, width - 48, 34);
            }
            else
            {
                Place(helloUnlock, 24, 184, 264, 34);
                Place(helloManage, 300, 184, 232, 34);
            }
            float actionsY = 190 + cardHeight + 24, tilesY = actionsY + 32;
            Place(actionsLabel, left, actionsY, width - 176, 20);
            Place(keyboardHelp, left + width - 164, actionsY - 4, 164, 28);
            // Stack action cards on narrow windows so their labels and descriptions remain legible.
            float noticeY;
            if (width < 760)
            {
                Place(open, left, tilesY, width, 76); Place(add, left, tilesY + 84, width, 76); Place(lockButton, left, tilesY + 168, width, 76);
                Place(removeProtection, left, tilesY + 268, 190, 34);
                noticeY = tilesY + 322;
            }
            else
            {
                float tile = (width - 24) / 3;
                Place(open, left, tilesY, tile, 80); Place(add, left + tile + 12, tilesY, tile, 80); Place(lockButton, left + 2 * (tile + 12), tilesY, tile, 80);
                Place(removeProtection, left, tilesY + 96, 190, 34);
                noticeY = tilesY + 150;
            }
            notice.ScaleFactor = s;
            int noticeHeight = notice.GetPreferredSize(new Size(Px(width * s), 0)).Height;
            notice.SetBounds(Px(left * s), Px(noticeY * s), Px(width * s), noticeHeight); notice.PerformLayout();
            int contentHeight = notice.Bottom + Px(28 * s);
            surface.SetBounds(canvas.AutoScrollPosition.X, canvas.AutoScrollPosition.Y, canvas.ClientSize.Width, contentHeight);
            canvas.AutoScrollMinSize = new Size(0, contentHeight);
            surface.Invalidate(true);
        }
        finally { layingOut = false; }
        // Adding/removing the vertical scrollbar changes the available width during layout.
        if (canvas.ClientSize.Width != viewportWidth) LayoutDesign();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (OperatingSystem.IsWindows()) Design.ApplyTitleBar(this);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { indicatorTimer.Stop(); indicatorTimer.Dispose(); requestServer?.Dispose(); }
        base.Dispose(disposing);
        if (!disposing) return;
        hints.Dispose();
        foreach (var font in designFonts.Values) font.Dispose();
        designFonts.Clear();
    }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyIcon(IntPtr icon);
}
