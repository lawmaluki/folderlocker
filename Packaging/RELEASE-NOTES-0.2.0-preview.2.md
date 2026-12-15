# Folderlock 0.2.0-preview.2 - Windows test preview

This prerelease is for testing with disposable files and independent backups.
The installer is unsigned and the application has not been independently audited.

## Download and install

- **Installer:** `Folderlock-Setup-0.2.0-preview.2-win-x64.exe`.
- **Share bundle:** `Folderlock-Test-Preview-0.2.0-preview.2-win-x64.zip` includes
  the installer, testing guide, checksums, build manifest and verification record.
- Requires **Windows 11 22H2 / build 22621 or newer with x64 execution support**.
  The .NET desktop runtime is bundled; no separate SDK/runtime install is needed.
- Install for your current Windows user. Close Folderlock normally before an
  update or uninstall. Keep **Add Folderlock to File Explorer** selected if wanted.
- Right-click the folder itself, then **Show more options > Open / protect with
  Folderlock**. If missing, use **Start > Folderlock > Enable Folderlock in File
  Explorer**. The desktop shortcut and Explorer option are separate choices.

The SHA-256 checksums support integrity comparison; they are not a publisher
signature. If Windows or your organization's policy blocks this unsigned preview,
stop and report the message rather than disabling protection.

## Included features

- Password-based existing-folder protection, separate vaults, authenticated
  restoration, verification before plaintext cleanup, and recovery preservation.
- Windows 11 Fluent-style interface, compact Explorer dialogs, padlock shortcuts
  and navigation forwarding to the existing app session.
- Version-3 vaults preserve named file streams, including Windows download-origin
  markers. No need to unblock a downloaded PDF before creating new protection.
- **Remove protection** leaves verified ordinary files accessible and ends the
  managed session while retaining a final encrypted backup.
- Explorer repair launcher enables a missing menu and remembers the installer choice.
- Privacy/local-processing documentation: files are processed locally; no automatic
  file upload, telemetry or remote developer-viewing feature is implemented.

## Validation

- The latest complete application suite passed **285 executable checks**.
- Installer lifecycle validation passed **16 checks** using an isolated folder and
  separate test AppId with the same payload and installer code. It covered install,
  reinstall/update, options, ownership/running-app guards, uninstall, payload
  integrity, and preservation of synthetic vault/recovery files.
- Packaged startup initialized the bundled runtime and desktop controls with
  external runtime lookup disabled. The developer PC still has .NET installed;
  this is not a clean-PC test without .NET.
- Interactive rendering, full device/failure testing, ARM64/emulation acceptance,
  SmartScreen reputation and an independent audit remain outstanding. See the
  downloadable verification record for the exact tested scope.

## Limits and data handling

New vaults use **format version 3** and require this build. Version-1/version-2
vaults remain readable but do not gain stream support automatically; migration
requires fresh protection with a new data key and verification of recovered files.
Do not alter a vault's version field to migrate it.

Only one vault can be unlocked in the app at a time. Directory streams, several
special/system file types and cloud-backed locations remain unsupported. Files
are ordinary plaintext while open and are readable by same-account programs.
Passwords cannot be reset to recover encrypted data. Retained snapshots consume
space and can include older/deleted versions. Deletion is not secure erasure.

Keep the whole `.folderlock` directory, password and independent backup. A shortcut
or encrypted directory alone does not prove that no accessible recovery data exists.
Uninstall retains vaults and recovery data; it does not unlock or erase them.

When reporting problems, provide the version, Windows/CPU details, reproduction
steps and redacted error text. Logs can contain private paths: review before
sharing. Do not send passwords, keys or personal vault files.
