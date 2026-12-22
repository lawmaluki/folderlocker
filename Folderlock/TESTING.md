# Try existing-folder protection

## Folden preview.5 branding and source checkpoint

The Folden-branded source passes all **373 existing functional checks**, **34
keyboard checks** and **17 walkthrough assertions**. The desktop build has zero
warnings/errors. The refreshed video decodes to 1,368 frames at 24 fps for 57
seconds, and all eight rendered chapters were inspected.

The product name and executable are Folden; compatibility identifiers and
vault/data formats remain unchanged. Build/publish also emit a Folderlock.exe
compatibility host for existing vault shortcuts. See
[branding and compatibility](../docs/BRANDING_AND_COMPATIBILITY.md).

The preview.5 installer lifecycle result is recorded separately in its release
`INSTALLER-VERIFICATION.txt`; source checks do not establish installation or
real biometric compatibility. No real vault was used by these source checks.

The final preview.5 package built from `c5b219e` passes **20 installer lifecycle
checks** with the isolated AppId and exact published payload. This includes
branded registration and guide packaging, both executable hosts, update from an
owned legacy menu command, task options, foreign-directory/registration guards,
running-app guards, uninstall and user/recovery fixture preservation. The real
installation was retained and its original Explorer registration restored.

The compatibility launcher has the same SHA-256 as the canonical apphost. Both
hosts pass the quiet startup probe with bundled runtime lookup. The final guide
was exported through Word and all 24 pages were inspected; it retains five
diagrams and 13 contents links. These are local lifecycle/render checks, not a
clean-PC or real biometric acceptance test.

## Keyboard shortcuts — 22 December 2026

The desktop Release build passes with zero warnings/errors. The new offscreen
Windows Forms check tool passes **34 checks**, including a real encrypted
lock/unlock round trip through the dashboard’s Ctrl+Shift+L action, retained
edited bytes, repeated use, password focus, unavailable actions, busy/closing
and modal-window guards, F1 help, compact-window callbacks and editing-key
passthrough. Its fixtures, local app state and captures are isolated under a
new `artifacts/keyboard-tests/<id>` directory. No personal vault is opened.
Hello callbacks are synthetic; these checks do not request a real gesture.

```powershell
dotnet run --project Tools/ShortcutChecks/ShortcutChecks.csproj -c Release
```

The tool uses a real UI message loop so asynchronous button continuations remain
on the UI thread during nested-window tests. Review the shortcut reference at
[KEYBOARD_SHORTCUTS.md](KEYBOARD_SHORTCUTS.md). Physical HP Fn/F1 behavior and
live keyboard/provider testing remain manual checks. Existing installers are not
updated by rebuilding this source.

## Windows Hello — current source

Optional Windows Hello uses a password-confirmed, device-local PRF enrollment and
keeps password unlock independent. It adds no separate vault PIN or DPAPI key
cache. The dashboard and compact dialog support setup, Hello unlock, and
password-confirmed forgetting. See [WINDOWS_HELLO.md](WINDOWS_HELLO.md).

The executable checks cover **373 cases**: the prior 320 checks plus **53 Hello
checks**. Hello checks use a fake authenticator with real envelope encryption and
production vault restoration, covering password confirmation, cancellation,
unsupported/missing secrets, response policy, CBOR compatibility, metadata/header
binding, different-header enrollment isolation, tampering, buffer cleanup,
password fallback, old-cache cleanup, and enrollment removal. They do not request
or validate the user's real PIN, fingerprint or face.

The noninteractive Windows capability probe reports a platform authenticator and
WebAuthn API 9 on the development PC. The dashboard smoke capture still passes its
17 workflow assertions; new Hello controls and the setup dialog were rendered and
inspected offscreen. This is not a real biometric enrollment test.

The desktop build passes with zero warnings/errors. The WebAuthn wrapper is pinned
to 3.4.0 and CBOR to patched 10.0.16; NuGet's current-source advisory check reports
no vulnerable packages. Third-party notices are included in the build. The source
Explorer installer now copies nested runtime dependencies from a fresh publish
directory.

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --hello-tests
```

A local preview.4 installer is prepared for device testing. Real Hello setup,
PIN/face/fingerprint unlock, and per-device provider compatibility require manual
verification. The earlier installer checkpoints below are historical records.

The final preview.4 payload passed **16 installer lifecycle checks** with the
isolated test AppId: fresh installation, installed hashes, bundled-runtime/control
startup, update, Explorer options, ownership guards, running-app guards, uninstall
and preservation of synthetic vault/recovery files. The real installation was
retained and its Explorer registration restored. The packaged dependency and
license-notice hashes also passed. No real Windows Hello gesture was requested.

## Folder status indicators — previous checkpoint

The desktop Release build passes with **zero warnings and errors**. The complete
executable suite passes **320 checks**: 62 core, 44 existing-folder, 63 security,
39 Explorer, **35 folder status**, 47 stream and 30 removal checks.

The new checks cover conservative status precedence, reopening without inferring
verification from a saved icon, downgraded status for accessible/recovery/missing
metadata, real Unicode Explorer decoration and shortcut transitions, unchanged
snapshot metadata, preserved original customization and file edits, retained
backup labeling, idempotent writes, and preservation of unrelated metadata or
shortcut-name occupants. Disposable fixtures normalize only their own cosmetic
attributes before cleanup; no real vault was opened by these tests.

The offscreen dashboard capture tool passes **17 workflow assertions**, including
matching LOCKED/UNLOCKED/UNPROTECTED badges and Explorer metadata, actual password
unlock and lock handlers, file-hash restoration, edited-file round trips, and the
production session-finalization path after removal. The rendered locked/open
screens were inspected. A native Windows `SHGetFileInfo` query resolved the final
custom folder icon. Live Explorer repaint timing across Windows configurations
still needs manual checking; icons are explicitly last-recorded indicators.

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --status-tests
```

