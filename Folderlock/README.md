# Folderlock

A Windows desktop development prototype for encrypted folder vaults and existing-folder protection, with optional Windows Hello device access. Built with C#, .NET 10 and Windows Forms. Windows 11 is the initial target.

**Status:** Development prototype. The .NET 10 Windows application builds, and the executable checks cover both the encryption/storage core and existing-folder protection. Windows Hello and broader device/failure testing remain outstanding. Use disposable test files and independent backups until testing and a security review are complete. The app is not signed.

## Lock an existing folder

Choose **Lock existing folder**, select an ordinary local data folder, and set a
password (12+ characters) or numeric folder PIN (8+ digits). The app moves the
folder into staging within a sibling `YourFolder.folderlock`, encrypts and verifies
a snapshot, then removes the accessible staging copy. **Unlock** restores the
folder at its original location. Use **Lock folder** after editing. On later runs,
choose **Open .folderlock** to select the encrypted sibling.

The independent folder PIN is different from your Windows Hello device PIN. Short
numeric credentials are easier to guess offline; prefer a strong password. The
whole encrypted sibling must be retained. There is no forgotten-credential reset.

System/application folders, user-profile roots, app-data, drive roots, network
shares, detected OneDrive paths, links/placeholders, hard links, alternate streams
and read-only/system/EFS files are rejected. Choose a folder outside other sync
services too. Close programs using its files. Permissions, timestamps and other
filesystem metadata are not preserved. Do not externally replace or move either
folder during an open session. This is encryption with restoration, not an Explorer
password prompt or filesystem driver.

**Easy test:** double-click `../Try-Folderlock.cmd`. It creates disposable files,
opens the app and supplies a hash checker. See [TESTING.md](TESTING.md).

For normal use, double-click `../Start-Folderlock.cmd`. This opens the updated
**Folderlock — Private by design** build without creating more sample folders.
Failures remain visible in the main window. If metadata is missing but the original
folder is still accessible, **Lock existing folder** (or **Restart folder protection**
after a failure) can create a new encrypted sibling after you explicitly choose to
preserve the old vault. It does not repair missing historical encrypted contents.

## Build and run

Install the [.NET 10 SDK for Windows](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), then open PowerShell in this directory:

```powershell
dotnet run --project Tests/Folderlock.Tests.csproj
dotnet run --project Folderlock.csproj
```

The first build may need internet access to restore Windows SDK references. Alternatively, open `Folderlock.csproj` in a compatible Visual Studio installation with the .NET desktop development workload. If this terminal cannot find `dotnet`, use `& 'C:\Program Files\dotnet\dotnet.exe'` in its place.

To create a self-contained Windows x64 application:

