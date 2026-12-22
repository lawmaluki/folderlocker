# Folden: privacy and local file processing

Formerly Folderlock. The compatibility data locations described below retain
their existing names in Folden 0.2.0-preview.5.

**Current-source documentation**

## 1. Does Folderlock read my files?

Yes. Folderlock reads selected files on your computer so it can encrypt, restore
and verify them. Encryption requires processing the file bytes. The reviewed
application code does not upload file contents to the developer, an AI service or
a cloud-storage service, and it has no automatic analytics or remote file-viewing
feature. These statements describe Folderlock itself, not every other program on
the computer or tools a user separately authorizes for development and support.

Reading bytes for encryption is ordinary local processing. The app does not
extract the text of a PDF for content profiling or send it for human review.

## 2. What happens before and during locking?

Before password setup, the existing-folder workflow enumerates the chosen folder
and its descendants. It checks paths, file/directory attributes, links, named
stream names and whether required files/streams can be opened safely. This is
validation, not a full-content encryption pass. Preparation repeats validation
to catch changes made after the initial check.

After the password and path confirmation, the app reads file contents and supported
named stream contents, calculates hashes, encrypts them and verifies the encrypted
objects. It rechecks source contents before committing a snapshot and before
removing verified working files. The same file may be read several times during
verification. Cancellation before protection starts does not encrypt or remove
the selected files.

The folder-selection workflow is not a whole-device file index. Startup also
checks Folderlock's own working/recovery locations and recognized legacy key-cache
files; the app uses Windows account/session identifiers for local permissions,
locking and request forwarding.

| Information processed | Why the app needs it |
| --- | --- |
| Selected paths, file names and directory names | Locate files, reject unsafe paths, and restore the folder structure |
| File sizes, attributes, links and stream names | Validate supported data and detect conflicts or unsafe file types |
| Ordinary file bytes and supported stream bytes | Encrypt, restore and verify the contents |
| SHA-256 hashes | Compare bytes against the authenticated snapshot before success or cleanup |
| Password/passphrase and derived keys | Authenticate and encrypt/decrypt locally |
| Windows account and session identifiers | Create private folders, coordinate instances and restrict local requests |

## 3. What happens when I unlock or remove protection?

Unlocking derives a key locally from the entered password, authenticates the vault,
and restores files into local staging. Contents and supported streams are verified
before the restored folder is published. Existing recovery files can be retained
instead of overwritten. Files become ordinary plaintext while open and can be
read by programs running as the same Windows user.

For an existing folder, **Remove protection** restores or retains the accessible
original, saves a final verified encrypted snapshot, and ends the managed session.
For a separate vault, it exports verified files into a new ordinary folder and
removes verified managed working files after publication. The encrypted backup is
retained. Closing Folderlock after successful removal leaves the released files
accessible. Future edits are not automatically added to the retained backup.

## 4. Where is information stored?

| Location or item | What it can contain |
| --- | --- |
| Chosen `.folderlock` directory | Encrypted file/stream objects and manifests, key-wrapping header, snapshot pointer, and existing-folder binding where applicable |
| Original folder while open | Accessible plaintext files and supported streams restored at their original path |
| Separate-vault workspace | Plaintext working files under `%LOCALAPPDATA%\Folderlock\Open\<vault-id>` |
| Staging and recovery folders | Plaintext preserved during restoration, failed cleanup or an interrupted operation; existing-folder staging is inside the vault |
| Padlock shortcut | App executable and vault paths, icon location and description; no embedded password, encryption key or file contents |
| Explorer registry entry | Installed app path and command template, label, icon and ownership marker; no file contents or credentials |
| Local diagnostics | Action timestamps, action names and exception details, potentially including file/folder paths and stack traces |
| Optional `HelloPasskeys\<vault-id>-<header-fingerprint>.json` enrollment | Local credential identifier, PRF input, header/vault binding and encrypted data-key envelope; no PIN, biometric template or plaintext data key |

The encrypted manifest protects file/stream names and hashes inside the vault.
Some outer metadata remains visible, including the vault directory name, encrypted
object sizes/counts, snapshot timing and header settings. The original folder name
may be apparent from its sibling name or shortcut. A password-protected vault does
not hide all evidence that a folder exists.

Named file streams in version-3 vaults are preserved as encrypted data. For example,
`Zone.Identifier` can include a download-origin URL; those stream bytes are restored
unchanged when unlocked. Directory streams remain unsupported. Older version-1/2
vaults require fresh version-3 protection for named file-stream support.

## 5. Does anything leave the computer?

The reviewed locking/restoration workflow uses local filesystem operations and
cryptography. No application-level file upload, automatic telemetry, remote
developer-access service or cloud key lookup was found in the application code.
Passwords are checked locally, rather than sent to an online authentication server.

Explorer integration uses a named pipe on the same computer to forward a selected
path to the running app. Requests contain an action and path, not passwords, keys
or file contents. The pipe is restricted to the current Windows user and scoped
to the session; it is not an internet upload endpoint.

Development builds can download SDK/runtime dependencies through .NET tooling.
The self-contained test installer bundles the runtime for testers. Build/download
traffic is distinct from processing a user's selected files. This document does
not claim that Windows or the entire computer makes no network connections.

Manual support sharing, external AI/development tools with workspace access,
remote-control software and user-configured synchronization are separate actions.
Their privacy practices are outside this document. Folderlock rejects detected
OneDrive locations and several cloud-placeholder types; it cannot detect every
sync service or stop another program from uploading accessible data.

