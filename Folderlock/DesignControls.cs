using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Folderlock;

internal enum AppGlyph { None, FolderLock, Plus, Folder, FolderFilled, Upload, Lock, Fingerprint, Smile, Refresh, Eye, EyeOpen, Shield }

internal static class Design
{
    public const float CanvasWidth = 1506;
    public const float CanvasHeight = 790;
    public static readonly Color Ink = Color.FromArgb(245, 247, 255);
    public static readonly Color Muted = Color.FromArgb(174, 190, 232);
    public static readonly Color Blue = Color.FromArgb(77, 157, 255);
    public static readonly Color Amber = Color.FromArgb(255, 190, 62);
    public static void ApplyTitleBar(Form form)
    {
        int dark = 1, caption = ColorTranslator.ToWin32(Color.FromArgb(14, 18, 34)), text = ColorTranslator.ToWin32(Ink);
        DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));
    }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    public static Font Font(float size, bool bold = false) => new("Segoe UI", Math.Max(8, size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static void FillRound(Graphics g, RectangleF r, float radius, Color a, Color b, float angle = 70, Color? border = null)
    {
        using var p = Round(r, radius); using var brush = new LinearGradientBrush(r, a, b, angle);
        g.FillPath(brush, p);
        if (border.HasValue) { using var pen = new Pen(border.Value, 1.2f); g.DrawPath(pen, p); }
    }
    public static void Text(Graphics g, string text, RectangleF r, float size, Color color, bool bold = false, bool wrap = false)
    {
        using var font = Font(size, bold); using var brush = new SolidBrush(color);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = wrap ? 0 : StringFormatFlags.NoWrap };
        g.DrawString(text, font, brush, r, format);
    }
    public static void Glyph(Graphics g, AppGlyph icon, RectangleF r, Color color, float width = 1.9f)
    {
        var saved = g.Save(); g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 32, r.Height / 32);
        using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color);
        switch (icon)
        {
            case AppGlyph.Plus:
                g.DrawLine(pen, 16, 3, 16, 29); g.DrawLine(pen, 3, 16, 29, 16); break;
            case AppGlyph.Folder:
            case AppGlyph.FolderLock:
            case AppGlyph.FolderFilled:
                using (var folder = new GraphicsPath())
                {
                    folder.AddLines(new[] { new PointF(3, 8), new PointF(11, 8), new PointF(15, 12), new PointF(27, 12) });
                    folder.AddArc(25, 12, 5, 5, 270, 90); folder.AddLine(30, 15, 28, 27); folder.AddLine(28, 27, 4, 27);
                    folder.AddArc(2, 23, 4, 4, 90, 90); folder.CloseFigure();
                    if (icon == AppGlyph.FolderFilled)
                    {
                        using var back = new LinearGradientBrush(new RectangleF(2, 5, 28, 23), Color.FromArgb(95, 205, 255), Color.FromArgb(58, 104, 255), 70);
                        g.FillPath(back, folder);
                        FillRound(g, new RectangleF(4, 14, 27, 14), 3, Color.FromArgb(57, 154, 255), Color.FromArgb(48, 88, 244));
                    }
                    else
                    {
                        g.DrawPath(pen, folder);
                        if (icon == AppGlyph.Folder) g.DrawLines(pen, new[] { new PointF(3, 11), new PointF(3, 4), new PointF(12, 4), new PointF(17, 8), new PointF(27, 8), new PointF(29, 12) });
                        else Glyph(g, AppGlyph.Lock, new RectangleF(12, 14, 11, 11), color, 3);
                    }
                }
                break;
            case AppGlyph.Lock:
                using (var shackle = new GraphicsPath()) { shackle.AddArc(9, 2, 14, 17, 180, 180); shackle.AddLine(23, 10, 23, 15); g.DrawPath(pen, shackle); }
                g.DrawLine(pen, 9, 10, 9, 15);
                FillRound(g, new RectangleF(5, 13, 22, 17), 3, color, Color.FromArgb(205, color));
                using (var hole = new SolidBrush(Color.FromArgb(16, 27, 62))) { g.FillEllipse(hole, 13.5f, 18, 5, 5); g.FillRectangle(hole, 15, 21, 2, 5); }
                break;
            case AppGlyph.Upload:
                g.DrawLines(pen, new[] { new PointF(4, 19), new PointF(4, 28), new PointF(28, 28), new PointF(28, 19) });
                g.DrawLine(pen, 16, 4, 16, 22); g.DrawLines(pen, new[] { new PointF(9, 11), new PointF(16, 4), new PointF(23, 11) }); break;
            case AppGlyph.Refresh:
                g.DrawArc(pen, 4, 4, 24, 24, 30, 293); g.DrawLines(pen, new[] { new PointF(27, 3), new PointF(27, 12), new PointF(18, 12) }); break;
            case AppGlyph.Smile:
                g.DrawEllipse(pen, 3, 3, 26, 26); g.FillEllipse(fill, 9, 10, 3, 4); g.FillEllipse(fill, 20, 10, 3, 4); g.DrawArc(pen, 9, 11, 14, 13, 25, 130); break;
            case AppGlyph.Shield:
                using (var shield = ShieldPath()) { g.DrawPath(pen, shield); }
                g.DrawLines(pen, new[] { new PointF(10, 16), new PointF(14, 20), new PointF(22, 11) }); break;
            case AppGlyph.Eye:
            case AppGlyph.EyeOpen:
                g.DrawArc(pen, 2, 8, 28, 17, 195, 150); g.DrawArc(pen, 2, 6, 28, 17, 15, 150);
                g.DrawEllipse(pen, 12, 11, 8, 8);
                if (icon == AppGlyph.Eye) g.DrawLine(pen, 4, 3, 29, 29);
                break;
            case AppGlyph.Fingerprint:
                g.DrawArc(pen, 3, 3, 26, 21, 190, 160); g.DrawArc(pen, 6, 7, 20, 18, 190, 160);
                g.DrawArc(pen, 10, 11, 12, 13, 180, 180);
                g.DrawBezier(pen, 16, 15, 16, 23, 14, 26, 10, 29);
                g.DrawBezier(pen, 11, 17, 11, 22, 10, 24, 6, 27);
                g.DrawBezier(pen, 6, 17, 6, 21, 5, 23, 3, 24);
                g.DrawBezier(pen, 21, 17, 21, 24, 19, 28, 17, 30);
                g.DrawBezier(pen, 26, 15, 27, 22, 26, 26, 24, 29); break;
        }
        g.Restore(saved);
    }
    public static GraphicsPath ShieldPath()
    {
        var p = new GraphicsPath(); p.AddBezier(16, 2, 20, 5, 24, 7, 28, 8); p.AddLine(28, 8, 28, 16);
        p.AddBezier(28, 16, 28, 23, 22, 28, 16, 31); p.AddBezier(16, 31, 10, 28, 4, 23, 4, 16);
        p.AddLine(4, 16, 4, 8); p.AddBezier(4, 8, 8, 7, 12, 5, 16, 2); p.CloseFigure(); return p;
    }
    public static void AppMark(Graphics g, RectangleF r)
    {
        FillRound(g, r, r.Width * .23f, Color.FromArgb(52, 181, 255), Color.FromArgb(84, 54, 247), 65, Color.FromArgb(110, 145, 255));
        Glyph(g, AppGlyph.Lock, new RectangleF(r.X + r.Width * .24f, r.Y + r.Height * .20f, r.Width * .52f, r.Height * .61f), Color.White, 3.2f);
    }
    public static void FolderArt(Graphics g, RectangleF r)
    {
        var save = g.Save(); g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 180, r.Height / 160);
        using (var shadow = new SolidBrush(Color.FromArgb(32, 0, 0, 0))) g.FillEllipse(shadow, 17, 132, 150, 20);
        var rotated = g.Save(); g.RotateTransform(-9);
        FillRound(g, new RectangleF(4, 48, 114, 83), 10, Color.FromArgb(57, 142, 248), Color.FromArgb(64, 50, 193)); g.Restore(rotated);
        using (var p = new GraphicsPath())
        {
            p.AddLines(new[] { new PointF(21, 30), new PointF(21, 14), new PointF(53, 14), new PointF(67, 29), new PointF(112, 29), new PointF(129, 42), new PointF(129, 127), new PointF(21, 136) }); p.CloseFigure();
            using var fill = new LinearGradientBrush(new RectangleF(21, 14, 110, 122), Color.FromArgb(105, 203, 255), Color.FromArgb(49, 90, 238), 75); g.FillPath(fill, p);
        }
        FillRound(g, new RectangleF(25, 37, 112, 100), 10, Color.FromArgb(100, 183, 255), Color.FromArgb(46, 57, 235), 65, Color.FromArgb(107, 177, 255));
        var shieldState = g.Save(); g.TranslateTransform(91, 55); g.ScaleTransform(2.5f, 2.8f);
        using (var shield = ShieldPath())
        {
            using var fill = new LinearGradientBrush(new Rectangle(3, 2, 26, 30), Color.FromArgb(79, 226, 224), Color.FromArgb(87, 166, 255), 65); g.FillPath(fill, shield);
            using var edge = new Pen(Color.FromArgb(123, 213, 255), .7f); g.DrawPath(edge, shield);
        }
        using (var tick = new Pen(Color.FromArgb(24, 171, 151), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(tick, new[] { new PointF(10, 17), new PointF(15, 21), new PointF(23, 12) });
        g.Restore(shieldState);
        using (var spark = new Pen(Color.FromArgb(24, 209, 169), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawLine(spark, 139, 17, 153, 4); g.DrawLine(spark, 125, 8, 129, -9); g.DrawLine(spark, 150, 30, 166, 30); }
        g.Restore(save);
    }
}

internal sealed class AppCanvas : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float OffsetX { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float OffsetY { get; set; }
    public AppCanvas() { DoubleBuffered = true; BackColor = Color.FromArgb(9, 13, 26); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(8, 12, 23), Color.FromArgb(15, 21, 43), 30)) g.FillRectangle(bg, ClientRectangle);
        var save = g.Save(); g.TranslateTransform(OffsetX, OffsetY); g.ScaleTransform(ScaleFactor, ScaleFactor);
        var artwork = g.Save(); g.TranslateTransform(334, 0); g.ScaleTransform(.78f, .78f);
        using (var sweep = new GraphicsPath())
        {
            sweep.AddLine(994, 0, 1506, 0); sweep.AddLine(1506, 0, 1506, 188); sweep.AddBezier(1506, 188, 1348, 296, 1200, 290, 838, 274); sweep.CloseFigure();
            using var fill = new LinearGradientBrush(new Rectangle(840, 0, 666, 285), Color.FromArgb(31, 41, 121), Color.FromArgb(10, 15, 31), 55); g.FillPath(fill, sweep);
        }
        g.Restore(artwork);
        artwork = g.Save(); g.TranslateTransform(365, -5); g.ScaleTransform(.72f, .72f);
        DrawHero(g);
        g.Restore(artwork);
        Design.AppMark(g, new RectangleF(96, 36, 74, 74));
        Design.Text(g, "Folderlock", new RectangleF(200, 30, 700, 57), 44, Design.Ink, true);
        Design.Text(g, "Keep your files private and secure.", new RectangleF(200, 84, 700, 34), 21, Design.Muted);
        g.Restore(save); base.OnPaint(e);
    }
    private static void DrawHero(Graphics g)
    {
        var s = g.Save(); g.TranslateTransform(1257, 127); g.RotateTransform(-26);
        using (var orbit = new Pen(Color.FromArgb(70, 80, 235), 3)) g.DrawEllipse(orbit, -200, -64, 400, 128);
        using (var orbit = new Pen(Color.FromArgb(29, 38, 107), 2)) g.DrawEllipse(orbit, -103, -40, 206, 80);
        g.Restore(s);
        s = g.Save(); g.TranslateTransform(1174, 30); g.ScaleTransform(5.2f, 5.8f);
        using (var shield = Design.ShieldPath())
        {
            using var fill = new LinearGradientBrush(new Rectangle(4, 2, 24, 30), Color.FromArgb(45, 78, 157), Color.FromArgb(16, 25, 74), 60); g.FillPath(fill, shield);
            using var edge = new Pen(Color.FromArgb(111, 139, 223), .85f); g.DrawPath(edge, shield);
        }
        g.Restore(s);
        Design.Glyph(g, AppGlyph.Lock, new RectangleF(1226, 84, 66, 77), Color.FromArgb(142, 177, 255), 3);
        s = g.Save(); g.TranslateTransform(1257, 127); g.RotateTransform(-26);
        using (var orbit = new Pen(Color.FromArgb(103, 104, 255), 4)) g.DrawArc(orbit, -200, -64, 400, 128, 5, 167);
        g.Restore(s);
        using var dot = new SolidBrush(Color.FromArgb(83, 128, 255)); g.FillEllipse(dot, 1132, 96, 8, 8); g.FillEllipse(dot, 1411, 139, 10, 10);
        using var violet = new SolidBrush(Color.FromArgb(112, 95, 255)); g.FillEllipse(violet, 1368, 189, 7, 7);
    }
}

