# Remove protection

**Remove protection** leaves verified files accessible without a Folderlock
password and ends the app's managed session. Closing the app afterwards does not
relock that folder. A final encrypted backup is retained; keep the entire vault
and its password if you may need to restore that backup later.

## Existing protected folders

1. Open the matching vault or its padlock shortcut.
2. If it is locked, enter the password in the password field. You can choose
   **Remove protection** directly, or unlock first and then choose it.
3. Close editors and choose **Remove protection**. Confirm that the files will
   remain accessible and that the encrypted vault will be kept.
4. Wait for the success message and check the ordinary folder path shown there.

The app authenticates the folder binding, restores files if necessary, verifies
the identity of an already-open folder, and saves a final verified encrypted
snapshot of the current files and supported streams. It keeps the accessible
original in place rather than deleting it. It then updates the authenticated
binding so the retained backup cannot silently adopt or relock the ordinary
folder, clears the session key, and releases its vault handles.

Existing edits and newly added files are included in the final snapshot. Future
edits to the ordinary folder are independent and are not added automatically.
Normal filesystem permissions still apply; the operation does not make files
readable to every Windows account or restore the original ACLs/timestamps.

## Separate vaults

Choose **Remove protection**, select a **new** ordinary output folder, and confirm.
The app restores or uses the current workspace, saves a final encrypted snapshot,
copies and verifies the output including supported file streams, then publishes
the output folder and removes only verified managed working files. The encrypted
vault remains a backup. An existing destination is never overwritten. The output
may be on a different supported local volume because copying is staged on the
destination volume before publication.

## Failures and recovery

Wrong credentials, busy files, an occupied original location, unsupported files,
unresolved cleanup remnants, failed snapshot writes, or corrupted encrypted data
stop the operation. Cancellation starts no removal. Success is shown only after
completion; failures keep the managed session/recovery information available.

A failed separate-vault export can leave a `.Folderlock-export-<id>` staging
folder or a published output alongside working/recovery files. The error names
those locations. Preserve all copies until they have been checked and reconciled.
Do not assume that one complete-looking folder contains the newest version of
every file.

For an existing-folder backup, the released ordinary folder is deliberately not
treated as its working copy. To recover the retained snapshot separately, close
the app normally, copy the **entire encrypted backup directory** to a different
ordinary parent directory without an existing folder of the original name, open
that backup copy, and authenticate. Unlock restores the saved original name beside
the backup copy. Keep the released original and verify recovered contents before
making any replacement. This is explicit backup recovery and starts a new managed
session for that recovered copy.

For a separate vault, reopening and unlocking the retained vault restores its
snapshot into a managed workspace; the ordinary output folder remains independent.
The old padlock shortcut continues to point to the encrypted backup. **Open files**
on the success dashboard opens the ordinary folder during that app session.

This feature does not erase encrypted snapshots, revoke old copies, reset the
backup password, provide a filesystem driver, or prevent same-account software
from reading ordinary files.

## Verification

The focused removal suite covers authentication, closed-folder restoration,
stream/empty-directory preservation, independent session closure, preventing
silent relocking, edited-file backups, backup recovery to another parent,
busy-file and failed-commit preservation, unresolved recovery, separate-vault
export, destination conflicts, and corrupted restoration. It uses synthetic data.

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --removal-tests
```

Manual acceptance checks remain necessary for the dashboard and compact dialog:
cancel and confirm the operation with disposable data, verify the success paths,
close Folderlock, and confirm the ordinary files remain accessible. Also test
keyboard navigation, scrolling and display scaling after the new button is added.