## 6. Diagnostic logs and support sharing

Errors from managed actions are appended locally to:

`%LOCALAPPDATA%\Folderlock\Diagnostics\errors.log`

The current logging code writes the action timestamp, action name and full
exception details. These may expose file/folder names, Windows user paths,
operation details and implementation stack traces. Logging is not designed to
record passwords, keys or complete file bodies, but exceptions are recorded without
an automatic privacy-redaction layer. Do not assume every possible exception is
free of sensitive text. Logs have no automatic rotation or expiry in the current
implementation and can accumulate locally.

There is no automatic developer log upload. Before voluntarily sharing diagnostics:

1. Read the exact excerpt or screenshot you plan to send.
2. Replace private user names, file names, paths, URLs and other sensitive details
   with consistent placeholders while retaining the error type and relevant steps.
3. Share only the minimum needed to reproduce the problem, ideally with disposable
   sample data. Keep original recovery evidence privately if it is still needed.
4. Never send a vault password, key, personal vault directory or complete private
   document merely because an error occurred.

## 7. Passwords, retention and protection boundaries

New vaults use a random data key protected by password-based key wrapping. The app
keeps working keys in memory during an open session, clears owned key buffers on
relevant completion/failure paths, and clears consumed password fields. Managed
strings, OS buffers, old memory copies and crash dumps are not guaranteed erased.
The app does not write a plaintext or directly usable unlock-key cache. Optional
Windows Hello enrollment writes an encrypted envelope that requires an
authenticator-released PRF secret after Windows user verification.

The old DPAPI-based Hello cache was removed. Startup still removes recognized
completed and interrupted legacy cache files; the new `HelloPasskeys` directory
is separate. This local cleanup does not revoke keys copied earlier or guarantee
secure erasure.

In the development build, optional recovery stores an encrypted copy of the
vault data key in `recovery.key` inside the vault. The printable code is shown
locally at setup. Folden does not save it as text or send it to the developer.
If you copy it, clipboard history or sync software might keep it. Keep the code
private and outside the vault. Resetting the password uses the code or a fresh
verification from previously configured Windows Hello. It leaves the data key
and recovery code unchanged. A reset cannot revoke copies of older credentials.

New optional Hello setup confirms the vault password, then asks Windows to create
and verify a local platform credential. Windows manages its PIN, face and
fingerprint interaction; the app receives neither PIN nor biometric templates.
Credential display names use a shortened vault identifier rather than folder
names or file contents. The app uses a native local relying-party namespace,
`folden.local`, without making a network request to it or running an authentication
server. Windows' own credential services and policies remain outside this app.

The active enrollment, encrypted temporary records and preserved `.previous-`
records can remain in local app-data. Forgetting Hello removes the active record;
it does not guarantee revocation of copied records or remove OS passkeys. No
automatic enrollment-record upload is added. Password access remains available
when the device, provider or enrollment cannot support Hello. See
[WINDOWS_HELLO.md](WINDOWS_HELLO.md) for setup, storage and hardware-testing limits.

Earlier encrypted snapshots are retained and can contain older or deleted file
versions. Automatic snapshot retention management is not implemented. Failed
operations may leave accessible recovery data intentionally; preserve and reconcile
it before discarding anything. Removing protection retains an encrypted backup,
and uninstalling the app does not automatically remove vaults, restored files or
recovery copies. Ordinary deletion is not a secure-erasure guarantee.

The app protects supported vault contents while locked within its stated threat
model. It does not defend against same-account malware, password capture,
administrators, a compromised OS or programs reading open files. Private
owner/SYSTEM permissions on new vault/restoration directories do not isolate data
from the owning Windows user.

## 8. Scope and implementation evidence

This document is based on inspection of the current project source as of
15 December 2026, including version-3 stream preservation, Remove protection and
Explorer request forwarding. No network-traffic capture, independent privacy
audit, external-service assessment or legal-compliance review was performed for
this document. A source review cannot prove the behavior of every dependency,
other process, modified binary or future release. Reassess these statements if
sync, telemetry, crash uploads, online updates or remote support features are added.

| Source file | Relevant behavior |
| --- | --- |
| `Core.cs` | Local key derivation, encrypted snapshots, hashing, restoration, working paths and export |
| `ProtectedFolder.cs` | Selected-tree validation, identity checks and original-folder restoration/removal |
| `AlternateStreams.cs`, `SecurityFilesystem.cs` | Named-stream processing, verification and preservation during cleanup |
| `Program.cs` | Password consumption, startup recovery checks and local diagnostic logging |
| `InstanceRequests.cs`, `LaunchRequest.cs` | Bounded same-computer navigation requests with no credential fields |
| `VaultShortcut.cs`, `ShellShortcut.cs` | Local shortcut target/arguments and vault navigation |
| `LegacyHelloKeyStore.cs` | Recognition and cleanup of old local key-cache files |

Further project details: `README.md`, `FORMAT.md`, `STREAMS.md`,
`REMOVE_PROTECTION.md`, and `TESTING.md` in the `Folderlock` source directory.

## Suggested short notice

Folderlock processes selected files on your computer to encrypt, restore and verify
them. The current app does not automatically upload file contents, passwords or
keys. Opened files and recovery copies may be readable by programs running as your
Windows user. Diagnostic logs can contain file paths and error details; review
them before sharing. Keep your password and an independent backup.

This wording is supplied as documentation. It does not mean an in-app privacy
notice has been added or that a legally complete privacy policy has been reviewed.
