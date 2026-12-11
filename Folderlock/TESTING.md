# Try existing-folder protection

For normal use, double-click `Start-Folderlock.cmd` in the project root. It opens
the updated **Folderlock • Folder protection** build without making another sample
folder. `Try-Folderlock.cmd` is only for creating a new disposable trial.

If locking fails, the main window now retains the error and never reports a
verified lock. An error about missing `current`, `vault.json`, or `folder.binding`
means the encrypted metadata is incomplete; closing editors cannot repair it.
If the original folder is still accessible and contains the files you need:

1. In the updated app, choose **Lock existing folder** and select the original,
   or **Restart folder protection** after a failed lock in that window.
2. Agree to preserve the existing encrypted sibling and create a new one.
3. Choose a credential and confirm protection. The old vault is left unchanged;
   a uniquely named `.folderlock` holds the new encrypted snapshot.
4. Confirm **Folder locked — verified**, then unlock and check the original files.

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
2. Set a password of at least 12 characters or an independent numeric PIN of at least 8 digits.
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

These exercise encryption, actual folder removal/restoration, password and PIN
access, restart, interrupted directory moves, edits, busy files, conflicting and
replaced directories, tampering, corruption, unsupported streams and protected
locations. Tests create isolated directories and remove only their own test data.

This is a prototype. Use independent backups and disposable files first. A PIN
is vulnerable to offline guessing; prefer a strong password. System/application
folders, app-data, drive roots, network shares, detected OneDrive paths, reparse
points/cloud placeholders, read-only/system/EFS files, hard links and alternate
streams are rejected. Other sync tools cannot all be detected: choose a folder
outside any sync service. File permissions, timestamps and other metadata are
not preserved. Close all writers while locking. Do not move, replace or modify
the encrypted sibling or original folder externally during an open session.
This does not intercept Explorer or provide a password prompt on double-click.

Disk-full, power-loss and malicious concurrent-writer behavior still require
broader testing. Removing plaintext is not secure erasure. There is no forgotten
credential reset. Windows Hello remains an optional device convenience feature.
