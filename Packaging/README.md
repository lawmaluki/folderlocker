# Shareable Windows test installer

The current test package is **Folden 0.2.0-preview.5**, formerly Folderlock.
It includes keyboard shortcuts, the beginner PDF/Word guide, folder indicators
and optional Windows Hello. The canonical host is `Folden.exe`; the bundled
`Folderlock.exe` compatibility launcher opens the same assembly for old shortcuts.
It targets Windows 11 build 22621 (22H2) or newer with x64 execution support.
The app and .NET 10 desktop runtime are bundled: testers do not need the SDK or a
separate runtime download. Native ARM64 packaging and ARM64/emulation acceptance
testing have not been completed.

If the Explorer command is missing, check **Show more options** on the selected
folder itself. The setup task is separate from the desktop shortcut. The installer
also installs **Start > Folden > Enable Folden in File Explorer**, which
registers the installed executable without replacing it or requiring the SDK. The
repair remembers the enabled task for later updates and refuses an unrelated
registration. From a source checkout, run `Enable-ExplorerIntegration.cmd` to
repair the standard existing per-user installation.

## Build

Install the .NET 10 SDK and [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads).
Run `Build-Installer.cmd` from the project root, or:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Packaging/Build-Installer.ps1
```

Supply `-CompilerPath` if `ISCC.exe` is not in a conventional location. The script
also recognizes the project's ignored `.tools/inno-setup/compiler` directory.
The compiler used for the first build was Inno Setup 6.7.4; its official download
was verified as Authenticode-valid with publisher Pyrsys B.V.

The build script publishes into a new staging directory for each build, disables
trimming, checks that runtime assemblies are present, includes restored runtime
license notices, records payload hashes and version information, and compiles the
installer. Generated output is under `artifacts/installer/dist/<version>/`, excluded from Git.
The packaging script does not download or install a compiler automatically.

## Contents to share

The version-specific `dist` directory contains the setup executable, `TESTER-GUIDE.txt`,
`SHA256SUMS.txt`, `BUILD-MANIFEST.json`, the beginner guide and keyboard reference. Lifecycle validation adds
`INSTALLER-VERIFICATION.txt`. The final ZIP groups these files for sharing.
The executable alone is sufficient for installation; the guide is also installed
with the app and linked from Start.

The current installer is **unsigned**. Its checksum is for integrity comparison,
not a publisher signature. Share the checksum through a trusted channel along
with the installer. Windows or an organization's policy may block an unsigned
preview; do not recommend disabling Windows protection. Code signing remains a
separate release task.

The manifest records the exact source commit and whether the working tree was
dirty, so this package must not be mistaken for a build of the last pushed commit
alone. It contains the current local Explorer, stream and removal features.

## Installation and preservation behavior

- Installs for the current Windows user under `%LOCALAPPDATA%\Programs\Folden` for a fresh install. Updates reuse the recognized older installation path.
  No administrator privileges are requested.
- Adds a Start menu entry, optional desktop shortcut, and optional classic
  Explorer command under **Show more options**.
- Reuses the owned location from the earlier development integration installer.
  An unrecognized existing installation directory or Explorer registration is
  rejected before changes are made.
- Setup and Uninstall check a named application mutex. A process-name check also
  protects earlier builds without the new mutex. They do not force-close the app
  or request an automatic restart; close it normally and finish its lock prompt.
- Uninstall removes logged app files/shortcuts and the Explorer registration only
  when its owner and command still match this installation. It does not recursively
  delete the installation folder, user vaults, ordinary files, working/recovery
  data, or user-created padlock shortcuts. It does not unlock a vault.
- No machine security settings, file associations or password caches are added.

`--installation-check` is a quiet diagnostic mode: it initializes the runtime and
desktop controls without showing the app or accessing vaults, cleaning legacy
caches, or starting a managed session. It exits with the process result.

## Validate

Close Folden normally. Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Packaging/Test-Installer.ps1
```

The script requires no existing packaged installation with this AppId. It uses a
unique ignored test directory, temporarily switches the app-owned Explorer menu,
and restores its original registration in `finally`. It refuses an unrecognized
registration or an open Folden or Folderlock process. It checks install/update/uninstall,
payload hashes, a quiet start without external runtime lookup, options, owner
guards, running-app guards, and preservation of synthetic user/recovery fixtures.
It does not open a real vault. Test logs remain under `artifacts/installer/smoke`.

The developer machine already has .NET. Disabling external runtime lookup and
checking bundled assets helps validate deployment, but does not replace testing
on a clean Windows PC without .NET. Interactive wizard rendering, SmartScreen
reputation, ARM64 behavior and end-to-end friend-device testing remain outstanding.
The installer does not turn the prototype into independently audited software.

An existing packaged installation can be preserved while testing the same payload
and installer code using a separate test identity:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Packaging/Test-Installer.ps1 -IsolatedAppId -PayloadDir '<exact published payload directory>'
```

This compiles a lifecycle fixture differing only in AppId and output filename. It
does not replace the production uninstall record. Folderlock must still be closed;
the original Explorer command is restored afterwards. This fixture is for testing
only and must not be uploaded as the public installer.

## Publish a verified test release

Stage the production installer, shareable ZIP, beginner PDF/Word guide, keyboard
reference, tester guide, build manifest, lifecycle verification, video/captions
and checksums in `artifacts/installer/release/v<version>/`. The ZIP contains its
own checksum list; the outer checksum list also covers the ZIP. Do not include
the isolated lifecycle installer.

The publisher requires Python 3.11 or newer and the existing Git credential
helper, with no third-party Python packages. It streams uploads, reconciles a
matching draft, and compares remote SHA-256 digests before publication. Credentials
are kept only in process memory and are not written to release state or output.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Packaging/Publish-Release.ps1 -Mode Stage -Version 0.2.0-preview.5
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Packaging/Publish-Release.ps1 -Mode Publish -Version 0.2.0-preview.5
```

Supply `-PythonPath` to select a particular runtime. The publisher uses the exact
source commit recorded by the clean build manifest, not a later documentation or
publishing-tool commit. It refuses to replace an already-published release during
staging, and verifies the published tag and all assets after publication. Draft
state and final release metadata remain in the ignored installer artifacts.