See [FOLDER_STATUS.md](FOLDER_STATUS.md) for a disposable-file manual test and the
meaning of each state. Previously published installers are unchanged.

A local self-contained **0.2.0-preview.3** installer includes all five status
icons. Its **16 installer lifecycle checks passed** using a separate test AppId
and the exact packaged payload; the production installation was retained and its
Explorer registration restored. This local preview includes uncommitted source
changes and has not been published to GitHub. Packaging emitted NU1900 because
NuGet vulnerability metadata was unavailable; no advisory scan is claimed.

## GitHub prerelease preparation — 15 December 2026

Installer lifecycle validation for `0.2.0-preview.2` passed **16 checks** using a
separate AppId and isolated installation folder with the same payload and installer
code. Fresh install, payload hashes, packaged startup, version, update/reinstall,
Explorer options, unrecognized-directory/registration guards, running-app guards,
uninstall cleanup and vault/recovery preservation were verified. The production
installation was retained and its Explorer registration restored. No real vault
was opened or changed by these tests.

The fixture differs from the release installer only in its AppId and output
filename. Clean-PC testing without a preinstalled runtime, interactive rendering,
ARM64/emulation, code signing and an independent audit remain outstanding. The
earlier entries below retain the state and limitations recorded at their checkpoints.

## Explorer option repair — 15 December 2026

The installed preview recorded `desktopicon` selected and `explorer` deselected;
its HKCU Explorer command was absent. The repair launcher enabled the command for
the existing installation without rebuilding/replacing binaries or accessing
vaults. Its label, ownership, quoted executable/selected-path arguments, and
installer task history were verified. The remembered task now includes Explorer.

Preview `0.2.0-preview.2` bundles the repair launcher and a Start menu entry. Both
helpers match their payload hashes, packaging scripts pass syntax checks, and the
installer compiles. Its quiet self-contained startup check passed with external
runtime paths disabled. NuGet's vulnerability feed was unreachable during the build
(NU1900); cached packs were used, so this is not a successful vulnerability audit.
No application business logic changed. Actual menu visibility and full installer
lifecycle/clean-PC tests remain manual/pending; see the bundle's verification record.

## Shareable installer preview — 14 December 2026

Version `0.2.0-preview.1` is packaged for Windows 11 build 22621+ with x64 execution
support. The self-contained payload includes .NET 10.0.16 and runtime license
notices. Inno Setup 6.7.4 compiled the unsigned installer. Build and test scripts
are described in [Packaging/README.md](../Packaging/README.md).

The quiet startup check successfully initialized the bundled runtime and desktop
controls with external runtime paths disabled. A real running Folderlock process
blocked installation with exit code 7 and no executable installed. Package version,
277 payload hashes, an installer checksum, a testing guide and a shareable ZIP
were generated under the ignored `artifacts/installer/dist` directory.

Fresh install/update/uninstall lifecycle tests remain pending because Folderlock
is currently open. Clean-PC, interactive rendering and ARM64 tests also remain
outstanding. `INSTALLER-VERIFICATION.txt` in the share bundle records these exact
limits. Installer creation does not imply code signing or a security audit.

## Remove protection — 14 December 2026

The complete suite passed **285 checks** in one run: 62 core, 44 existing-folder,
63 security, 39 Explorer, 47 stream, and 30 removal checks. The Release desktop
build passed with zero warnings/errors. Normal locking now shares its verified
snapshot writer with removal, and all existing locking/stream regressions passed.

