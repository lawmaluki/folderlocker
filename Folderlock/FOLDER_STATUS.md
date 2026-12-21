# Folder status in the app and File Explorer

This source build adds a text badge beside **Selected folder**, a matching state
in the title bar, and explicit **LOCKED / UNLOCKED** labels in the compact dialog.
It also changes the icon of the encrypted `.folderlock` directory and its
adjacent `YourFolder — Folderlock` shortcut.

| App badge | Explorer symbol | Meaning |
| --- | --- | --- |
| **LOCKED** | Green closed padlock on a blue folder | The last lock completed, verified its snapshot, and removed the known accessible working copies. |
| **UNLOCKED** | Amber open padlock | The authenticated session has accessible files. Programs running as your Windows user can read them. |
| **WORKING** | Warning triangle | An operation is in progress or was interrupted. This does not confirm protection. |
| **CHECK FOLDER** | Warning triangle | An action failed, recovery data remains, metadata is missing, or the known original location has reappeared. Inspect the app's result. |
| **NOT CHECKED** | Blue question mark | The vault has been selected but its protection has not been verified in this session. Authenticate to inspect, then lock when finished. |
| **UNPROTECTED** | Gray open padlock on the retained backup | Remove protection succeeded. The ordinary files stay accessible; the encrypted directory is a retained backup. |

The restored original folder keeps its ordinary appearance and any supported
original contents. The status decoration belongs to the encrypted sibling and
the vault shortcut; it does not add marker files or replace customization in the
restored original. The main window shows the original location while open.

## What the indicator can tell you

Explorer icons and tooltips show the **last status recorded by this app**.
They are navigation and presentation aids, never authentication or encryption
evidence. They can be cached, copied, edited, or become stale after a crash,
external changes, a move, or use of an older build. A shortcut copy outside the
vault's parent folder is not maintained. Other unselected vaults are not watched.

The active dashboard and compact dialog refresh their visible state about every
two seconds. The selected session checks its known original/working locations,
recovery remnants and required metadata markers; this is not a repeated content
verification or a search for copies elsewhere. A prior success is downgraded if
an accessible original or a problem is noticed. Reopening a vault starts at
**NOT CHECKED**, regardless of the icon that was saved previously.

Before restoration or locking starts, the app records a working/warning icon.
Only a successful production lock records the green padlock. A failure records a
warning. An indicator update failure is reported separately and does not change
the encryption result; the app warns that Explorer may be out of date.

## Try it with disposable files

1. Close older app windows normally and complete their lock prompts. Launch the
   updated source build using `../Start-Folderlock.cmd`, or build a new installer.
   The previously published preview installer does not contain this change.
2. Create a disposable local folder with a text file. Lock it in Folderlock.
   Check **LOCKED**, then inspect the `.folderlock` folder and its shortcut in
   Explorer: both should show the green closed padlock. Hover for the tooltip.
3. Unlock. Check **UNLOCKED**, the amber open padlock on the encrypted sibling
   and shortcut, and the restored ordinary folder. Edit and close the text file.
4. Lock again. Verify that the ordinary folder is absent and the app reports a
   verified lock. If Explorer still shows a cached icon, press **F5** or reopen
   that Explorer window.
5. Reopen the selected vault in a new app session. Expect **NOT CHECKED** until
   an authenticated workflow confirms its state. An icon alone is not proof.
6. Optionally remove protection. Verify that the ordinary folder remains and
   the retained backup's indicator is gray and describes the released files.

## How Explorer decoration is stored

The encrypted directory gets an app-owned, Unicode `desktop.ini` with an icon
path and last-recorded status tooltip. The file is hidden/system and the vault
directory has the read-only customization attribute. This directory attribute
enables Explorer styling; it does not prevent the app from editing vault contents.
No registry overlay handler or shell extension is installed for these indicators.

The app preserves unrecognized, linked or read-only `desktop.ini` files and
unrelated shortcuts instead of replacing them. It uses one fixed fallback shortcut
name if the ordinary shortcut name is occupied; if both are occupied it reports
the problem. Missing icon assets are also reported. Choose **Create shortcut**
in the compact dialog to retry the decoration after resolving a problem.

The ICO assets ship beside the app executable. Moving the vault to a different
computer, moving the executable, or uninstalling it can break the cosmetic icon
path; reopen the vault in the updated app to regenerate the decoration. Keep the
entire encrypted directory and recovery data regardless of its appearance.

Implementation follows Microsoft's documentation for
[folder customization](https://learn.microsoft.com/en-us/windows/win32/shell/how-to-customize-folders-with-desktop-ini)
and [item-specific shell notifications](https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify).
