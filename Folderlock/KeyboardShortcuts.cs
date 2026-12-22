using System;
using System.Drawing;
using System.Windows.Forms;

namespace Folderlock;

internal enum KeyboardAction { None, Protect, Create, Select, Password, Open, Import, Lock, Hello, Help }

internal static class KeyboardShortcuts
{
    internal static KeyboardAction Resolve(Keys keys) => keys switch
    {
        Keys.Control | Keys.Shift | Keys.O => KeyboardAction.Protect,
        Keys.Control | Keys.N => KeyboardAction.Create,
        Keys.Control | Keys.O => KeyboardAction.Select,
        Keys.Control | Keys.Shift | Keys.U => KeyboardAction.Password,
        Keys.Control | Keys.E => KeyboardAction.Open,
        Keys.Control | Keys.I => KeyboardAction.Import,
        Keys.Control | Keys.Shift | Keys.L => KeyboardAction.Lock,
        Keys.Control | Keys.Shift | Keys.H => KeyboardAction.Hello,
        Keys.F1 => KeyboardAction.Help,
        _ => KeyboardAction.None
    };

    // Reuse the real controls, including their availability checks and click handlers.
    // Never register a system-wide hotkey or act through another/modal window.
    internal static bool Process(Form owner, Keys keys, bool blocked, Func<KeyboardAction, Control?> target)
    {
        KeyboardAction action = Resolve(keys);
        if (action == KeyboardAction.None) return false;
        if (blocked || !owner.Enabled || Form.ActiveForm is Form active && active != owner) return true;
        if (action == KeyboardAction.Help)
        {
            ShowReference(owner);
            return true;
        }
        Control? control = target(action);
        if (control is { Enabled: true, Visible: true })
        {
            if (control is Button button) button.PerformClick();
            else control.Focus();
        }
        // Consume unavailable app shortcuts, without falling through to another action.
        return true;
    }

    internal static void ShowReference(Form owner)
    {
        using var help = new KeyboardShortcutsDialog(owner is QuickVaultDialog);
        help.ShowDialog(owner);
    }
}

internal sealed class KeyboardShortcutsDialog : Form
{
    internal KeyboardShortcutsDialog(bool compact)
    {
        Text = "Keyboard shortcuts";
        Font = Design.Font(14); BackColor = Design.Background; ForeColor = Design.Ink;
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(590, 570); MinimumSize = new Size(430, 360);
        StartPosition = FormStartPosition.CenterParent; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
        var close = new DesignButton { Text = "Close", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 112 };
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(20, 8, 20, 16) };
        footer.Controls.Add(close); Controls.Add(footer);
        var content = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(24, 16, 24, 12) };
        Controls.Add(content); content.BringToFront();
        void TextLine(string text, bool bold = false)
        {
            content.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(520, 0),
                Margin = new Padding(0, 0, 0, 12), Font = bold ? Design.Font(18, true) : Font });
        }
        TextLine("Keyboard shortcuts", true);
        TextLine(compact ? "These shortcuts work in this Explorer window. Return to the dashboard for folder selection and import."
            : "These shortcuts work while Folden is focused. Disabled actions stay unavailable.");
        var list = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 12) };
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        void Row(string keys, string action)
        {
            int row = list.RowCount++;
            list.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            list.Controls.Add(new Label { Text = keys, AutoSize = true, Margin = new Padding(0, 0, 12, 12) }, 0, row);
            list.Controls.Add(new Label { Text = action, AutoSize = true, MaximumSize = new Size(320, 0), Margin = new Padding(0, 0, 0, 12) }, 1, row);
        }
        if (!compact)
        {
            Row("Ctrl+Shift+O", "Lock existing folder / restart protection");
            Row("Ctrl+N", "Create vault");
            Row("Ctrl+O", "Open vault");
            Row("Ctrl+I", "Import folder into an open separate vault");
        }
        Row("Ctrl+Shift+U", "Focus password; type it, then press Enter");
        Row("Enter", compact ? "Unlock and open (when available)" : "Unlock from the password field");
        Row("Ctrl+Shift+H", "Unlock with configured Windows Hello");
        Row("Ctrl+E", "Open files");
        Row("Ctrl+Shift+L", compact ? "Lock again (with the usual confirmation)" : "Lock folder / lock vault");
        Row("F1", "Show this reference");
        content.Controls.Add(list);
        TextLine("On HP keyboards, F1 may need Fn+F1, depending on your function-key setting. Ctrl shortcuts do not need Fn.");
        TextLine("Tab / Shift+Tab moves between controls. These shortcuts do not work in other apps or while a dialog or operation is in progress.");
        AcceptButton = CancelButton = close;
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Design.ApplyTitleBar(this); }
}
