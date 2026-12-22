using System.Windows.Forms;

namespace Folderlock;

public sealed partial class MainWindow
{
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        KeyboardShortcuts.Process(this, keyData, busy || closing, action => action switch
        {
            KeyboardAction.Protect => protect,
            KeyboardAction.Create => create,
            KeyboardAction.Select => select,
            KeyboardAction.Password => password,
            KeyboardAction.Open => open,
            KeyboardAction.Import => add,
            KeyboardAction.Lock => lockButton,
            KeyboardAction.Hello => helloUnlock,
            _ => null
        }) || base.ProcessCmdKey(ref msg, keyData);
}