internal class GlassPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    public GlassPanel() { DoubleBuffered = true; SetStyle(ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Design.FillRound(e.Graphics, new RectangleF(.7f, .7f, Width - 1.4f, Height - 1.4f), 18 * ScaleFactor, Color.FromArgb(28, 38, 62), Color.FromArgb(20, 26, 48), 15, Color.FromArgb(65, 82, 127));
        base.OnPaint(e);
    }
}

internal sealed class ProtectionPanel : GlassPanel
{
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); var g = e.Graphics; var save = g.Save(); g.ScaleTransform(ScaleFactor, ScaleFactor);
        using (var circle = new LinearGradientBrush(new Rectangle(28, 26, 48, 48), Color.FromArgb(99, 211, 177), Color.FromArgb(50, 159, 151), 60)) g.FillEllipse(circle, 28, 26, 48, 48);
        Design.Glyph(g, AppGlyph.Shield, new RectangleF(40, 37, 25, 28), Color.White, 3);
        Design.Glyph(g, AppGlyph.Folder, new RectangleF(100, 63, 21, 21), Design.Muted);
        using var line = new Pen(Color.FromArgb(51, 65, 97)); g.DrawLine(line, 28, 103, 1286, 103);
        Design.Text(g, "P A S S W O R D  /  F O L D E R  P I N", new RectangleF(28, 121, 900, 25), 14, Design.Muted, true);
        g.Restore(save);
    }
}

