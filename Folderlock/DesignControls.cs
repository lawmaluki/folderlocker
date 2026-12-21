using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Folderlock;

internal enum AppGlyph { None, FolderLock, Plus, Folder, FolderFilled, Upload, Lock, Unlock, Refresh, Eye, EyeOpen, Shield, Info, Warning, ChevronRight, Fingerprint }

internal sealed class FolderStatusBadge : Control
{
    private FolderStatus state;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal FolderStatus State
    {
        get => state;
        set
        {
            if (state == value) return;
            state = value; Text = FolderStatusDisplay.Label(value);
            AccessibleName = "Folder status: " + Text;
            AccessibleDescription = FolderStatusDisplay.Description(value);
            Invalidate();
        }
    }
    internal FolderStatusBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        TabStop = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        float s = ScaleFactor;
        Color color = state == FolderStatus.Locked ? Design.Success : state is FolderStatus.Open or FolderStatus.Attention or FolderStatus.Removed
            ? Design.Amber : Design.Blue;
        AppGlyph glyph = state == FolderStatus.Locked ? AppGlyph.Lock : state is FolderStatus.Open or FolderStatus.Removed ? AppGlyph.Unlock
            : state == FolderStatus.Attention ? AppGlyph.Warning : state == FolderStatus.Working ? AppGlyph.Refresh : AppGlyph.Info;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Design.FillRound(e.Graphics, new RectangleF(.5f, .5f, Width - 1, Height - 1), 6*s,
            Design.Blend(Design.Surface, color, .10f), Design.Blend(Design.Surface, color, .4f));
        Design.Glyph(e.Graphics, glyph, new RectangleF(10*s, (Height-14*s)/2, 14*s, 14*s), color);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle((int)(32*s), 0, Width-(int)(38*s), Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

// Fluent tokens shared by the main window, credentials and standard Windows dialogs.
internal static class Design
{
    public static bool Dark => Application.IsDarkModeEnabled;
    public static bool HighContrast => SystemInformation.HighContrast;
    public static Color Background => HighContrast ? SystemColors.Window : Dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
    public static Color Surface => HighContrast ? SystemColors.Window : Dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(255, 255, 255);
    public static Color Control => HighContrast ? SystemColors.Control : Dark ? Color.FromArgb(53, 53, 53) : Color.FromArgb(251, 251, 251);
    public static Color Input => HighContrast ? SystemColors.Window : Dark ? Color.FromArgb(35, 35, 35) : Color.FromArgb(253, 253, 253);
    public static Color Ink => HighContrast ? SystemColors.WindowText : Dark ? Color.FromArgb(249, 249, 249) : Color.FromArgb(27, 27, 27);
    public static Color Muted => HighContrast ? SystemColors.WindowText : Dark ? Color.FromArgb(194, 194, 194) : Color.FromArgb(96, 96, 96);
    public static Color Disabled => HighContrast ? SystemColors.GrayText : Dark ? Color.FromArgb(139, 139, 139) : Color.FromArgb(153, 153, 153);
    public static Color Edge => HighContrast ? SystemColors.WindowText : Dark ? Color.FromArgb(65, 65, 65) : Color.FromArgb(223, 223, 223);
    public static Color Blue => HighContrast ? SystemColors.Highlight : Dark ? Color.FromArgb(96, 205, 255) : Color.FromArgb(0, 95, 184);
    public static Color OnAccent => HighContrast ? SystemColors.HighlightText : Dark ? Color.FromArgb(0, 39, 55) : Color.White;
    public static Color Amber => HighContrast ? SystemColors.WindowText : Dark ? Color.FromArgb(252, 225, 0) : Color.FromArgb(157, 93, 0);
    public static Color Error => HighContrast ? SystemColors.WindowText : Dark ? Color.FromArgb(255, 153, 164) : Color.FromArgb(196, 43, 28);
    public static Color Success => HighContrast ? SystemColors.WindowText : Dark ? Color.FromArgb(108, 203, 95) : Color.FromArgb(15, 123, 15);
    private static readonly string TextFamily = FindFont("Segoe UI Variable Text", "Segoe UI");
    private static readonly string IconFamily = FindFont("Segoe Fluent Icons", "Segoe MDL2 Assets");
    private static string FindFont(string preferred, string fallback)
    {
        using var installed = new InstalledFontCollection();
        return installed.Families.Any(f => f.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase)) ? preferred : fallback;
    }
    public static Font Font(float size, bool bold = false) => new(TextFamily, Math.Max(8, size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    public static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
    public static void ApplyTitleBar(Form form)
    {
        int dark = Dark && !HighContrast ? 1 : 0, corners = 2;
        int caption = ColorTranslator.ToWin32(Background), text = ColorTranslator.ToWin32(Ink);
        DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 33, ref corners, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));
    }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Max(.1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure(); return path;
    }
    public static void FillRound(Graphics g, RectangleF bounds, float radius, Color fill, Color? border = null)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using var shape = Round(bounds, radius); using var brush = new SolidBrush(fill);
        g.FillPath(brush, shape);
        if (border.HasValue) { using var pen = new Pen(border.Value); g.DrawPath(pen, shape); }
    }
    public static void Glyph(Graphics g, AppGlyph glyph, RectangleF bounds, Color color)
    {
        string value = glyph switch
        {
            AppGlyph.FolderLock or AppGlyph.Lock => "\uE72E", AppGlyph.Unlock => "\uE785",
            AppGlyph.Plus => "\uE710", AppGlyph.Folder => "\uE8B7", AppGlyph.FolderFilled => "\uE838",
            AppGlyph.Upload => "\uE898", AppGlyph.Refresh => "\uE72C", AppGlyph.Eye => "\uED1A",
            AppGlyph.EyeOpen => "\uE890", AppGlyph.Shield => "\uEA18", AppGlyph.Info => "\uE946",
            AppGlyph.Warning => "\uE7BA", AppGlyph.ChevronRight => "\uE76C", AppGlyph.Fingerprint => "\uE928", _ => ""
        };
        if (value.Length == 0) return;
        using var font = new Font(IconFamily, bounds.Height * .88f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(value, font, brush, bounds, format);
    }
    public static void AppMark(Graphics g, RectangleF r)
    {
        FillRound(g, r, r.Width * .22f, Blue);
        Glyph(g, AppGlyph.Lock, new RectangleF(r.X + r.Width * .18f, r.Y + r.Height * .18f, r.Width * .64f, r.Height * .64f), OnAccent);
    }
}

internal sealed class AppCanvas : Panel
{
    public AppCanvas() { DoubleBuffered = true; BackColor = Design.Background; AutoScroll = true; }
}

internal sealed class BrandIcon : Control
{
    public BrandIcon() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; TabStop = false; AccessibleRole = AccessibleRole.Graphic; AccessibleName = "Folderlock"; }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; Design.AppMark(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2)); }
}

