# Folden

A Windows desktop prototype for encrypted folder vaults and existing-folder
protection, built with C# and .NET 10.

**[Download the Windows 11 x64 test preview](https://github.com/lawmaluki/folderlocker/releases/tag/v0.2.0-preview.5)**

Folden (formerly Folderlock) protects supported local folders with a password and
restores them when needed. The preview includes folder status indicators,
[keyboard shortcuts](Folderlock/KEYBOARD_SHORTCUTS.md) and optional
[Windows Hello PIN, face or fingerprint unlock](Folderlock/WINDOWS_HELLO.md).
Hello requires a compatible provider and setup on that PC; the vault password
remains the fallback. Real hardware acceptance testing is still pending.

**Forgot your password?** The development build adds [optional recovery codes and
password reset](docs/BEGINNERS_GUIDE.md#forgotten-credentials). Run
`Start-Folderlock.cmd` from this source tree to try it. The published preview.5
installer, video and downloadable guides predate this feature.

**[Read the beginner guide (PDF)](Documents/Folden-Beginners-Guide.pdf)**
Also available as an [editable Word copy](Documents/Folden-Beginners-Guide.docx)
and [readable on GitHub](docs/BEGINNERS_GUIDE.md).

Upgrading keeps existing `.folderlock` vaults and local app data compatible. The
installer retains the old owned installation location when updating and includes
a `Folderlock.exe` compatibility launcher for existing padlock shortcuts.


## See the app in action

[![Folden workflow: select a folder, choose a password, lock, unlock, relock, and remove protection](docs/media/folden-workflow.gif)](https://github.com/lawmaluki/folderlocker/releases/download/v0.2.0-preview.5/Folden-Workflow-0.2.0-preview.5.mp4)

**[Watch or download the full 57-second walkthrough (MP4)](https://github.com/lawmaluki/folderlocker/releases/download/v0.2.0-preview.5/Folden-Workflow-0.2.0-preview.5.mp4)**
· [Transcript and chapter times](docs/APP_WALKTHROUGH.md)
· [Captions](docs/media/folden-workflow.vtt)

The silent, captioned walkthrough uses actual app controls rendered in sequence
and a verified encryption round trip with disposable files. It is not a live
screen recording; prompts and processing time are condensed. Files are accessible
while open. **Remove protection** leaves an ordinary folder and retains a final
encrypted backup.

For friends testing the app, a self-contained Windows installer can be built with
`Build-Installer.cmd`. See [packaging and sharing instructions](Packaging/README.md).

See [Project progress and current state](PROJECT_PROGRESS.md) for delivered
features, security improvements, recorded tests, current limits, and outstanding work.

The application source, full usage guide, and test instructions are in
[Folderlock/](Folderlock/README.md). Start the app with `Start-Folderlock.cmd`,
or run the executable tests with:

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj
```

For the Explorer right-click command and padlock shortcuts, run
`Install-ExplorerIntegration.cmd`. See the [Explorer workflow](Folderlock/EXPLORER.md)
for setup, testing and removal. On Windows 11 the command is under **Show more options**.

To leave restored files accessible after closing the app, use **Remove protection**.
The app retains a final encrypted backup and ends the managed session. See
[the removal workflow](Folderlock/REMOVE_PROTECTION.md).

This is a development prototype, not audited production security software. Use
disposable files and independent backups; see the full documentation for
limitations and recovery guidance.