internal sealed class AccentLabel : Label
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color AccentColor { get; set; } = Design.Amber;
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        int split = Text.IndexOf(" / ", StringComparison.Ordinal);
        if (split < 0) { base.OnPaint(e); return; }
        string first = Text[..(split + 3)], second = Text[(split + 3)..];
        var size = TextRenderer.MeasureText(e.Graphics, first, Font, Size.Empty, TextFormatFlags.NoPadding);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, first, Font, ClientRectangle, ForeColor, flags);
        if (size.Width < Width)
            TextRenderer.DrawText(e.Graphics, second, Font, new Rectangle(size.Width, 0, Width - size.Width, Height), AccentColor, flags);
    }
}

internal sealed class DesignButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal AppGlyph Glyph { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color GlyphColor { get; set; } = Design.Muted;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Primary { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool ActionTile { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool IconOnly { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    private bool hover, pressed;
    public DesignButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; UseVisualStyleBackColor = false;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { hover = pressed = false; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { pressed = false; base.OnLostFocus(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { pressed = true; Invalidate(); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { pressed = false; Invalidate(); base.OnKeyUp(e); }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2 || IconOnly) return;
        using var outline = Design.Round(new RectangleF(0, 0, Width, Height), (ActionTile ? 15 : 22) * ScaleFactor);
        var oldRegion = Region; Region = new Region(outline); oldRegion?.Dispose();
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Native buttons need a rounded window region as well as rounded drawing.
        // Avoid ButtonBase's themed background, which paints rectangular black corners.
        e.Graphics.Clear(Color.FromArgb(16, 21, 38));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float s = ScaleFactor;
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        if (!IconOnly)
        {
            Color a = Primary ? Color.FromArgb(45, 154, 255) : Color.FromArgb(24, 32, 53);
            Color b = Primary ? Color.FromArgb(43, 62, 250) : Color.FromArgb(24, 29, 52);
            if (!Enabled) { a = Color.FromArgb(23, 30, 48); b = Color.FromArgb(20, 26, 44); }
            if (hover && Enabled) { a = ControlPaint.Light(a, .13f); b = ControlPaint.Light(b, .10f); }
            if (pressed && Enabled) { a = ControlPaint.Dark(a, .12f); b = ControlPaint.Dark(b, .12f); }
            Color edge = !Enabled ? Color.FromArgb(44, 55, 82) : hover || Focused ? Color.FromArgb(91, 123, 189) : Primary ? Color.FromArgb(88, 153, 255) : Color.FromArgb(61, 76, 121);
            Design.FillRound(g, r, (ActionTile ? 15 : 22) * s, a, b, 65, edge);
        }
        else if (Enabled && (hover || pressed))
            Design.FillRound(g, r, 8 * s, Color.FromArgb(29, 39, 64), Color.FromArgb(29, 39, 64));
        float iconSize = (ActionTile ? 28 : 23) * s;
        float left = (ActionTile ? 24 : Primary ? 26 : 23) * s;
        if (IconOnly) { iconSize = 22 * s; left = (Width - iconSize) / 2; }
        Color foreground = Enabled ? Design.Ink : Color.FromArgb(128, 143, 176);
        Color iconColor = !Enabled ? Color.FromArgb(100, 119, 155) : Primary ? Color.White : GlyphColor;
        if (!Enabled && Glyph == AppGlyph.FolderFilled)
            Design.Glyph(g, AppGlyph.Folder, new RectangleF(left, (Height - iconSize) / 2, iconSize, iconSize), iconColor, 2);
        else
        Design.Glyph(g, Glyph, new RectangleF(left, (Height - iconSize) / 2, iconSize, iconSize), iconColor, ActionTile ? 2.5f : 2);
        if (!IconOnly)
        {
            float tx = Glyph == AppGlyph.None ? 12 * s : left + iconSize + (ActionTile ? 20 : 12) * s;
            Rectangle textBounds = Rectangle.Round(new RectangleF(tx, 0, Width - tx - (ActionTile ? 38 : 13) * s, Height));
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (Glyph == AppGlyph.None) flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g, Text, Font, textBounds, foreground, flags);
            if (ActionTile)
            {
                using var p = new Pen(Enabled ? Design.Muted : Color.FromArgb(98, 114, 148), 2.3f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                float x = Width - 28 * s, y = Height / 2;
                g.DrawLines(p, new[] { new PointF(x - 3 * s, y - 6 * s), new PointF(x + 3 * s, y), new PointF(x - 3 * s, y + 6 * s) });
            }
        }
        if (Focused && ShowFocusCues) { using var focus = new Pen(Design.Blue, 1.4f) { DashStyle = DashStyle.Dot }; using var path = Design.Round(new RectangleF(5, 5, Width - 10, Height - 10), 14 * s); g.DrawPath(focus, path); }
    }
}

internal sealed class PasswordPanel : GlassPanel
{
    public TextBox Editor { get; }
    private readonly DesignButton reveal = new() { Glyph = AppGlyph.Eye, IconOnly = true, AccessibleName = "Show password" };
    public PasswordPanel(TextBox editor)
    {
        Editor = editor; Controls.Add(editor); Controls.Add(reveal);
        editor.BorderStyle = BorderStyle.None; editor.BackColor = Color.FromArgb(16, 21, 38); editor.ForeColor = Design.Ink;
        reveal.TabIndex = 1;
        reveal.Click += (_, _) => { SetMasked(!editor.UseSystemPasswordChar); editor.Focus(); };
        editor.EnabledChanged += (_, _) => { reveal.Enabled = editor.Enabled; if (!editor.Enabled) SetMasked(true); Invalidate(); };
        editor.GotFocus += (_, _) => Invalidate();
        editor.LostFocus += (_, _) => Invalidate();
        Leave += (_, _) => SetMasked(true);
        reveal.GotFocus += (_, _) => Invalidate();
        reveal.LostFocus += (_, _) => Invalidate();
    }
    private void SetMasked(bool masked)
    {
        Editor.UseSystemPasswordChar = masked;
        reveal.AccessibleName = masked ? "Show password" : "Hide password";
        reveal.Glyph = masked ? AppGlyph.Eye : AppGlyph.EyeOpen;
        reveal.Invalidate(); Invalidate();
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e); float s = ScaleFactor;
        reveal.ScaleFactor = s; reveal.SetBounds(Width - (int)(48 * s), (int)(6 * s), (int)(40 * s), Math.Max(1, Height - (int)(12 * s)));
        Editor.SetBounds((int)(58 * s), (Height - Editor.PreferredHeight) / 2, Math.Max(30, Width - (int)(112 * s)), Editor.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        Design.FillRound(g, new RectangleF(.7f, .7f, Width - 1.4f, Height - 1.4f), 13 * ScaleFactor, Color.FromArgb(16, 21, 38), Color.FromArgb(16, 21, 38), 0, ContainsFocus ? Design.Blue : Editor.Enabled ? Color.FromArgb(75, 91, 138) : Color.FromArgb(44, 55, 82));
        Design.Glyph(g, AppGlyph.Lock, new RectangleF(20 * ScaleFactor, (Height - 22 * ScaleFactor) / 2, 22 * ScaleFactor, 22 * ScaleFactor), Color.FromArgb(156, 175, 225));
    }
}

internal sealed class InformationCard : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float ScaleFactor { get; set; } = 1;
    public InformationCard() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true); BackColor = Color.Transparent; }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleDescription = Text; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; var save = g.Save(); g.ScaleTransform(ScaleFactor, ScaleFactor);
        Design.FillRound(g, new RectangleF(1, 1, 1312, 174), 18, Color.FromArgb(20, 28, 50), Color.FromArgb(28, 37, 67), 15, Color.FromArgb(73, 95, 160));
        using (var clipped = Design.Round(new RectangleF(1, 1, 1312, 174), 18))
        {
            var clipState = g.Save(); g.SetClip(clipped);
            using var blue = new LinearGradientBrush(new Rectangle(0, 0, 195, 176), Color.FromArgb(36, 82, 177), Color.FromArgb(18, 23, 48), 48); g.FillEllipse(blue, -90, -25, 195, 210);
            using var purple = new SolidBrush(Color.FromArgb(52, 42, 127)); g.FillEllipse(purple, -95, 125, 165, 138); g.Restore(clipState);
        }
        Design.FolderArt(g, new RectangleF(40, 42, 118, 105));
        using (var line = new Pen(Color.FromArgb(106, 121, 168), 1.2f)) g.DrawLine(line, 195, 22, 195, 154);
        string[] parts = Text.Split(new[] { "\n\n" }, StringSplitOptions.None);
        Design.Text(g, parts.Length > 0 ? parts[0] : "", new RectangleF(230, 24, 1048, 25), 16, Design.Blue, true);
        string main = parts.Length > 1 ? parts[1] : "";
        string note = parts.Length > 2 ? string.Join("\n\n", parts, 2, parts.Length - 2) : "";
        float bodySize = main.Length > 330 ? 16 : 18;
        Design.Text(g, main, new RectangleF(230, 54, 1048, 62), bodySize, Design.Muted, wrap: true);
        using (var info = new LinearGradientBrush(new Rectangle(230, 121, 22, 22), Color.FromArgb(49, 144, 255), Color.FromArgb(83, 56, 232), 60)) g.FillEllipse(info, 230, 121, 22, 22);
        Design.Glyph(g, AppGlyph.Lock, new RectangleF(236, 126, 10, 13), Color.FromArgb(16, 29, 91), 2);
        Design.Text(g, note, new RectangleF(266, 119, 1012, 49), 17, Design.Muted, wrap: true);
        g.Restore(save);
    }
}