```powershell
dotnet publish Folderlock.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The result is `publish/Folderlock.exe`. For Windows on ARM, replace `win-x64` with `win-arm64`. This produces a portable build, not an installer. Code signing and installer packaging remain future work.

## Separate vault / import workflow

1. Choose **Create vault**, select a location/name, and set a password or passphrase of at least 12 characters. A `.folderlock` directory stores the encrypted vault.
2. Enter the password and choose **Unlock**. Choose **Import folder** to copy a folder into the working area, or **Open files** to manage files in Explorer.
3. Close any editors or other applications using those files. Choose **Lock vault** to encrypt and verify the working files, commit a new snapshot, and remove the working copy. The app also offers to lock before closing.
4. Reopen the `.folderlock` directory with **Open existing vault** whenever needed. Copy the entire locked vault directory to back it up; do not copy only one file from it.
5. Optionally choose **Enable Hello** while the vault is unlocked. Windows provides the available device PIN, fingerprint or face verification methods. Your password remains the portable recovery method.

**Import copies files. Original folders remain unencrypted and accessible.** The app never deletes imported originals. Verify your vault and an independent backup before separately removing originals if you want only the encrypted copy to remain. Deleting files is not secure erasure, especially on SSDs and cloud-backed storage.

Separate vaults require a password and optionally support the **Windows Hello device PIN**. Independent numeric PINs are available for the existing-folder workflow described above.

## Windows Hello protection boundary

The app requests consent through Microsoft's `UserConsentVerifierInterop`, then decrypts a locally stored key using Windows DPAPI `CurrentUser`. Enrollment requires an unlocked vault and a successful Windows Hello check. Cancellation or unavailability does not fall back to unlocking without authentication.

**DPAPI does not cryptographically require a fresh biometric check.** Another process running under the same Windows account could decrypt the saved key without displaying Folderlock's Hello prompt. This is a convenience mode, not a hardware-enforced biometric vault. Leave Hello disabled when that distinction matters. The app explains this before enrollment. A production hardware-bound implementation needs separate design and validation; it must not treat a successful consent prompt as cryptographic key protection.

Biometric templates are handled by Windows, not stored by this application. The app cannot require a specific fingerprint/face method or assume a fingerprint sensor exists just because Windows Hello is available.

## Data and recovery behavior

- The vault password wraps a randomly generated 256-bit data key using PBKDF2-HMAC-SHA256 with a random 32-byte salt and 600,000 iterations.
- Files and the manifest use AES-256-GCM, authenticated 1 MiB records, a random per-object key derivation context, record counters and an authenticated final marker. Filenames are in the encrypted manifest. File sizes/counts and snapshot times can still be inferred from filesystem metadata.
- A lock writes a fresh snapshot, decrypts each new object into a hashing sink to verify its contents, rechecks source hashes, then atomically replaces the snapshot pointer. Previous encrypted snapshots remain intact. They consume disk space and retain previous versions, including deleted files; automatic retention management is not implemented.
- For separate vaults, the working folder is `%LOCALAPPDATA%/Folderlock/Open/<vault-id>`. Existing-folder protection restores plaintext to its original location and uses `working` inside the encrypted sibling for staging. Contents are normal plaintext while open. This is not a mounted filesystem or an Explorer interception driver.
- After a crash, an existing working folder is preserved. Open the matching vault and authenticate to recover edits. Failed cleanup after committing a snapshot leaves a `.cleanup-...` folder and reports failure; locking again retries cleanup. A fresh unlock restores the committed snapshot, not a partly deleted cleanup folder.
- The header, manifest and encrypted objects must all be retained. Lost passwords cannot be reset to decrypt existing data. Hello enrollment can be lost when the Windows account or device changes; keep the password.
- Snapshot commits use flushed files and a replacement pointer. Absolute durability across hardware failure is not guaranteed. Maintain independent backups.

## Known limits before production

- No security audit, signed installer, password rotation, recovery key, idle/session-lock automation, tray mode or mounted drive integration yet.
- Close editors before locking. Concurrent writers are unsupported. Hash checks catch many changes, but this prototype does not provide an atomic filesystem snapshot or protection against malicious local races.
- The app does not defend against malware/admin access on an unlocked computer, keyloggers, memory dumps, plaintext application caches, swap/hibernation files or recoverable deleted blocks. It does not provide secure erasure. Operating-system full-disk encryption addresses a different part of this threat model.
- Reparse points, symlinks, junctions and cloud placeholders are rejected. Use ordinary local folders. NTFS alternate data streams, ACLs, timestamps, hard-link relationships and other filesystem metadata are not preserved. Only ordinary file contents and directory names are imported.
- One process can use a vault at a time. Do not edit/synchronize the vault directory externally while it is open. Snapshot rollback by someone replacing the whole vault with an older copy is not detected.
- Up to 100,000 entries and a 30 MiB serialized manifest. Files stream in bounded chunks; total vault capacity is limited by disk space. Locking requires room for another encrypted snapshot while the working copy still exists.

## Validation performed

The executable suite covers empty files, chunk boundaries, multi-chunk round trips, incorrect keys/passwords, modified headers/ciphertext, truncation, appended data, path traversal and Windows reserved names, exclusive vault and working-folder access, Unicode, empty directories, persisted file content, interrupted-session recovery, busy-file failure, preservation of the old snapshot, successful retry, corrupted restore cleanup and deletion containment.

Additional existing-folder integration checks exercise passwords and numeric PINs, original removal/restoration, reopening, interrupted rename recovery, restore conflicts, directory identity checks, edits, busy/read-only files, alternate streams, binding tampering, snapshot corruption and protected locations. The full application also builds against .NET 10. Manually exercise Hello, cancellation, no-Hello devices, disk-full failure, cleanup failures, power-loss recovery and high-DPI layouts before using it for sensitive files.

## Microsoft references

- [Desktop Windows Hello consent API](https://learn.microsoft.com/en-us/uwp/api/windows.security.credentials.ui.userconsentverifier)
- [DPAPI account protection](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection)
- [AES-GCM API](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm)
- [PBKDF2 API](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.rfc2898derivebytes.pbkdf2)