internal class GlassPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    public GlassPanel() { DoubleBuffered = true; SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true); BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Design.FillRound(e.Graphics, new RectangleF(.5f, .5f, Width - 1, Height - 1), 8 * ScaleFactor, Design.Surface, Design.Edge);
        base.OnPaint(e);
    }
}

internal sealed class ProtectionPanel : GlassPanel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color StateColor { get; set; } = Design.Blue;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal AppGlyph StateGlyph { get; set; } = AppGlyph.Shield;
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); float s = ScaleFactor;
        Design.FillRound(e.Graphics, new RectangleF(24 * s, 22 * s, 40 * s, 40 * s), 8 * s,
            Design.HighContrast ? Design.Surface : Design.Blend(Design.Surface, StateColor, .10f));
        Design.Glyph(e.Graphics, StateGlyph, new RectangleF(32 * s, 30 * s, 24 * s, 24 * s), StateColor);
        using var line = new Pen(Design.Edge);
        e.Graphics.DrawLine(line, 24 * s, 88 * s, Width - 24 * s, 88 * s);
    }
}

internal sealed class AccentLabel : Label
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color AccentColor { get; set; } = Design.Amber;
    protected override void OnPaint(PaintEventArgs e)
    {
        int split = Text.IndexOf(" / ", StringComparison.Ordinal);
        if (split < 0) { base.OnPaint(e); return; }
        string first = Text[..(split + 3)], second = Text[(split + 3)..];
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        int width = TextRenderer.MeasureText(e.Graphics, first, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(e.Graphics, first, Font, ClientRectangle, ForeColor, flags);
        if (width < Width) TextRenderer.DrawText(e.Graphics, second, Font, new Rectangle(width, 0, Width - width, Height), AccentColor, flags);
    }
}

