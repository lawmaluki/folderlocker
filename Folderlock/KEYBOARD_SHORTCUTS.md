# Keyboard shortcuts on Windows 11

These shortcuts work while the updated Folderlock app is focused, including on
HP Windows 11 laptops. Click **Shortcuts (F1)** in the main window or the compact
Explorer window to see the reference. They are app shortcuts, not system-wide
hotkeys, so they do not act while you are working in another program.

| Keys | Action | Window |
| --- | --- | --- |
| **Ctrl+Shift+O** | Lock existing folder, or restart protection when that button is available | Main |
| **Ctrl+N** | Create vault | Main |
| **Ctrl+O** | Open an existing `.folderlock` directory | Main |
| **Ctrl+Shift+U** | Focus the password field; type your vault password, then press **Enter** | Both |
| **Enter** | Unlock from the password field; the compact window also opens the restored files | Both |
| **Ctrl+Shift+H** | Unlock with previously configured Windows Hello | Both |
| **Ctrl+E** | Open files that are already accessible | Both |
| **Ctrl+I** | Import a folder into an open separate vault | Main |
| **Ctrl+Shift+L** | Lock folder / lock vault; the compact window retains its Lock again confirmation | Both |
| **F1** | Show keyboard shortcuts | Both |

On some HP keyboards, the top row performs hardware actions by default. Use
**Fn+F1** to send F1 to the app if needed. Ctrl shortcuts do not require Fn, and
you do not need to change BIOS settings to use them.

The same availability rules apply as with the buttons. Shortcuts do not bypass
password or Hello verification, switch away from an open vault, interrupt an
operation, or act behind a dialog. **Ctrl+Shift+U** only focuses the password; it
does not authenticate or reveal it. Windows Hello still requires prior setup and
a compatible device/provider. Close editors before locking and wait for the app
to report **LOCKED**.

**Tab** and **Shift+Tab** move between controls. Copy, paste and other normal
text-editing shortcuts remain available in the password field. Use the buttons
and their confirmations for Remove protection and Hello setup/removal. In the
compact window, Escape or Back to dashboard returns to the main window and
leaves an open session open. **Win+L** locks the Windows screen; it does not lock
an open Folderlock vault.

## Try the updated build

Close the older Folderlock app normally, finishing its lock prompt if files are
open. In the source folder, double-click **Start-Folderlock.cmd**. Previously
built or installed preview installers do not gain these shortcuts automatically;
an installer containing this change must be built and installed separately.

Use disposable files and an independent backup. Lock an existing test folder,
press Ctrl+Shift+U, enter its password and press Enter. Edit and close a sample,
then press Ctrl+Shift+L and verify the completed lock. Test the compact window
through the folder’s padlock shortcut as well.

The offscreen shortcut check tool uses synthetic data and real UI handlers:

```powershell
dotnet run --project Tools/ShortcutChecks/ShortcutChecks.csproj -c Release
```

This checks shortcut dispatch, a real lock-and-unlock round trip, guarded busy,
closing and modal states, compact-window callbacks, and normal editing-key
passthrough. Physical HP Fn behavior and live Windows Hello gestures require
manual device testing.
