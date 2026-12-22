# Folden

Formerly Folderlock. Existing `.folderlock` vaults and app-data locations remain compatible.

A Windows desktop development prototype for encrypted folder vaults and existing-folder protection, built with C#, .NET 10 and Windows Forms. Windows 11 is the initial target. Optional Windows Hello unlock uses a platform-authenticator encryption secret; the vault password remains the fallback. See [WINDOWS_HELLO.md](WINDOWS_HELLO.md) for compatibility and testing limits.

**Status:** Development prototype, not independently security-audited. The .NET 10 Windows application builds, and executable checks cover the encryption/storage core and existing-folder protection. Broader device/failure testing remains outstanding. Use disposable test files and independent backups. The app is not signed.

For what the app reads locally, where information is stored, and what may appear
in diagnostic logs, see [Privacy and local file processing](PRIVACY_AND_DATA_HANDLING.md).

**Keyboard shortcuts:** press **F1** or click **Shortcuts (F1)**. Use
**Ctrl+Shift+U** to focus the password, **Enter** to unlock, **Ctrl+E** to browse
open files, and **Ctrl+Shift+L** to lock again. On HP keyboards F1 may require
**Fn+F1**; Ctrl shortcuts do not need Fn. See the complete
[Windows 11 shortcut reference](KEYBOARD_SHORTCUTS.md). These shortcuts work while
Folderlock is focused and require the updated build.

## Lock an existing folder

**From Explorer:** install the per-user menu with `../Install-ExplorerIntegration.cmd`,
then right-click a folder → **Show more options** → **Open / protect with Folden**.
New protection creates a padlock shortcut that opens the compact unlock/lock-again
dialog. See [EXPLORER.md](EXPLORER.md) for the complete workflow and limitations.

**Visible folder status:** the selected-folder badge and compact dialog show
**LOCKED**, **UNLOCKED**, **CHECK FOLDER**, or **NOT CHECKED**. The encrypted sibling
and its shortcut have matching status icons. Explorer shows the last recorded
state; it can be cached or become stale. See [FOLDER_STATUS.md](FOLDER_STATUS.md)
for the full legend, behavior after a restart, and a disposable-file test.

Choose **Lock existing folder**, select an ordinary local data folder, and set a
unique password or passphrase of at least 16 characters. The app moves the
folder into staging within a sibling `YourFolder.folderlock`, encrypts and verifies
a snapshot, then removes the accessible staging copy. **Unlock** restores the
folder at its original location. Use **Lock folder** after editing. On later runs,
choose **Open vault** to select the encrypted sibling.

