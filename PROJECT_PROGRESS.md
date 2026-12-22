# Folden: achievements and current state

## Development build after preview.5

Version-3 vaults now offer an optional per-vault recovery code and a
**Forgot password?** action in the dashboard and Explorer dialog. A previously
saved code or working Windows Hello enrollment can authorize a local password
reset. See the [beginner guide](docs/BEGINNERS_GUIDE.md#forgotten-credentials).
The published installer does not include this feature.

## Published preview — 22 December 2026

Folden 0.2.0-preview.5 renames the application, installer, Start menu, Explorer
command and walkthrough while preserving existing vault formats, local data and
installation identifiers. A compatibility launcher keeps old Folderlock padlock
shortcuts usable. It includes the 24-page beginner guide and keyboard shortcuts.

The renamed source passes 373 existing functional checks, 34 keyboard workflow
checks and 17 walkthrough assertions. The refreshed video is 57 seconds and
decoded successfully. The final package from `c5b219e` passes 20 isolated
installer lifecycle checks; its manifest and verification record accompany the
release. The real installation and Explorer registration were retained. The
older checkpoint statements below remain historical.

See the [current test record](Folderlock/TESTING.md),
[branding compatibility](docs/BRANDING_AND_COMPATIBILITY.md), and
[preview.5 release notes](Packaging/RELEASE-NOTES-0.2.0-preview.5.md).
Real Hello gestures, clean-PC acceptance, signing and broader failure testing
remain outstanding. This is a test preview.

## Historical checkpoints

**Status date: 14 December 2026**

> **Source publication note:** The repository update containing this note includes
> Explorer integration, version-3 stream preservation, Remove protection, their
> tests, and the shareable-installer tooling. Statements below about uncommitted
> changes and the earlier GitHub commit describe their historical checkpoints.
> Generated installers, runtime payloads, compiler tools and test logs are excluded
> from Git. The historical progress PDF is included separately in `Documents`.
> The application suite passed 285 checks before packaging; full installer lifecycle
> testing is still pending because the app was open. See [packaging instructions](Packaging/README.md).

> **Latest update - Remove protection:** The dashboard and compact Explorer dialog
> now provide a confirmed removal workflow. It leaves an existing original
> accessible, or exports a separate vault into a new ordinary folder, saves a final
> verified encrypted backup, and clears the managed session. The full suite passed
> 285 checks in one run, including 30 removal checks, and the desktop build passed
> with zero warnings/errors. The per-user app was updated. See
> [REMOVE_PROTECTION.md](Folderlock/REMOVE_PROTECTION.md). These changes remain
> local and uncommitted. The prior PDF and checkpoint sections remain historical.

> **Later update - file streams:** The source now creates version-3 vaults that
> preserve named file streams, including Windows download-origin markers. The full
> suite passed 255 checks in one run (62 core, 44 existing-folder, 63 security,
> 39 Explorer, 47 stream checks); the Release desktop build has zero warnings/errors.
> Version-1/version-2 vaults remain readable but require fresh version-3 protection
> for stream support. Directory streams remain rejected. See
> [STREAMS.md](Folderlock/STREAMS.md) and the latest [test record](Folderlock/TESTING.md).
> The sections below and the previously generated PDF retain the earlier checkpoint,
> including its then-current stream limitation and test counts. This update does not
> change the historical PDF or imply that the running/installed app was updated.

Folderlock is a Windows desktop development prototype for password-protected,
encrypted folder storage. It now supports protecting existing folders, creating
separate vaults, restoring files for editing, and relocking them after use. The
interface follows Windows 11 Fluent styling, and local Explorer integration adds
a right-click entry point and padlock shortcuts.

This document describes the current source and recorded verification. It is a
progress record, not an independent security audit or production-release approval.

## 1. Delivered capabilities

| Area | What has been achieved | Current scope |
| --- | --- | --- |
| Existing-folder protection | Select a local folder, choose a password, encrypt and verify its contents, then remove the accessible copy | Ordinary supported data folders; validation and recovery restrictions apply |
| Unlock and restore | Authenticate and restore the folder to its original location | Files become ordinary plaintext while open |
| Relocking | Encrypt edits into a new snapshot, verify it, and remove the known working copy | Close editors first; concurrent changes can stop the operation |
| Separate vaults | Create a `.folderlock` directory and copy folders into its open workspace | Imported originals remain accessible at their original locations |
| Windows 11 interface | Compact rounded controls, Fluent icons, updated typography, theme colors, and password dialogs | Windows Forms implementation; broader visual/accessibility acceptance testing remains pending |
| Explorer workflow | Open/protect a folder through its context menu; show a compact unlock/open/lock-again dialog | Per-user classic menu under **Show more options** |
| Padlock shortcuts | Create a Windows shortcut beside a vault to open its compact dialog | The shortcut contains no file contents or credentials and does not certify lock state |
| Existing-session forwarding | Send a selected path to the running app rather than start another vault session | Navigation requests only; one open vault at a time |
| Failure reporting | Keep action failures and recovery guidance visible in the dashboard | A failed action does not establish a verified lock |
| Recovery preservation | Retain changed, busy, unexpected, or insufficiently verified recovery data | Some failures intentionally leave accessible plaintext for recovery |

## 2. Protection workflows

### Protect an existing folder

1. Choose **Lock existing folder**, or use the Explorer right-click command.
2. The latest source validates the folder and supported files before password
   setup. Preparation repeats validation to catch changes made afterwards.
3. Set a unique password/passphrase and confirm the selected path.
4. The app creates a sibling encrypted directory, normally `Name.folderlock`,
   and moves the original folder into managed staging on the same volume.
5. It encrypts a snapshot, verifies encrypted contents and source hashes, commits
   the snapshot, and removes verified staging data.
6. A successful operation reports the verified lock. A shortcut provides a
   convenient entry point for reopening the vault.

Unlocking authenticates the vault and restores the original folder. Relocking
saves edits and removes the accessible copy after verification. Keep the entire
encrypted directory and an independent backup.

### Use a separate vault

Choose **Create vault**, set a password, unlock it, and use **Import folder** or
**Open files**. Import copies data; it does not protect or delete the originals.
Choose **Lock vault** to save and verify changes before removing the workspace.
The separate-vault workspace is under `%LOCALAPPDATA%\Folderlock\Open\<vault-id>`.

### Use File Explorer

The installation launcher builds and installs the app under
`%LOCALAPPDATA%\Programs\Folderlock` and registers a command for the current
Windows account:

**Right-click one folder → Show more options → Open / protect with Folderlock**

The compact dialog supports **Unlock and open**, **Open files**, **Lock again**,
**Create shortcut**, and **Back to dashboard**. Returning to the dashboard leaves
an open session open; closing the application offers to lock it first.

The integration uses validated local paths and a bounded, current-user-only named
pipe scoped to the Windows session. Passwords and keys do not travel in launch
arguments or navigation requests. Requests cannot switch away from an open vault
or interrupt an active operation/dialog. Same-account malware remains outside this
security boundary.

The removal launcher removes the app-owned Explorer menu while retaining the app,
vaults, and shortcuts. A modern Windows 11 main-menu extension is future work.

## 3. Security improvements delivered

### Credentials and encryption

- New vaults require a non-numeric-only password/passphrase with at least 16
  Unicode scalar values, capped at 1,024 UTF-16 code units. A 24-character random
  password generator is available during setup. A PIN-only credential is not
  offered for new protection.
- Each new vault has an independent random 256-bit data key. Password-based key
  wrapping uses PBKDF2-HMAC-SHA256, a random 32-byte salt, and 1,200,000 iterations.
  Existing vaults using 600,000 iterations remain readable.
- AES-256-GCM protects files and metadata in authenticated streaming records.
  The version-2 format binds object purpose, vault identity/mode, and relevant
  snapshot/object identities to cryptographic contexts.
- Header mode and KDF settings are authenticated by key wrapping. Wrong keys,
  ciphertext modification, truncation, appended data, and several object/metadata
  substitution attacks are covered by executable checks.
- Owned key buffers and bounded plaintext metadata buffers are cleared on relevant
  disposal/failure paths. This does not guarantee erasure of managed strings,
  operating-system buffers, memory dumps, or earlier copies.

### Local key handling and permissions

Windows Hello unlock was removed because its previous cached-key design could be
bypassed by other programs running as the same Windows user. Startup removes
recognized completed and interrupted legacy cache files and stops on cleanup
access failures. Removing a cache cannot revoke copied keys or securely erase them.

New vaults and restored plaintext staging directories use private owner/SYSTEM
permissions with inheritance disabled on local NTFS/ReFS storage. These do not
isolate files from the owning Windows account, administrators, or a compromised OS.
A cooperative session/user mutex prevents cooperating versions running together;
the additional process-name check is only a migration guardrail.

### Verification and cleanup

Cleanup checks plaintext against the committed manifest, re-verifies and holds
the encrypted counterpart, and uses Windows file handles to deny writers/renames
during file verification and deletion. It pins directory ancestors and removes
directories only when empty. Changed files, unexpected additions, unsupported
streams, or damaged encrypted counterparts stop cleanup and preserve recovery
data. This is not an atomic filesystem snapshot or a guarantee against every
malicious race.

Legacy version-1 vaults remain available for explicit recovery and relocking.
They are not upgraded in place. Migration means recovering a verified copy and
creating fresh protection with a new password and independent data key.

## 4. Problems investigated and changes made

### Incomplete encrypted sibling

An observed `Test project.folderlock` contained only `.lease` and lacked the
metadata required to open a vault. Explorer had selected this sibling and shown
a raw missing-`vault.json` error.

The updated selection logic checks opening metadata. When an accessible original
has an incomplete standard sibling, it offers separate protection after explicit
confirmation, preserving the old directory. New protection uses a unique sibling
name. Opening the incomplete encrypted directory directly explains the missing
metadata and recovery options rather than guessing which original to protect.
Missing `folder.binding` also receives specific guidance during vault selection.

This creates protection for the files currently available; it does not reconstruct
historical encrypted contents. Names and metadata presence are routing hints,
not authentication. Use the new shortcut for uniquely named replacement vaults.

### Downloaded PDF rejected after password setup

An observed PDF had a `Zone.Identifier` alternate data stream. This Windows
download-origin marker exposed an existing limitation: the vault format does not
preserve alternate streams, so the app rejects these files.

The latest source moves full validation before password setup and identifies the
affected file and stream. The message explains that this is not a password error.
Validation and preparation preserve both the ordinary file contents and the
download marker and do not create an incomplete sibling for this failure.

**Stream preservation is still unimplemented.** The change improves detection and
guidance; it does not make downloaded files with extra streams supported. Removing
a download marker also removes Windows' download-origin warning. Full preservation
needs storage, restoration, verification, cleanup, and compatibility work.

### Explorer robustness and shortcuts

Testing found and fixed listener failure on malformed request lengths. Bounded
payloads, malformed JSON rejection, timeouts, and recovery for subsequent clients
are now exercised. Unicode shortcut persistence was fixed using Windows' Unicode
Shell Link interface. Repeated creation reuses a matching shortcut; unrelated
existing files are preserved.

## 5. Verification achieved

| Executable checks | Latest recorded passing count | Main coverage |
| --- | ---: | --- |
| Core storage | 62 | Encryption round trips, incorrect keys/passwords, corruption, path safety, persistence, recovery |
| Existing-folder protection | 44 | Actual original removal/restoration, busy files, interrupted moves, conflicts, preservation and retry |
| Security regressions | 63 | Context/header tampering, legacy cache cleanup, key-buffer behavior, private permissions, late changes and legacy recovery |
| Explorer integration | 42 | Paths, real second-process forwarding, malformed/stalled requests, Unicode shortcuts, incomplete siblings and download-marker preflight |
| **Total across recorded runs** | **211** | The counts above combine separate successful runs |

The 169 protection checks passed during the Explorer implementation. The focused
Explorer suite subsequently grew from 27 to 36 and then 42 passing checks. A single
combined run of all 211 checks on the latest source has not been recorded. Release
application builds passed with zero warnings/errors after the latest code changes.
This documentation update does not rerun or extend those checks.

Private-permission tests ran outside the restricted sandbox token because the
owner-only test directories deliberately did not grant that token access. Tests
used isolated synthetic files; they did not encrypt the user's real folder.

The Explorer installer, removal, and reinstallation were exercised. Installed
binary/asset hashes matched the published output at installation time. Desktop
automation could not start its helper (error 2), so systematic menu interaction,
dialog layout, theme/scaling, keyboard, and Narrator acceptance checks remain
pending. User screenshots and feedback are not a substitute for that test matrix.

## 6. Current limits

| Limit | Current behavior |
| --- | --- |
| Total protected folders | No hardcoded number-of-vaults cap; separate folders can be protected one after another |
| Open sessions | One unlocked vault in the app at a time; relock before switching |
| Entries per vault | Up to 100,000 files/subfolders combined |
| Manifest size | Up to 30 MiB of serialized metadata; this can become a limit before the entry count |
| Disk capacity | Needs space for a new encrypted snapshot while working data remains; previous snapshots accumulate without automatic retention |
| Performance | Each lock writes and verifies a complete new snapshot; large folders or many small files take longer |
| Unsupported files | Alternate streams, hard links, links/junctions/placeholders, and certain read-only/system/offline/EFS files are rejected for existing-folder protection |
| Unsupported locations | System/application/app-data folders, profile roots, drive roots, network shares, and detected OneDrive paths are restricted; avoid other sync services too |
| Nested protection | A source containing another vault is rejected |
| Restored metadata | Original ACLs, timestamps, and other filesystem metadata are not preserved |
| Explorer behavior | Classic context menu and shortcuts; ordinary directory double-click is not intercepted |
| Credentials | Password reset requires prior setup in the development build. A reset cannot revoke older copies or replace a compromised data key. |
| Open-file exposure | Same-account programs can read plaintext while open; malware may capture passwords or keys |
| Deletion and rollback | No secure-erasure guarantee; replacing a whole vault with a complete older valid copy is not detected |

## 7. Source, installation, and GitHub state

The last verified GitHub push was commit
[`4293b0d`](https://github.com/lawmaluki/folderlocker/commit/4293b0d931c90bfcd6b26f28ee1833e814df055c),
**Refresh desktop UI with Windows 11 Fluent styling**. The preceding security
remediation commit is `31d4d32`. Local `main` and the local `origin/main` tracking
reference still point to `4293b0d` at this documentation checkpoint.

Explorer integration, its tests/scripts/assets, the incomplete-sibling fix, and
download-marker preflight are local uncommitted changes. They have not been
included in that verified push. This progress document is also local.

The per-user application and Explorer registration exist on this computer.
At this checkpoint, the installed `Folderlock.dll` hash differs from the latest
`bin/ExplorerPreview` build. Do not assume a running or installed copy includes
every source fix. Close the app normally and rerun the installation launcher to
build and install the latest source. The source launcher separately builds into
`bin/App`; launching it does not update the installed Explorer target.

The user-owned `Documents` directory contains reference material and is not part
of the commits described here. Build output stays excluded by `.gitignore`.

## 8. Where to find the implementation and instructions

| File | Responsibility |
| --- | --- |
| [Core.cs](Folderlock/Core.cs) | Vault format, passwords/key wrapping, streaming encryption, snapshots and restoration |
| [ProtectedFolder.cs](Folderlock/ProtectedFolder.cs) | Existing-folder validation, original/staging moves, authenticated folder binding and stream rejection |
| [SecurityFilesystem.cs](Folderlock/SecurityFilesystem.cs) | Private directory creation and verified cleanup |
| [Program.cs](Folderlock/Program.cs) | Startup, dashboard workflow, errors, credentials and close/lock handling |
| [DesignControls.cs](Folderlock/DesignControls.cs), [MainWindow.Design.cs](Folderlock/MainWindow.Design.cs) | Fluent controls, theme colors and responsive layout |
| [AppInstance.cs](Folderlock/AppInstance.cs), [InstanceRequests.cs](Folderlock/InstanceRequests.cs) | Cooperative single-instance gate and navigation forwarding |
| [LaunchRequest.cs](Folderlock/LaunchRequest.cs), [ExplorerSelection.cs](Folderlock/ExplorerSelection.cs) | Request/path validation and Explorer selection routing |
| [MainWindow.Explorer.cs](Folderlock/MainWindow.Explorer.cs), [QuickVaultDialog.cs](Folderlock/QuickVaultDialog.cs) | Explorer workflow and compact dialog |
| [VaultShortcut.cs](Folderlock/VaultShortcut.cs), [ShellShortcut.cs](Folderlock/ShellShortcut.cs) | Safe shortcut naming and Unicode Shell Link persistence |
| [LegacyHelloKeyStore.cs](Folderlock/LegacyHelloKeyStore.cs) | Recognition and cleanup of older cached keys |
| [Tests](Folderlock/Tests) | Executable storage, protection, security and Explorer checks |
| [Usage guide](Folderlock/README.md), [Explorer guide](Folderlock/EXPLORER.md), [testing guide](Folderlock/TESTING.md) | Setup, operation, troubleshooting and verification |
| [Format specification](Folderlock/FORMAT.md), [security remediation](SECURITY_REMEDIATION.md) | Cryptographic format details and completed security changes |
| [Original security review](SECURITY_REVIEW.md) | Historical findings; read with the later remediation document |

Project-root entry points are `Start-Folderlock.cmd`, `Try-Folderlock.cmd`,
`Install-ExplorerIntegration.cmd`, and `Remove-ExplorerIntegration.cmd`. The trial
launcher creates disposable samples and verification instructions; the normal
launcher does not create new sample folders.

## 9. Proposed next work

These items are proposals, not delivered capabilities:

1. Preserve alternate streams, including download-origin markers, through the
   complete encrypted snapshot/restore/cleanup lifecycle with explicit format
   compatibility and failure tests.
2. Add a dashboard listing protected folders with their individual actions and
   trustworthy state/recovery indicators. A list alone should not imply that a
   vault is verified or that no plaintext copy exists.
3. Design independent per-vault sessions and close/recovery behavior before
   allowing several folders to remain unlocked concurrently.
4. Finish manual Explorer, keyboard, theme, scaling, and accessibility acceptance
   checks; expand disk-full, power-loss, device and adversarial-race testing.
5. Add snapshot retention controls with explicit preservation and backup rules.
6. Prepare signed distribution and the native/package integration needed for the
   modern Windows 11 context menu; obtain an independent security audit before
   presenting the app as production security software.

Password rotation, recovery keys, idle/session-lock automation, tray mode, and a
mounted-filesystem experience also remain future work.
