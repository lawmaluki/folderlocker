# Folderlock

A Windows desktop prototype for encrypted folder vaults and existing-folder
protection, built with C# and .NET 10.

**[Download the Windows 11 x64 test preview](https://github.com/lawmaluki/folderlocker/releases/tag/v0.2.0-preview.2)**

The current source also includes optional [Windows Hello PIN, face or fingerprint
unlock](Folderlock/WINDOWS_HELLO.md), with the vault password as fallback. This
feature requires a newer build; the published preview.2 installer does not include it.

## See the app in action

[![Folderlock workflow: select a folder, choose a password, lock, unlock, relock, and remove protection](docs/media/folderlock-workflow.gif)](https://github.com/lawmaluki/folderlocker/releases/download/v0.2.0-preview.2/Folderlock-Workflow-0.2.0-preview.2.mp4)

**[Watch or download the full 57-second walkthrough (MP4)](https://github.com/lawmaluki/folderlocker/releases/download/v0.2.0-preview.2/Folderlock-Workflow-0.2.0-preview.2.mp4)**
· [Transcript and chapter times](docs/APP_WALKTHROUGH.md)
· [Captions](docs/media/folderlock-workflow.vtt)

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
