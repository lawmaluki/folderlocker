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
    private readonly DesignButton protect = new() { Glyph = AppGlyph.FolderLock };
    private readonly DesignButton create = new() { Glyph = AppGlyph.Plus };
    private readonly DesignButton select = new() { Glyph = AppGlyph.Folder };
    private readonly DesignButton unlock = new() { Glyph = AppGlyph.Refresh, Primary = true };
    private readonly DesignButton helloUnlock = new() { Glyph = AppGlyph.Fingerprint };
    private readonly DesignButton open = new() { Glyph = AppGlyph.FolderFilled, ActionTile = true };
    private readonly DesignButton add = new() { Glyph = AppGlyph.Upload, GlyphColor = Color.FromArgb(146, 111, 255), ActionTile = true };
    private readonly DesignButton lockButton = new() { Glyph = AppGlyph.Lock, GlyphColor = Color.FromArgb(35, 199, 150), ActionTile = true };
    private readonly DesignButton hello = new() { Glyph = AppGlyph.Smile, GlyphColor = Design.Amber, ActionTile = true };
    private readonly TextBox password = new();
    private readonly AppCanvas canvas = new();
    private readonly ProtectionPanel protectionCard = new();
    private PasswordPanel passwordPanel = null!;
    private bool layingOut;
    private readonly Dictionary<Control, Font> designFonts = new();
    private readonly ToolTip hints = new() { InitialDelay = 500, ReshowDelay = 150, AutoPopDelay = 12000, ShowAlways = true };

    private void InitializeDesign()
    {
        SuspendLayout();
        Text = "Folderlock — Private by design";
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(9, 13, 26); ForeColor = Design.Ink;
        Font = Design.Font(20);
        MinimumSize = new Size(980, 550);
        Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
        float fit = Math.Min(1340f / Design.CanvasWidth, Math.Min((work.Width - 70f) / Design.CanvasWidth, (work.Height - 90f) / Design.CanvasHeight));
        ClientSize = new Size((int)(Design.CanvasWidth * fit), (int)(Design.CanvasHeight * fit));
        StartPosition = FormStartPosition.CenterScreen;
        canvas.Dock = DockStyle.Fill; Controls.Add(canvas);
        canvas.Controls.AddRange(new Control[] { protect, create, select, protectionCard, open, add, lockButton, hello, notice });
        status.BackColor = detail.BackColor = Color.Transparent;
        status.ForeColor = Design.Ink; detail.ForeColor = Design.Muted;
        status.AutoEllipsis = detail.AutoEllipsis = true;
        status.TextAlign = detail.TextAlign = ContentAlignment.MiddleLeft;
        status.UseMnemonic = detail.UseMnemonic = false;
        status.Text = "Your files. Your space."; detail.Text = "Select a folder or create a vault to get started.";
        password.UseSystemPasswordChar = true;
        password.PlaceholderText = "Enter password or folder PIN";
        password.AccessibleName = "Password or folder PIN";
        passwordPanel = new PasswordPanel(password);
        protectionCard.Controls.AddRange(new Control[] { status, detail, passwordPanel, unlock, helloUnlock });
        Setup(protect, "Lock existing folder", ProtectFolder);
        Setup(create, "Create vault", CreateVault);
        Setup(select, "Open folderlock", SelectVault);
        Setup(unlock, "Unlock", UnlockPassword);
        Setup(helloUnlock, "Use Windows Hello", UnlockHello);
        Setup(open, "Open files", () => { Process.Start(new ProcessStartInfo(OpenPath) { UseShellExecute = true }); return Task.CompletedTask; });
        Setup(add, "Import folder", ImportFolder);
        Setup(lockButton, "Lock folder", LockVault);
        Setup(hello, "Enable Hello", ToggleHello);
        hints.SetToolTip(protect, "Encrypt an existing folder and remove its accessible copy after verification.");
        hints.SetToolTip(create, "Create a separate encrypted vault for files you import.");
        hints.SetToolTip(select, "Select an existing .folderlock directory.");
        detail.TextChanged += (_, _) => hints.SetToolTip(detail, detail.Text);
        protect.TabIndex = 0; create.TabIndex = 1; select.TabIndex = 2; protectionCard.TabIndex = 3;
        passwordPanel.TabIndex = 0; password.TabIndex = 0; unlock.TabIndex = 1; helloUnlock.TabIndex = 2;
        open.TabIndex = 4; add.TabIndex = 5; lockButton.TabIndex = 6; hello.TabIndex = 7;
        password.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && unlock.Enabled) { e.SuppressKeyPress = true; await Run(UnlockPassword); }
        };
        canvas.Resize += (_, _) => LayoutDesign();
        using (var bitmap = new Bitmap(48, 48))
        {
            using var g = Graphics.FromImage(bitmap); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Design.AppMark(g, new RectangleF(2, 2, 44, 44));
            IntPtr handle = bitmap.GetHicon();
            try { using var borrowed = Icon.FromHandle(handle); Icon = (Icon)borrowed.Clone(); }
            finally { DestroyIcon(handle); }
        }
        ResumeLayout(true); LayoutDesign();
    }

    private void LayoutDesign()
    {
        if (layingOut || passwordPanel == null || canvas.Width <= 0 || canvas.Height <= 0) return;
        layingOut = true;
        try
        {
            float s = Math.Min(1, Math.Min(canvas.Width / Design.CanvasWidth, canvas.Height / Design.CanvasHeight));
            float offset = (canvas.Width - Design.CanvasWidth * s) / 2;
            float offsetY = Math.Min(24 * s, Math.Max(0, (canvas.Height - Design.CanvasHeight * s) / 2));
            canvas.ScaleFactor = s; canvas.OffsetX = offset; canvas.OffsetY = offsetY;
            static int Px(float value) => (int)Math.Round(value);
            void Place(Control control, float x, float y, float width, float height, bool topLevel = true) =>
                control.SetBounds(Px(x * s + (topLevel ? offset : 0)), Px(y * s + (topLevel ? offsetY : 0)), Px(width * s), Px(height * s));
            void SetFont(Control control, float size, bool bold = false)
            {
                float pixels = Math.Max(8, size * s);
                if (designFonts.TryGetValue(control, out var old) && Math.Abs(old.Size - pixels) < .1f && old.Bold == bold) return;
                var font = Design.Font(pixels, bold);
                control.Font = font; designFonts[control] = font; old?.Dispose();
            }
            foreach (var button in new[] { protect, create, select, unlock, helloUnlock, open, add, lockButton, hello })
            {
                button.ScaleFactor = s; SetFont(button, button.ActionTile ? 20 : 19, button.Primary); button.Invalidate();
            }
            Place(protect, 96, 146, 250, 46); Place(create, 364, 146, 190, 46); Place(select, 572, 146, 228, 46);
            protectionCard.ScaleFactor = s; Place(protectionCard, 96, 219, 1314, 228);
            status.ScaleFactor = s; SetFont(status, 27, true); Place(status, 100, 23, 1180, 36, false);
            SetFont(detail, 18); Place(detail, 132, 63, 1140, 27, false);
            passwordPanel.ScaleFactor = s; SetFont(password, 19); Place(passwordPanel, 28, 153, 722, 50, false); passwordPanel.PerformLayout();
            Place(unlock, 770, 153, 220, 50, false); Place(helloUnlock, 1010, 153, 276, 50, false);
            Place(open, 96, 471, 315, 68); Place(add, 429, 471, 315, 68);
            Place(lockButton, 762, 471, 315, 68); Place(hello, 1095, 471, 315, 68);
            notice.ScaleFactor = s; Place(notice, 96, 565, 1314, 176);
            canvas.Invalidate(true);
        }
        finally { layingOut = false; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!OperatingSystem.IsWindows()) return;
        Design.ApplyTitleBar(this);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        hints.Dispose();
        foreach (var font in designFonts.Values) font.Dispose();
        designFonts.Clear();
    }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyIcon(IntPtr icon);
}
