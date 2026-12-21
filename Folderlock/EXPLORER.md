# Folderlock from File Explorer

## Missing right-click command after installation

The setup option **Add Folderlock to File Explorer** is separate from **Create a
desktop shortcut**. If Explorer integration was deselected, the app can be
installed successfully without a context-menu command.

Enable it without rebuilding the app using `Enable-ExplorerIntegration.cmd` in
the repository root. New installer builds also include an **Enable Folderlock in
File Explorer** Start menu entry and a repair launcher in the installation folder.
The repair checks installation/registration ownership, registers only the current
user's command and updates the installer's remembered Explorer choice. It does not
replace app binaries or change vaults. An unrecognized registration is preserved.

Right-click the **folder itself**, then choose **Show more options** to find
**Open / protect with Folderlock**. The blank background inside a folder has no
Folderlock command. Reopen the menu after enabling the integration.

## Install and try

1. Close older Folderlock windows normally; complete their lock prompts if files
   are open. Use disposable files and keep an independent backup for testing.
2. Double-click `Install-ExplorerIntegration.cmd` in the repository root. It
   builds a framework-dependent Release app, copies it to
   `%LOCALAPPDATA%\Programs\Folderlock`, and registers a menu for your account.
   Building needs the .NET 10 SDK; running needs the .NET 10 Desktop Runtime
   (included with the SDK). Administrator privileges are not needed.
3. Right-click one ordinary local folder, choose **Show more options**, then
   **Open / protect with Folderlock**. Reopen the context menu if it was already open.
4. For a new folder, set a password and confirm the exact path. Encryption,
   verification and removal of the accessible original use the same protection
   engine as the dashboard. Cancelling does not start protection.
5. A padlock shortcut named `YourFolder — Folderlock` is created beside the
   encrypted directory after successful initial protection. Double-click it to
   open the compact vault dialog. **Unlock and open** authenticates, restores or
   recovers the files, and opens their location in Explorer.
6. Keep Folderlock running while editing. Close editors and choose **Lock again**
   in the compact dialog. **Back to dashboard** leaves the session open; closing
   Folderlock itself still offers to lock before exiting.

The compact dialog also offers **Set up Windows Hello** and **Unlock with Windows
Hello**. Setup confirms the vault password before Windows' own verification;
later unlocks use the available Windows PIN, face or fingerprint method. The
password remains the fallback. Compatible encryption-secret support is required;
see [WINDOWS_HELLO.md](WINDOWS_HELLO.md). Neither selection nor startup triggers a
Hello prompt automatically.

The encrypted folder and its shortcut now have colored status icons: a green
closed padlock after a verified lock, an amber open padlock while unlocked, a
warning triangle during work or after a problem, and a question mark when not
checked in the selected session. These are last-recorded indicators, not live
proof of protection. Consult the app's text badge and verified result. See
[folder status indicators](FOLDER_STATUS.md) for the legend and test steps.
Keep the entire `.folderlock` directory. Plaintext remains accessible to
same-account programs while open. Failures preserve recovery data and remain
visible in the dashboard.

To leave the files accessible after closing Folderlock, use **Remove protection**
in the compact dialog and confirm. It retains a final encrypted backup and ends
the session. The padlock shortcut continues to open that backup; it does not
become a shortcut to the released ordinary folder. Its gray open-padlock icon
identifies the retained backup after successful removal. See
[REMOVE_PROTECTION.md](REMOVE_PROTECTION.md).

Right-clicking a `.folderlock` directory opens its compact dialog. Right-clicking
an original folder with a standard `.folderlock` sibling opens that sibling.
For uniquely named siblings created by Restart protection, use the matching
shortcut or select that specific encrypted directory; names alone cannot
authenticate which vault owns a folder.

If the standard sibling is missing `vault.json` or `current`, right-clicking the
accessible original offers to preserve that incomplete directory and create
separate protection with a new password. Check your original files and backup
before continuing. Opening the incomplete encrypted directory itself explains
what is missing; it never guesses a folder to encrypt. This does not reconstruct
older encrypted contents or recover a missing password. Keep all old directories
and recovery files until you have verified your files independently.

Existing vaults can create a shortcut using **Create shortcut** in the compact
dialog. An unrelated existing file is never overwritten. If a vault is moved,
open it at its new location and create a new shortcut. Shortcuts made by a source
build point at that build; create them from the installed app for a stable target.

## Existing sessions and requests

### Downloaded files and alternate streams

Folder preflight runs before password setup and is repeated before protection.
New version-3 vaults preserve named file streams, including `Zone.Identifier`,
Windows' download-origin marker. It no longer needs to be removed to protect a PDF.
Directory streams remain unsupported. Version-1/version-2 vaults still reject
named file streams; create fresh version-3 protection to use this capability.
See [STREAMS.md](STREAMS.md) for the migration and verification workflow.

Explorer sends navigation requests to the running app over a bounded,
current-user-only named pipe scoped to the Windows session. Requests contain
an action and local path, never passwords or keys. Every request is revalidated
by the receiving app. There is no command for unattended encryption or deletion.
Same-account malware remains outside the app's security boundary.

Only one vault can be open in the app. Requests cannot switch away from an open
vault or interrupt an active dialog/operation. Finish the operation or lock the
current vault, then retry. An older running build cannot accept the new protocol;
close it normally first. The legacy process-name check remains a best-effort
migration guard, not an enforcement boundary against renamed applications.

Supported navigation arguments (do not include passwords):

```powershell
& "$env:LOCALAPPDATA\Programs\Folderlock\Folderlock.exe" --explorer 'F:\Disposable\Sample'
& "$env:LOCALAPPDATA\Programs\Folderlock\Folderlock.exe" --open 'F:\Disposable\Sample.folderlock'
```

## Remove or update the integration

Run `Remove-ExplorerIntegration.cmd` to remove only the app-owned Explorer menu.
The installed app, vaults and shortcuts remain, so this does not break access to
data. Run the installer again to update, after closing the installed app. The
installer refuses to overwrite an unrecognized installation or registry key.
The launchers bypass script execution policy only for their own PowerShell process.

## Windows 11 menu placement

This version implements a per-user classic menu command, shown under **Show more
options** on Windows 11. It does not replace normal folder double-click behavior,
add a filesystem driver, or register a file association for the `.folderlock`
directories. Double-click entry uses an ordinary Windows shortcut.

Placement directly in the modern Windows 11 menu is a separate packaging task:
a native `IExplorerCommand` extension with app identity, packaged or using a sparse
package. See [Microsoft's Explorer integration guidance](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer).
The same navigation protocol can support that extension later without changing
vault encryption or putting cryptographic work inside Explorer.