Removal checks cover wrong keys, occupied original paths, restoration from locked
state, stream/empty-directory preservation, files remaining after vault/session
disposal, refusal to silently relock the released original, latest edits and
additions in the retained backup, separate-location backup recovery, busy files,
failed backup commits with unchanged previous pointers, successful retry,
unresolved recovery rejection, separate-vault export, destination conflicts,
workspace cleanup, retained backup readability and corrupt restore failure.

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --removal-tests
```

The updated per-user app was installed after testing. Its published assembly and
assets were checked against installed file hashes. The desktop automation helper
still failed to start (error 2); visual layout, scaling, cancel/confirm clicks and
keyboard interaction require the manual checks in
[REMOVE_PROTECTION.md](REMOVE_PROTECTION.md). No user folder was released by the
tests or installation. The earlier checkpoints below retain their historical counts.

## Version-3 stream preservation — 14 December 2026

The complete executable suite passed in one run: **255 checks** (62 core,
44 existing-folder, 63 security, 39 Explorer, 47 alternate-stream checks).
The Release desktop build passed with zero warnings/errors.

New vaults use version 3. The stream suite verifies byte-for-byte restoration of
`Zone.Identifier`, empty streams, Unicode stream names and multi-chunk binary
streams, import preservation, stream edits across relocking, and rejection of
directory streams. Failure tests cover busy streams, late additions, removals and
changes, corrupted stream objects before cleanup, corruption during restoration,
and preservation on retry. Authenticated-manifest tests reject unsafe names,
duplicate stream records and file-to-stream object substitution. A version-3 to
version-2 header downgrade fails authentication; an independently constructed
version-2 fixture remains readable and can relock ordinary files while rejecting
unsupported streams without silently upgrading.

The earlier download-marker rejection checks below describe the previous format.
Three obsolete rejection assertions were replaced by stream-aware preflight
assertions, reducing the Explorer suite from 42 to 39 checks. New stream coverage
is in `Tests/StreamTests.cs`; it runs automatically with the full suite or alone:

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --stream-tests
```

See [STREAMS.md](STREAMS.md) for the manual downloaded-file test. These executable
results do not certify desktop rendering or protect against every concurrent
stream-creation race. No real user folder was encrypted by these tests.

## Explorer integration validation — 14 December 2026

Download-marker preflight: all 42 focused checks pass, including six checks for
identifying a `Zone.Identifier` stream, explaining that it is not a password error,
preserving both file bytes and stream bytes, and rejecting preparation without
creating an incomplete sibling. The main workflow now runs full source validation
before asking for a password and repeats validation during preparation. The
Release application builds with zero warnings/errors. This improves validation
timing and guidance; alternate-stream preservation remains unsupported.

The missing-`vault.json` regression now has nine additional checks: a lease-only
sibling, missing header/current markers, preservation routing, and an actual
replacement lock/unlock that preserves the incomplete sibling. All 36 focused
Explorer checks pass. The desktop Release build has zero warnings/errors.
To reproduce manually, create a disposable original containing a known file and
an adjacent `.folderlock` directory containing only `.lease`. Right-click the
original: the app should offer separate protection after explicit preservation
confirmation. Cancel first and confirm both directories are unchanged, then retry,
confirm, unlock the new shortcut and verify the known file. Opening the incomplete
directory directly must show recovery guidance rather than start protection.

- The Release application and test project build with zero warnings/errors.
- All 169 existing protection checks passed. The focused Explorer suite then
  passed all 27 checks after fixing malformed-frame handling and Unicode shortcut
  persistence: 196 passing checks across those runs.
- Integration coverage includes a real second-process request, bounded malformed
  messages, incomplete-message timeout, rejection responses, Unicode/special-character
  paths, shortcut target/arguments, repeated creation and preservation of unrelated files.
- The per-user installer ran successfully. Installed executable, assembly, icon
  and runtime configuration hashes matched publish output. Menu removal retained
  the application; reinstall restored the expected registration.
- Desktop automation still could not start its helper (error 2). Actual Explorer
  menu clicks, compact-dialog rendering and keyboard interaction remain manual checks.

To run only the new integration checks:

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --explorer-tests
```

Manual workflow, using disposable data:

1. Follow [EXPLORER.md](EXPLORER.md) to install the menu and close older builds.
2. Cancel protection from Explorer; confirm the source folder remains intact.
3. Protect it, confirm the original disappears, and inspect the padlock shortcut.
4. Open the shortcut and enter an incorrect password; no original should be restored.
5. Unlock correctly; Explorer should open the restored folder with matching content.
6. Edit a file, close its editor, and choose **Lock again**. Reopen and verify the edit.
7. While the compact dialog is open, try a second Explorer request. It must not
   replace the session or trigger a background lock/unlock. After returning to the
   dashboard, repeat and confirm that the same app handles the request.
8. Hold a test file open without sharing, then try locking. Confirm the failure
   keeps recovery data and provides the full error in the dashboard.
9. Remove the menu with the removal launcher. Confirm the shortcut still opens
   Folderlock, then reinstall. Do not remove or rename the encrypted metadata.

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
broader testing. Removing plaintext is not secure erasure.

## Password recovery in the development build

Run `dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --recovery-tests`
for isolated recovery checks and `dotnet run --project Tools/ShortcutChecks/ShortcutChecks.csproj -c Release`
for the dialogs and cancellation path. Hello tests use a simulated provider.
For a manual test, use `Try-Folderlock.cmd` with disposable files. After reset,
verify the old password fails, the new one works, and the restored files still
match. With a compatible device, test Hello verification and cancellation,
then set Hello up again after a successful reset.