Numeric-only passwords, including Unicode numbers, are not accepted for new vaults.
For optional Windows PIN, face or fingerprint unlock, choose **Set up Windows
Hello**, confirm the vault password and complete Windows verification. Hello
setup is per vault on this PC and requires a compatible encryption-capable
provider. It does not add a separate short vault PIN.
Prefer a generated password (available in the setup dialog) or several randomly chosen words.
The minimum counts Unicode scalar values; input is capped at 1,024 UTF-16 code units. The whole encrypted sibling must be
retained. The development build offers [password recovery](../docs/BEGINNERS_GUIDE.md#forgotten-credentials)
with a saved recovery code or previously enrolled Windows Hello. The preview.5 installer predates this feature.

System/application folders, user-profile roots, app-data, drive roots, network
shares, detected OneDrive paths, links/placeholders, hard links, directory streams
and read-only/system/EFS files are rejected. Choose a folder outside other sync
services too. Close programs using its files. Permissions, timestamps and other
filesystem metadata are not preserved. Do not externally replace or move either
folder during an open session. This is encryption with restoration, not an Explorer
password prompt or filesystem driver.

New version-3 vaults preserve named file data streams, including the Windows
`Zone.Identifier` download-origin marker. You do not need to unblock a downloaded
PDF to protect it. Stream names, lengths and hashes are authenticated in the
encrypted manifest; stream contents have independent encrypted objects and are
verified before restoration is published or plaintext is removed. See
[STREAMS.md](STREAMS.md) for compatibility, limits and testing.

**Easy test:** double-click `../Try-Folderlock.cmd`. It creates disposable files,
opens the app and supplies a hash checker. See [TESTING.md](TESTING.md).

**Leave files permanently accessible:** choose **Remove protection** in the
dashboard or compact Explorer dialog. Existing-folder protection leaves the
original restored in place; separate vaults export to a new ordinary folder.
The app saves a final verified encrypted backup, ends the session and clears its
key. Closing the app will not relock the released folder. See
[REMOVE_PROTECTION.md](REMOVE_PROTECTION.md) for backup recovery and failure cases.

For normal use, double-click `../Start-Folderlock.cmd`. This opens the updated
**Folderlock** build without creating more sample folders.
Failures remain visible in the main window. If metadata is missing but the original
folder is still accessible, **Lock existing folder** (or **Restart protection**
after a failure) can create a new encrypted sibling after you explicitly choose to
preserve the old vault. It does not repair missing historical encrypted contents.

## Build and run

The interface follows Windows 11 Fluent styling with compact rounded cards,
Segoe UI Variable typography and [Segoe Fluent Icons](https://learn.microsoft.com/en-us/windows/apps/design/iconography/segoe-fluent-icons-font).
It uses the Windows light/dark preference when launched; restart after changing
the theme. High-contrast colors, keyboard focus indicators and labeled password
visibility buttons are supported. Smaller windows stack action cards and scroll
the guidance instead of shrinking text. This remains a Windows Forms application;
it does not use WinUI or a Mica backdrop. See [TESTING.md](TESTING.md) for visual checks.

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

1. Choose **Create vault**, select a location/name, and set a unique password or passphrase of at least 16 characters. A `.folderlock` directory stores the encrypted vault.
2. Enter the password and choose **Unlock**. Choose **Import folder** to copy a folder into the working area, or **Open files** to manage files in Explorer.
3. Close any editors or other applications using those files. Choose **Lock vault** to encrypt and verify the working files, commit a new snapshot, and remove the working copy. The app also offers to lock before closing.
4. Reopen the `.folderlock` directory with **Open existing vault** whenever needed. Copy the entire locked vault directory to back it up; do not copy only one file from it.
**Import copies files. Original folders remain unencrypted and accessible.** The app never deletes imported originals. Verify your vault and an independent backup before separately removing originals if you want only the encrypted copy to remain. Deleting files is not secure erasure, especially on SSDs and cloud-backed storage.

All new vaults require a non-numeric-only password or passphrase and use authenticated format version 3. Version-1 and version-2 vaults remain readable and can be relocked with ordinary files. Neither gains stream support automatically. Version-1 vaults show a legacy warning and retain their earlier metadata protections until migration. Version-3 vaults require this updated build; older builds reject them.

**Migrate an older vault:** unlock it, copy its files to an ordinary temporary folder outside app-data and the old vault, and verify the copy. Relock the old vault. Then create a new vault and import the verified copy, or use **Lock existing folder** on that copy. Unlock the new vault and verify all contents before retiring any old or temporary copies. A newly created vault gets an independent data key; merely changing a password would not revoke an exposed old data key. Keep backups during migration. Copies already obtained by someone else cannot be revoked, and deletion does not securely erase them.

New vaults and newly restored plaintext staging directories require a local NTFS or ReFS volume. They are created with inheritance disabled and access for the current Windows user and SYSTEM. Restored files inherit this private policy rather than the original ACLs. Existing open/recovery directories are preserved rather than having their permissions silently rewritten. Administrators and same-account programs remain outside this isolation boundary.

## Same-account threat boundary

The old DPAPI-based Windows Hello convenience unlock was removed because its cached key did not enforce a Hello prompt. Its recognized completed `<vault-id>.key` files and interrupted `<vault-id>.key.tmp-<guid>` writes are still removed at startup; access failures stop startup, and unrelated names are preserved. New optional Hello enrollment uses Windows WebAuthn PRF with required user verification and an encrypted envelope in a separate `HelloPasskeys` directory. Unsupported providers retain password-only access. A session/user-scoped mutex prevents cooperating new versions running together. The older process-name check remains a migration guardrail: renamed or subsequently launched old binaries need not cooperate. Close old builds and migrate vaults exposed through old Hello caches, PIN-only credentials or weak passwords to fresh protection. Deleting old caches cannot revoke copies or guarantee secure erasure.

After a successful lock, the known working and cleanup copies have been removed and the app clears its owned key buffers. Key unwrapping uses a fixed 32-byte destination; bounded plaintext metadata buffers are wiped when disposed, including on failure. No key cache is written. This reduces avoidable copies, but managed credential strings, OS buffers, memory dumps and previously copied secrets cannot be guaranteed erased. Use a unique, high-entropy password: copied vaults can be attacked offline without app rate limits. The app cannot defend against same-account password/key capture, programs reading opened files, administrators, a compromised OS, or recovery of deleted plaintext and snapshots.

## Data and recovery behavior

- The vault password wraps a randomly generated 256-bit data key using PBKDF2-HMAC-SHA256 with a random 32-byte salt and 1,200,000 iterations for new vaults. Vaults created by earlier versions using 600,000 iterations remain readable.
- Files and the manifest use AES-256-GCM, authenticated 1 MiB records, a random per-object key derivation context, record counters and an authenticated final marker. Version 2 additionally binds vault identity/mode, object purpose, snapshot identity and file-object identity to the derived keys. The wrapped data key authenticates the header's mode and KDF settings. See [FORMAT.md](FORMAT.md). File names inside the vault are encrypted, but the outer folder name, lengths, counts and snapshot timing remain visible.
- A lock writes a fresh snapshot, decrypts each new object into a hashing sink to verify its contents, rechecks source hashes, then atomically replaces the snapshot pointer. Previous encrypted snapshots remain intact. They consume disk space and retain previous versions, including deleted files; automatic retention management is not implemented.
- For separate vaults, the working folder is `%LOCALAPPDATA%/Folderlock/Open/<vault-id>`. Existing-folder protection restores plaintext to its original location and uses `working` inside the encrypted sibling for staging. Contents are normal plaintext while open. This is not a mounted filesystem or an Explorer interception driver.
- Cleanup pins directory ancestors, checks each plaintext file against the committed hash, re-verifies and holds its encrypted counterpart, and marks the same plaintext handle for deletion while denying writers/renames. Directories are removed only when empty. New or changed files, busy files, unsupported streams, or damaged encrypted counterparts stop cleanup and remain accessible for recovery. This is not an atomic filesystem snapshot or protection against all malicious races.
- After a crash, an existing working folder is preserved. Open the matching vault and authenticate to recover edits. Failed cleanup, including failed restoration, can leave plaintext in a `.cleanup-...` folder. A fresh unlock restores the committed snapshot, not a partly deleted recovery directory. Retry removes only copies that still match a verified encrypted object. If cleanup contains newer or unexpected files, preserve both locations, copy those files to a safe location, merge/verify your intended contents, and explicitly resolve the recovery directory before retrying. Never discard recovery files merely because an encrypted snapshot exists.
- Keep the complete vault including any `recovery.key` file. Recovery requires a method you set up in advance.
- Snapshot commits use flushed files and a replacement pointer. Absolute durability across hardware failure is not guaranteed. Maintain independent backups.

## Known limits before production

- No independent security audit, signed installer, password rotation, recovery key, idle/session-lock automation, tray mode or mounted drive integration yet.
- Optional Windows Hello requires a compatible verified PRF-capable platform credential. A real PIN/fingerprint/face test is still pending; automated checks use a fake authenticator. Keep the vault password for fallback and other computers.
- Close editors before locking. Concurrent writers are unsupported. Hash checks catch many changes, but this prototype does not provide an atomic filesystem snapshot or protection against malicious local races.
- The app does not defend against malware/admin access on an unlocked computer, same-account malware while files are open, keyloggers, memory dumps, plaintext application caches, swap/hibernation files or recoverable deleted blocks. It does not provide secure erasure. Operating-system full-disk encryption addresses a different part of this threat model.
- Reparse points, symlinks, junctions and cloud placeholders are rejected. Use ordinary local folders. Version-3 vaults preserve supported named file data streams; directory streams remain rejected. Original ACLs, timestamps, hard-link relationships and other filesystem metadata are not preserved. Version-1/version-2 vaults reject named file streams instead of silently discarding them.
- One process can use a vault at a time. Do not edit/synchronize the vault directory externally while it is open. Snapshot rollback by someone replacing the whole vault with an older copy is not detected.
- Up to 100,000 entries and a 30 MiB serialized manifest. Version 3 additionally allows up to 128 named streams per file and 100,000 named streams per vault. Files and streams use bounded chunks; total capacity is limited by disk space. Locking requires room for another encrypted snapshot while the working copy still exists.

## Validation performed

The executable suite covers empty files, chunk boundaries, multi-chunk round trips, incorrect keys/passwords, modified headers/ciphertext, truncation, appended data, path traversal and Windows reserved names, exclusive vault and working-folder access, password policy, legacy KDF compatibility, legacy Hello-key cache cleanup, Unicode, empty directories, persisted file content, interrupted-session recovery, busy-file failure, preservation of the old snapshot, successful retry, corrupted restore cleanup and deletion containment.

Additional existing-folder integration checks exercise password policy, original removal/restoration, reopening, interrupted rename recovery, restore conflicts, directory identity checks, edits, busy/read-only files, alternate streams, binding tampering, snapshot corruption and protected locations. Security regressions cover temporary legacy caches, fixed-length key unwrapping and buffer disposal, file-to-metadata substitution, cross-snapshot substitution, header-mode/KDF/version tampering, late edits/additions, corrupted committed objects, private ACL inheritance, cooperative instance exclusion, Unicode numeric rejection and real legacy PIN fixtures. The full application builds against .NET 10. Disk-full, power-loss, adversarial race and live second-account testing remain outstanding.

## Microsoft references

- [AES-GCM API](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm)
- [PBKDF2 API](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.rfc2898derivebytes.pbkdf2)
