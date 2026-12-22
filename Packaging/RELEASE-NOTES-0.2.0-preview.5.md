# Folden 0.2.0-preview.5 — Windows test preview

Folderlock is now **Folden**. This self-contained Windows 11 x64 preview brings
the app, installer, Start menu, Explorer command and walkthrough under the new
name. Testers do not need to install .NET separately.

## Included

- Keyboard shortcuts in the dashboard and compact Explorer window, with an F1
  reference and HP Fn+F1 guidance. Ctrl+Shift+U focuses the password, Enter
  unlocks, Ctrl+E opens files and Ctrl+Shift+L locks again.
- Folder status indicators in the app and on the encrypted folder/shortcut.
  Explorer displays the last recorded state; an icon alone is not proof of a lock.
- Optional Windows Hello unlock after password-confirmed setup on a compatible
  PC. Windows chooses an available PIN, face or fingerprint method. The vault
  password remains the fallback; real hardware acceptance testing is pending.
- The illustrated beginner guide in PDF and Word, including the complete hotkey
  list. The PDF is installed and linked from **Start > Folden**.
- An updated 57-second captioned walkthrough, transcript, GIF and poster.

## Updating from Folderlock

Close Folderlock normally and complete its lock prompt before updating. The
installer keeps the same application identity and recognized installation path.
Fresh installs default to `%LOCALAPPDATA%\Programs\Folden`. Existing `.folderlock`
vaults, local data and enrollment identifiers retain their compatible names.
A `Folderlock.exe` compatibility launcher opens Folden so existing padlock
shortcuts can continue to work. New vault shortcuts use Folden.

Installation does not convert or relocate vaults, unlock files, or erase recovery
data. Uninstalling retains vaults and user-created shortcuts; it does not unlock
them. The repository URL retains its existing name.

## Verification and limits

The source passed 373 existing functional checks, 34 keyboard workflow checks
and 17 disposable-file walkthrough assertions. The video was decoded and checked
at 1,368 frames, 57 seconds, 1600 × 1080, with no audio. The included
`INSTALLER-VERIFICATION.txt` records the exact installer lifecycle checks and
their scope; `BUILD-MANIFEST.json` identifies the source commit and payload hashes.

This is an **unsigned development preview**, not independently audited production
software. Use disposable files and an independent backup. Files are readable to
programs running as your Windows user while open, and imported originals remain
accessible. A forgotten vault password cannot be reset. Clean-machine,
power-loss, disk-full, ARM64 and real biometric acceptance testing remain pending.
Checksums help compare files; they do not authenticate an unsigned publisher.
If Windows or your organization blocks installation, report the message rather
than disabling protection.

The walkthrough uses actual controls rendered offscreen and a verified sample
folder round trip. It is a captioned sequence, not a live recording of user input.
