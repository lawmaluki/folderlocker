# Folderlock

A Windows desktop prototype for encrypted folder vaults and existing-folder
protection, built with C# and .NET 10.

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
