# Try existing-folder protection

## Validation — 13 December 2026

- Release desktop build: passed with zero warnings and errors.
- Executable suite: all 169 checks passed (62 core, 44 existing-folder,
  63 security regressions). These exercise actual file removal/restoration,
  incorrect passwords, busy files, interrupted operations and recovery preservation
  with isolated disposable data; they do not drive the desktop UI.
- The sandboxed test run could not write into an owner-only vault directory.
  Running the same compiled suite outside that sandbox passed.
- Visual and interactive acceptance checks below remain pending. The desktop
  automation helper could not start (`The system cannot find the file specified`,
  error 2), so this verification does not certify theme rendering, display scaling,
  keyboard navigation or dialog layout.

## Windows 11 interface preview

Close the existing Folderlock window normally, completing its lock prompt if files
are open, then double-click `Start-Folderlock.cmd` in the project root. The launcher
builds and opens the latest UI. It will not replace a running app.

Visual acceptance checks (manual; the core test suite does not verify rendering):

- Launch in Windows light and dark modes, restarting after each theme change.
  Check the title bar, cards, password fields, buttons and native dialogs.
- Resize from the default window to its minimum size. Action cards should stack,
  longer guidance should scroll, and text should retain its size. Check at 100%,
  150% and 200% display scaling, including moving between monitors.
- Tab through actions and password visibility buttons. Confirm focus is visible,
  Enter unlocks only when enabled, and a revealed password is masked when focus
  leaves its field group or the field becomes disabled.
- Open password setup, generate a password, try mismatched entries, and cancel.
  Validation should fit without obscuring buttons. Repeat with a contrast theme
  enabled before launch and check labels with Windows Narrator.
- Using only disposable trial data, inspect locked, open, recovery and failed-action
  states. Warning text must remain readable; an open folder must not show a green
  verified-lock status. The workflows below exercise these states.

## Protection workflow

For normal use, double-click `Start-Folderlock.cmd` in the project root. It opens
the updated **Folderlock** build without making another sample
folder. `Try-Folderlock.cmd` is only for creating a new disposable trial.

If locking fails, the main window now retains the error and never reports a
verified lock. An error about missing `current`, `vault.json`, or `folder.binding`
means the encrypted metadata is incomplete; closing editors cannot repair it.
If the original folder is still accessible and contains the files you need:

1. In the updated app, choose **Lock existing folder** and select the original,
   or **Restart protection** after a failed lock in that window.
2. Agree to preserve the existing encrypted sibling and create a new one.
3. Choose a credential and confirm protection. The old vault is left unchanged;
   a uniquely named `.folderlock` holds the new encrypted snapshot.
4. Confirm **Folder locked / verified**, then unlock and check the original files.

This protects the accessible original; it does not reconstruct missing old
encrypted data. Keep all old vaults until you have verified your files and backups.
The new app can also close after a failed lock if you explicitly choose to leave
the files accessible. Errors are recorded under `%LOCALAPPDATA%/Folderlock/Diagnostics`.

Double-click `Try-Folderlock.cmd` in the project root. It builds the Release app,
creates a fresh disposable `TestData/Trial-.../SampleFolder`, then opens the app,
the trial directory and step-by-step instructions. It uses the installed .NET 10
SDK. The launcher bypasses execution policy only for its own PowerShell process;
it does not change the machine's policy.

1. Click **Lock existing folder**. Select the generated **SampleFolder**, not its parent.
2. Set a unique password or passphrase of at least 16 characters. Numeric-only credentials are rejected.
3. Confirm locking. The original `SampleFolder` disappears and its encrypted sibling
   `SampleFolder.folderlock` remains. Do not delete or modify that encrypted directory.
4. Enter an incorrect credential. Unlocking must fail without restoring the folder.
5. Enter the correct credential. **Unlock** restores `SampleFolder` at its original path.
6. Run `Verify-restored.cmd` from the trial directory while the folder is unlocked.
   All hashes and the empty directory should pass.
7. Edit a sample file, close its editor, **Lock folder**, unlock again, and check that
   the edit survived. The original hash check is expected to fail after edits.
8. Lock and close the app. Reopen it, choose **Open .folderlock**, select the encrypted
   directory, and unlock again. Reopening never requires recreating the vault.

Optional recovery test: only with this disposable sample, unlock, make an edit,
then end Folderlock through Task Manager. Reopen the `.folderlock` and authenticate.
Your edit should remain. Lock again. Files remain accessible after a crash until
locking succeeds; closing normally offers to lock them.

For automatic checks, from the project root:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' run --project Folderlock/Tests/Folderlock.Tests.csproj
```

These exercise encryption, actual folder removal/restoration, password
access, restart, interrupted directory moves, edits, busy files, conflicting and
replaced directories, tampering, corruption, unsupported streams and protected
locations. Tests create isolated directories and remove only their own test data.

The suite also checks the version-2 format and rejects encrypted-file substitution
for manifests/bindings, header-mode changes, and format downgrades. It verifies
legacy temporary-cache cleanup, private Windows ACLs, fixed-size key unwrap,
buffer wiping, legacy PIN recovery, and preservation of late edits or new files
during cleanup. A damaged encrypted counterpart must not cause deletion of its
plaintext recovery copy. These tests use ordinary Windows account permissions;
a sandbox token may intentionally lack access to the private test directories.

The security regressions in `Tests/SecurityTests.cs` run automatically with the
main suite above; no separate test launcher is required.

New vaults use version 2 and require local NTFS or ReFS storage. Opening a legacy
vault shows a migration warning. Verify migration using the copy/relock/new-vault
workflow in [README.md](README.md); existing vaults are not rewritten in place.
If an operation leaves `.cleanup-...` plaintext, preserve it. Changed or unexpected
files will block automatic cleanup until explicitly recovered; retry is not permission
to discard them.

This is a prototype. Use independent backups and disposable files first. A copied
vault can be attacked offline, so use a unique, high-entropy password. System/application
folders, app-data, drive roots, network shares, detected OneDrive paths, reparse
points/cloud placeholders, read-only/system/EFS files, hard links and alternate
streams are rejected. Other sync tools cannot all be detected: choose a folder
outside any sync service. File permissions, timestamps and other metadata are
not preserved. Close all writers while locking. Do not move, replace or modify
the encrypted sibling or original folder externally during an open session.
This does not intercept Explorer or provide a password prompt on double-click.
Files are ordinary plaintext while unlocked and are accessible to same-account
programs. Windows Hello unlock has been removed; recognized completed and temporary
legacy caches are deleted at startup, but this cannot revoke copies or guarantee
secure erasure. New versions use a cooperative session/user mutex. The additional
process-name scan cannot prevent renamed or later-started old builds; close old
instances before relying on this version. Newly restored directories use owner/SYSTEM
permissions instead of preserving the original ACLs.

Disk-full, power-loss and malicious concurrent-writer behavior still require
broader testing. Removing plaintext is not secure erasure. There is no forgotten
credential reset.