internal sealed class DesignButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] internal AppGlyph Glyph { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] internal bool Primary { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] internal bool ActionTile { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] internal bool IconOnly { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] internal float ScaleFactor { get; set; } = 1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] internal string Description { get; set; } = "";
    private bool hover, pressed;
    public DesignButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; UseVisualStyleBackColor = false; BackColor = Design.Control; Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { hover = pressed = false; base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { pressed = false; base.OnLostFocus(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { pressed = true; Invalidate(); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { pressed = false; Invalidate(); base.OnKeyUp(e); }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using var outline = Design.Round(new RectangleF(0, 0, Width, Height), (ActionTile ? 8 : 4) * ScaleFactor);
        var previous = Region; Region = new Region(outline); previous?.Dispose();
    }
    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(IconOnly ? Design.Input : Design.Control);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float s = ScaleFactor;
        bool accented = Primary && Enabled;
        Color fill = IconOnly ? Design.Input : accented ? Design.Blue : ActionTile ? Design.Surface : Design.Control;
        if (Enabled && (hover || pressed)) fill = Design.Blend(fill, Design.Ink, pressed ? .10f : .05f);
        Design.FillRound(g, new RectangleF(.5f, .5f, Width - 1, Height - 1), (ActionTile ? 8 : 4) * s, fill,
            IconOnly || accented ? null : Design.Edge);
        Color text = !Enabled ? Design.Disabled : accented ? Design.OnAccent : Design.Ink;
        if (IconOnly) Design.Glyph(g, Glyph, new RectangleF((Width - 18 * s) / 2, (Height - 18 * s) / 2, 18 * s, 18 * s), text);
        else if (ActionTile)
        {
            Design.Glyph(g, Glyph, new RectangleF(18 * s, (Height - 24 * s) / 2, 24 * s, 24 * s), Enabled ? Design.Blue : Design.Disabled);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(new RectangleF(56 * s, 15 * s, Width - 90 * s, 24 * s)), text,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using var small = Design.Font(12 * s);
            TextRenderer.DrawText(g, Description, small, Rectangle.Round(new RectangleF(56 * s, 38 * s, Width - 90 * s, Height - 42 * s)), Enabled ? Design.Muted : Design.Disabled,
                TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            Design.Glyph(g, AppGlyph.ChevronRight, new RectangleF(Width - 28 * s, (Height - 12 * s) / 2, 12 * s, 12 * s), Enabled ? Design.Muted : Design.Disabled);
        }
        else
        {
            float icon = Glyph == AppGlyph.None ? 0 : 18 * s, gap = icon > 0 ? 8 * s : 0;
            int measured = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
            float left = Math.Max(12 * s, (Width - measured - icon - gap) / 2);
            if (icon > 0) Design.Glyph(g, Glyph, new RectangleF(left, (Height - icon) / 2, icon, icon), text);
            float start = left + icon + gap;
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(new RectangleF(start, 0, Width - start - 10 * s, Height)), text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(accented ? Design.OnAccent : Design.Ink, 2 * s);
            using var shape = Design.Round(new RectangleF(3 * s, 3 * s, Width - 6 * s, Height - 6 * s), 3 * s); g.DrawPath(focus, shape);
        }
    }
}

internal sealed class PasswordPanel : GlassPanel
{
    public TextBox Editor { get; }
    private readonly DesignButton reveal = new() { Glyph = AppGlyph.Eye, IconOnly = true, AccessibleName = "Show password", TabIndex = 1 };
    public PasswordPanel(TextBox editor)
    {
        Editor = editor; Controls.Add(editor); Controls.Add(reveal);
        editor.BorderStyle = BorderStyle.None; editor.BackColor = Design.Input; editor.ForeColor = Design.Ink;
        reveal.Click += (_, _) => { SetMasked(!editor.UseSystemPasswordChar); editor.Focus(); };
        editor.EnabledChanged += (_, _) => { reveal.Enabled = editor.Enabled; if (!editor.Enabled) SetMasked(true); Invalidate(); };
        editor.GotFocus += (_, _) => Invalidate(); editor.LostFocus += (_, _) => Invalidate();
        Leave += (_, _) => SetMasked(true);
        reveal.GotFocus += (_, _) => Invalidate(); reveal.LostFocus += (_, _) => Invalidate();
    }
    private void SetMasked(bool masked)
    {
        Editor.UseSystemPasswordChar = masked; reveal.AccessibleName = masked ? "Show password" : "Hide password";
        reveal.Glyph = masked ? AppGlyph.Eye : AppGlyph.EyeOpen; reveal.Invalidate(); Invalidate();
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); float s = ScaleFactor;
        reveal.ScaleFactor = s; reveal.SetBounds(Width - (int)(36 * s), (int)(4 * s), (int)(32 * s), Math.Max(1, Height - (int)(8 * s)));
        Editor.SetBounds((int)(38 * s), (Height - Editor.PreferredHeight) / 2, Math.Max(24, Width - (int)(80 * s)), Editor.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float s = ScaleFactor;
        Design.FillRound(g, new RectangleF(.5f, .5f, Width - 1, Height - 1), 4 * s, Design.Input, Design.Edge);
        Design.Glyph(g, AppGlyph.Lock, new RectangleF(12 * s, (Height - 16 * s) / 2, 16 * s, 16 * s), Editor.Enabled ? Design.Muted : Design.Disabled);
        using var underline = new Pen(ContainsFocus ? Design.Blue : Editor.Enabled ? Design.Muted : Design.Edge, ContainsFocus ? 2 * s : 1);
        g.DrawLine(underline, 4 * s, Height - s, Width - 4 * s, Height - s);
    }
}

internal sealed class InformationCard : GlassPanel
{
    private readonly Label heading = new(), body = new(), note = new();
    public InformationCard()
    {
        TabStop = false;
        foreach (var label in new[] { heading, body, note }) { label.BackColor = Color.Transparent; label.UseMnemonic = false; Controls.Add(label); }
    }
    protected override void OnTextChanged(EventArgs e)
    {
        string[] parts = Text.Split(new[] { "\n\n" }, StringSplitOptions.None);
        heading.Text = parts.Length > 0 ? parts[0] : "";
        body.Text = parts.Length > 1 ? parts[1] : "";
        note.Text = parts.Length > 2 ? string.Join("\n\n", parts, 2, parts.Length - 2) : "";
        AccessibleDescription = Text; PerformLayout(); base.OnTextChanged(e);
    }
    private void ApplyFonts()
    {
        foreach (var label in new[] { heading, body, note })
        {
            float size = (label == heading ? 12 : 14) * ScaleFactor;
            if (label.Font.Unit == GraphicsUnit.Pixel && Math.Abs(label.Font.Size - size) < .1 && label.Font.Bold == (label == heading)) continue;
            var old = label.Font; bool owned = label.Tag is Font;
            label.Font = Design.Font(size, label == heading); label.Tag = label.Font; if (owned) old.Dispose();
        }
        heading.ForeColor = Design.Ink; body.ForeColor = note.ForeColor = Design.Muted;
    }
    private static int Measure(Label label, int width) => string.IsNullOrEmpty(label.Text) ? 0
        : label.GetPreferredSize(new Size(Math.Max(1, width), 0)).Height;
    public override Size GetPreferredSize(Size proposedSize)
    {
        ApplyFonts(); int width = Math.Max(1, proposedSize.Width - (int)(80 * ScaleFactor));
        return new Size(proposedSize.Width, (int)(56 * ScaleFactor) + Measure(heading, width) + Measure(body, width) + Measure(note, width));
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); if (heading == null) return; ApplyFonts();
        int x = (int)(56 * ScaleFactor), y = (int)(20 * ScaleFactor), width = Math.Max(1, Width - x - (int)(24 * ScaleFactor));
        foreach (var label in new[] { heading, body, note })
        {
            int height = Measure(label, width); label.SetBounds(x, y, width, height); y += height + (int)(8 * ScaleFactor);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); Design.Glyph(e.Graphics, AppGlyph.Info, new RectangleF(20 * ScaleFactor, 20 * ScaleFactor, 20 * ScaleFactor, 20 * ScaleFactor), Design.Blue);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var label in new[] { heading, body, note }) if (label.Tag is Font owned) { label.Tag = null; owned.Dispose(); }
        base.Dispose(disposing);
    }
}
